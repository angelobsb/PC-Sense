using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Reflection;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace NitroControleLite {
    sealed partial class MainForm {
        void ChangeSensorInterval(int index){
            if(SmartActive||index<0||index>=intervalValues.Length)return;
            int value=intervalValues[index];
            prefs.monitoring.intervalSeconds=value/1000;SavePrefs();
            intervalGeneration++;lastSampleTick=0;actualIntervalMs=0;
            monitorTimer.Interval=value;DiagnosticLog.Write("INTERVAL","solicitado="+value+"ms");PaintSegments(true);
            SetText(intervalActual,monitorEnabled?"Intervalo real: —":"Intervalo real: pausado");
        }
        void RefreshSensorViews(){
            for(int i=0;i<2;i++)if(metricTiles[i]!=null)metricTiles[i].RefreshThermal(monitorEnabled);
        }
        // Preserve all real samples; throttle only graph repaints to 5 Hz.
        bool DisplaySensors(string[] values,bool force=true,bool gpuTemperatureConfirmed=true) {
            if(values.All(x=>x=="Não disponível"))ResetDashboard(true);
            history.Add(values,monitorTimer.Interval/1000.0);
            dashboardThermalHistory.Add(DashboardTemperatures(values,gpuTemperatureConfirmed),monitorTimer.Interval/1000.0);
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            if(!force && lastVisualTick!=0 && (now-lastVisualTick)*1000.0/System.Diagnostics.Stopwatch.Frequency<200)return false;
            lastVisualTick=now;
            RefreshSensorViews();return true;
        }
        internal static string[] DashboardTemperatures(string[] values,bool gpuTemperatureConfirmed){
            if(gpuTemperatureConfirmed)return values;
            string[] copy=(string[])values.Clone();copy[1]="Não disponível";return copy;
        }
        void StopMonitor() {
            if(SmartActive)StopSmartFan("Monitoramento interrompido; modo mantido.",true);
            monitorEnabled = false; retryMonitor=false;
            monitorTimer.Stop();lastSampleTick=0;actualIntervalMs=0;
            ResetDashboard(true);
            SetText(intervalActual,"Intervalo real: pausado");RefreshSensorViews();


            RefreshUI();
        }
        async Task StartMonitor() {
            if(monitorEnabled || busy || sensorBusy || pollInFlight || last == null) return;
            history.MarkDiscontinuity();dashboardThermalHistory.MarkDiscontinuity();
            monitorEnabled = true; retryMonitor=false;
            sensorFailures = 0;lastSampleTick=0;actualIntervalMs=0;lastVisualTick=0;
            SetText(intervalActual,"Intervalo real: —");
            RefreshUI();
            await PollSensors(true);
            if(monitorEnabled && !IsDisposed && !Disposing) monitorTimer.Start();
        }
        async Task ToggleMonitor() {
            if(SmartActive)return;
            if(userActionPending || busy || sensorBusy || startupRunning || exitRequested || IsDisposed || Disposing) return;
            if(monitorEnabled || retryMonitor) { CancelPendingSmart();manualPause=true; StopMonitor(); prefs.monitoring.enabled=false;SavePrefs();return; }
            manualPause=false;
            await RunUserAction(async delegate {
                if(last==null) { await ExecuteBattery(null); if(last!=null) await RefreshKeyboard(); }
                if(last!=null) await StartMonitor();
                if(monitorEnabled){prefs.monitoring.enabled=true;SavePrefs();}
            });
        }
        async Task HealthTick() {
            if(IsDisposed || Disposing || exitRequested) return;
            DateTime now=DateTime.UtcNow;
            bool resumed=(now-lastHealthTick).TotalSeconds>75;
            lastHealthTick=now;
            if(startupRunning || userActionPending || busy || sensorBusy) {
                if(resumed) lastHealthTick=now.AddSeconds(-76);
                return;
            }
            RefreshPower();
            if(pendingSmartUntil>0&&!monitorEnabled)await TryPendingSmart();
            if(!resumed && !retryMonitor && last!=null && keyboardInfo!=null) {
                if(Visible) await RunUserAction(RefreshFans);
                return;
            }
            if(manualPause && !resumed && last!=null && keyboardInfo!=null) return;
            bool shouldMonitor=!manualPause && (monitorEnabled || retryMonitor || last==null);
            await RunUserAction(async delegate {
                // Read only. Never automatically reapply a battery or keyboard setting.
                try { last=await Task.Run(()=>Hardware.Run(null,null)); }
                catch(Exception) { last=null; keyboardInfo=null; }
                if(IsDisposed || Disposing) return;
                if(last!=null && last.Model=="Nitro ANV15-52" && last.Bios=="V1.60") {
                    try { keyboardInfo=await Task.Run(()=>KeyboardControl.Read()); }
                    catch(Exception) { keyboardInfo=null; }
                } else keyboardInfo=null;
                if(IsDisposed || Disposing) return;
                await RefreshFans();
                if(IsDisposed || Disposing) return;
                if(last==null) { monitorEnabled=false; monitorTimer.Stop(); retryMonitor=shouldMonitor;  SetText(intervalActual,"Intervalo real: indisponível"); lastSampleTick=0;actualIntervalMs=0; DisplaySensors(Enumerable.Repeat("Não disponível",5).ToArray()); }
                else if(shouldMonitor && !monitorEnabled) await StartMonitor();
                operationStatus = last==null ? "Comunicação com firmware não confirmada." : keyboardInfo==null ? "Bateria consultada; teclado não confirmado." : "Estado do firmware consultado.";
            });
        }
        AutomaticAcquisition acquisition=new AutomaticAcquisition();
        bool acquisitionEligible;
        double acquisitionTick=-1;
        void AcquisitionLog(string info){if(info!=null)DiagnosticLog.Write("ACQ_AUTO",info);}
        readonly long[] acquisitionReasons=new long[9];double nextAcquisitionReasons=-1;
        void LogAcquisitionReasons(double now,bool force){
            if(!force&&now<nextAcquisitionReasons)return;
            if(acquisitionReasons.Any(x=>x!=0))DiagnosticLog.Write("ACQ_REASON",String.Join(",",acquisitionReasons.Select(x=>x.ToString(CultureInfo.InvariantCulture)).ToArray()));
            Array.Clear(acquisitionReasons,0,acquisitionReasons.Length);nextAcquisitionReasons=now+60;
        }
        bool AcquisitionEligible(SensorBatch batch,double now){
            double load;bool known=Double.TryParse(LogNumber(batch.CpuUsage),NumberStyles.Float,CultureInfo.InvariantCulture,out load);
            double cpuAge=now-(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency,gpuAge=now-(double)batch.GpuTemperatureTick/System.Diagnostics.Stopwatch.Frequency;
            int reason=AutomaticAcquisition.EligibilityReason(ReadTemperatureValue(batch.Values[0]),ReadTemperatureValue(batch.Values[1]),known?(double?)load:null,batch.GpuLoad,batch.GpuWatts,batch.GpuPower,batch.GpuIndependent&&(batch.GpuSource??"").StartsWith("NVIDIA NVML",StringComparison.Ordinal),batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)&&String.IsNullOrEmpty(batch.AcerError),batch.TemperatureTick>0&&batch.GpuTemperatureTick>0&&cpuAge>=0&&gpuAge>=0&&Math.Max(cpuAge,gpuAge)<1.5);
            acquisitionReasons[reason]++;LogAcquisitionReasons(now,false);return reason==0;
        }
        async Task PollSensors(bool initialRead) {
            if(safetyPending || !monitorEnabled || busy || sensorBusy || pollInFlight || chargeTelemetryInFlight || (!initialRead && userActionPending) || last == null || IsDisposed || Disposing) return;
            if(pendingSmartUntil>0)startupSample=null;
            pollInFlight=true;
            int generation=intervalGeneration;
            Reading identity=last;
            int acquisitionMode=AutomaticAcquisition.Baseline;
            var selector=acquisition;
            try {
                double started=SmartNow;
                bool allowNvml=SmartActive&&OnAc;
                bool trialEligible=allowNvml&&!smartWriting&&!smartCustomOwned&&FanControl.Compatible(identity)&&identity.Calibration==0&&fanInfo!=null&&fanInfo.IsMode(1)&&fanInfo.Raw==smartExpected&&acquisitionEligible&&started-acquisitionTick>=0&&started-acquisitionTick<=3.5;
                acquisitionMode=selector.Next(trialEligible);
                int thermalPeriod=allowNvml?adaptiveCadence.Period:1000;
                // Only passive AC monitoring or a finished normal Auto trial can compare;
                // do not add diagnostics to safety recovery, manual or experimental acquisitions.
                bool compareGpu=OnAc&&!smartWriting&&!smartCustomOwned&&!recoveryGate.Pending&&fanInfo!=null&&fanInfo.IsMode(1)&&(!SmartActive||selector.Finished);
                SensorBatch batch=await Task.Run(() => Sensors.Read(identity,allowNvml,acquisitionMode==AutomaticAcquisition.Reuse,acquisitionMode==AutomaticAcquisition.Split,thermalPeriod,compareGpu));
                double duration=(SmartNow-started)*1000;
                if(IsDisposed || Disposing) return;
                if(selector==acquisition&&SmartActive&&OnAc){
                    double now=SmartNow;bool eligible=AcquisitionEligible(batch,now);
                    bool healthy=batch.TemperatureTick>0&&ReadTemperatureValue(batch.Values[0]).HasValue&&String.IsNullOrEmpty(batch.AcerError)&&batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)
                        &&(batch.GpuPower!=0||(batch.GpuIndependent&&batch.GpuSource.StartsWith("NVIDIA NVML",StringComparison.Ordinal)&&batch.GpuTemperatureTick>0));
                    double age=Math.Max(now-(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency,now-(double)batch.GpuTemperatureTick/System.Diagnostics.Stopwatch.Frequency);
                    if(trialEligible&&batch.ThermalReadPerformed){
                        bool comparable=batch.GpuPower==0&&batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1);
                        string result=selector.Observe(acquisitionMode,eligible&&comparable,true,!comparable||healthy,comparable?batch.ThermalMs:0,comparable?duration:0,comparable?age:0);
                        AcquisitionLog(result);
                        if(eligible&&result==null&&!selector.Finished)DiagnosticLog.Write("ACQ_SAMPLE",acquisitionMode+";"+LogNum(batch.ThermalMs)+";"+LogNum(duration)+";"+LogNum(age));
                    }
                    acquisitionEligible=eligible;acquisitionTick=now;
                }else acquisitionEligible=false;
                if((initialRead&&startupRunning)||pendingSmartUntil>0)startupSample=batch;
                if(recoveryGate.Pending){
                    bool valid=OnAc&&FanControl.Compatible(last)&&last.Calibration==0&&batch.ObservedMode!=null&&SafeSample(batch,batch.ObservedMode,SmartNow,false)&&(batch.GpuIndependent||batch.GpuDormant)&&duration<2000;
                    recoveryGate.Observe(valid,batch.ObservedMode==null?0UL:batch.ObservedMode.Raw,(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency);
                    if(batch.ObservedMode!=null&&batch.ObservedMode.Raw!=smartExpected)CancelPendingSmart();
                }
                string[] values=batch.Values;
                // Only update an already validated control; telemetry cannot authorize writes.
                if(fanInfo!=null && batch.ObservedMode!=null && fanInfo.Raw!=batch.ObservedMode.Raw) {
                    fanInfo=batch.ObservedMode;
                    PaintFanControls(!startupRunning && !userActionPending && !busy && !sensorBusy);
                }
                long completed=System.Diagnostics.Stopwatch.GetTimestamp();
                if(monitorEnabled && generation==intervalGeneration){
                    if(lastSampleTick!=0)actualIntervalMs=(completed-lastSampleTick)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                    lastSampleTick=completed;
                }
                bool repaint=DisplaySensors(values,initialRead||!monitorEnabled,batch.GpuIndependent&&batch.GpuPower==0);

                if(repaint){
                    SetText(intervalActual,!monitorEnabled?"Intervalo real: pausado":actualIntervalMs>0?"Intervalo real: "+actualIntervalMs.ToString("0",CultureInfo.CurrentCulture)+" ms":"Intervalo real: —");

                }
                LogBatch(batch,duration);
                if((SmartActive||outageSince>=0)&&(lastAvailabilityLog<0||SmartNow-lastAvailabilityLog>=60)){lastAvailabilityLog=SmartNow;LogAvailability();}
                if(duration>=250)DiagnosticLog.Write("SAMPLE_AGE",LogNum(batch.TemperatureTick>0?SmartNow-(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency:Double.NaN)+";"+LogNum(batch.GpuTemperatureTick>0?SmartNow-(double)batch.GpuTemperatureTick/System.Diagnostics.Stopwatch.Frequency:Double.NaN));
                if(duration>=250)DiagnosticLog.Write("POLL_STAGE",String.Join(";",new[]{duration,batch.AcerMs,batch.LocateMs,batch.ModeMs,batch.RpmMs,batch.AuxMs,batch.AcerGpuMs,batch.PwmMs,batch.CpuReadMs,batch.GpuReadMs}.Select(DiagnosticLog.CompactNumber).ToArray()));
                int? intelPeak=ReadTemperatureValue(batch.Values[0]);
                if(intelPeak.HasValue&&intelPeak.Value>=95&&!intelPeakLogged) {
                    intelPeakLogged=true;
                    DiagnosticLog.Write("THERMAL_NOTICE","Intel ESIF >=95 C; validar CPU Package e throttling; CPUuso="+batch.CpuUsage+" | modo="+(batch.ObservedMode==null?"?":batch.ObservedMode.Caption));
                } else if(intelPeak.HasValue&&intelPeak.Value<90)intelPeakLogged=false;
                await SuperviseFans(batch);
                int priorCadence=adaptiveCadence.Period;
                double measured=(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency;
                adaptiveCadence.Observe(measured,intelPeak,SmartActive&&OnAc&&!smartWriting&&!smartCustomOwned&&batch.GpuPower==3&&batch.GpuDormant&&batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)&&fanInfo!=null&&fanInfo.IsMode(1)&&String.IsNullOrEmpty(batch.AcerError)&&batch.ThermalReadPerformed&&SmartNow-measured<=.5,duration);
                if(priorCadence!=adaptiveCadence.Period)DiagnosticLog.Write("ACQ_CADENCE",priorCadence+";"+adaptiveCadence.Period+";"+LogNum(duration));
                RefreshDashboard(batch);
                if(values.All(x => x == "Não disponível")) sensorFailures++; else sensorFailures=0;
            } catch(Exception ex) {
                adaptiveCadence.Reset();acquisitionEligible=false;if(selector==acquisition)AcquisitionLog(selector.Reject(acquisitionMode,"exception"));
                DiagnosticLog.Write("POLL_ERROR",ex.Message);
                sensorFailures++;
                if(!IsDisposed && !Disposing) {
                    ResetDashboard(true);
                    DisplaySensors(Enumerable.Repeat("Não disponível",5).ToArray());


                }
            } finally {
                pollInFlight=false;
                if(!IsDisposed && !Disposing && sensorFailures>=3) {
                    if(SmartActive)StopSmartFan("Sensores indisponíveis; modo mantido.",true);
                    monitorEnabled=false; retryMonitor=!manualPause; monitorTimer.Stop();ResetDashboard(true);

                    lastSampleTick=0;actualIntervalMs=0;SetText(intervalActual,"Intervalo real: indisponível");

                    RefreshUI(); // only on a real monitoring state transition
                }
            }
        }

        async Task RefreshKeyboard() {
            if(busy || sensorBusy || last == null || last.Model != "Nitro ANV15-52" || last.Bios != "V1.60") return;
            sensorBusy = true;
            keyboardOperationState = "Sincronizando…";
            RefreshUI();
            try {
                keyboardInfo = await Task.Run(() => KeyboardControl.Read());
                keyboardOperationState="";
                operationStatus = "";
            } catch(Exception ex) {
                keyboardInfo = null;
                keyboardOperationState = "Falha";
                operationStatus = "Teclado indisponível: " + ex.Message;

            } finally {
                sensorBusy = false;
                RefreshUI();
            }
        }
        async Task ChangeKeyboardAndRefresh(bool target) {
            await ChangeKeyboard(target);
            if(keyboardInfo == null && last != null && !IsDisposed && !Disposing) {
                string failure = operationStatus;
                await RefreshKeyboard();
                operationStatus = failure;
            }
        }
        async Task ChangeKeyboard(bool enableTimeout30) {
            if(!CanWriteKeyboard() || keyboardInfo.TimeoutEnabled == enableTimeout30) return;
            bool resumeMonitor = monitorEnabled;
            monitorTimer.Stop();
            ulong expectedRaw = keyboardInfo.Raw;
            sensorBusy = true;
            keyboardOperationState = enableTimeout30 ? "Aplicando 30 s…" : "Aplicando sempre ligada…";
            RefreshUI();
            try {
                keyboardInfo = await Task.Run(() => KeyboardControl.Write(enableTimeout30, expectedRaw));
                if(keyboardInfo!=null&&keyboardInfo.Supported&&keyboardInfo.TimeoutEnabled==enableTimeout30){prefs.keyboard.timeoutEnabled=enableTimeout30;SavePrefs();}
                keyboardOperationState="";
                operationStatus = "Teclado atualizado.";
            } catch(Exception ex) {
                keyboardInfo = null;
                keyboardOperationState = "Falha";
                operationStatus = "Teclado não confirmado: " + ex.Message;

            } finally {
                sensorBusy = false;
                if(resumeMonitor && !IsDisposed && !Disposing) monitorTimer.Start();
                RefreshUI();
            }
        }

        async Task ChangeLimit(int target) {
            if(!CanWriteBattery() || last.Limit == target) return;
            await ExecuteBattery(target);
            if(last!=null&&last.Limit==target){prefs.battery.chargeLimit80=target==80;SavePrefs();}
        }
        async Task ExecuteBattery(int? target) {
            if(busy || sensorBusy) return;
            if(target.HasValue && !CanWriteBattery()) return;
            string auth = last == null ? null : last.Identity;
            busy = true;
            operationStatus = target.HasValue ? "Aplicando limite…" : "Sincronizando bateria…";
            RefreshUI();
            try {
                last = await Task.Run(() => Hardware.Run(target, auth));
                operationStatus = target.HasValue ? "Limite confirmado." : "";
                if(last.Calibration != 0) operationStatus += " Calibração ativa.";
            } catch(Exception ex) {
                last = null; keyboardInfo=null; fanInfo=null;
                StopMonitor(); retryMonitor=!manualPause;
                DisplaySensors(Enumerable.Repeat("Não disponível",5).ToArray());
                operationStatus = "Bateria não confirmada: " + ex.Message;

            } finally {
                busy = false;
                RefreshUI();
            }
        }
    }
}
