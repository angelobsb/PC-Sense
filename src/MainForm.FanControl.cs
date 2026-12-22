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
        void StopSmartFan(string reason,bool warn,bool restore=true) {
            bool wasActive=SmartActive;
            if(wasActive){
                acquisitionEligible=false;LogAcquisitionReasons(SmartNow,true);AcquisitionLog("end;"+acquisition.Chosen+";"+acquisition.Summary);
                SaveShadowLearning();
                if(activeSince>=0){activeTotal+=SmartNow-activeSince;activeSince=-1;}
                smartPolicy.Shadow.Reset();
                DiagnosticLog.Write("APTC_SUMMARY",smartPolicy.Shadow.CompactSummary);
                DiagnosticLog.Write("RISK_QUALITY",smartPolicy.Shadow.RiskQuality);
                DiagnosticLog.Write("APTC_ABLATION",smartPolicy.Shadow.AblationSummary);
                DiagnosticLog.Write("SMART_STOP",String.IsNullOrEmpty(reason)?"Solicitação do usuário":reason);
                LogAvailability();
            }
            smartPolicy=null; smartWatchdog.Stop(); smartStatus=reason;
            if(smartSession!=null){smartSession.Cancel();smartSession.Dispose();smartSession=null;}
            if(restore&&smartCustomOwned) QueueSafeRestore();
            if(wasActive && warn) {
                operationStatus="Inteligente: "+reason;
                if(tray!=null)tray.ShowBalloonTip(5000,"NitroSense Lite — Inteligente inativo",reason+" Verifique a refrigeração.",ToolTipIcon.Warning);
            }
            if(!IsDisposed && !Disposing)RefreshUI();
        }
        async Task<bool> RestoreCustomSafe() {
            if(!smartCustomOwned)return true;
            Reading identity=last;
            sensorBusy=true;RefreshUI();
            try {
                fanInfo=await Task.Run(()=>{
                    var observed=FanControl.Read(identity);
                    // Never overwrite an externally selected native mode.
                    if(!observed.IsMode(3)) {
                        if(observed.IsMode(1)||observed.IsMode(2))return observed;
                        throw new InvalidOperationException("Modo misto externo; restauração não autorizada.");
                    }
                    return FanControl.Write(identity,observed.Raw,OnAc?2:1);
                });
                if(fanInfo==null||(!fanInfo.IsMode(1)&&!fanInfo.IsMode(2)))throw new InvalidOperationException("Saída de Custom não confirmada.");
                smartCustomOwned=false;
                DiagnosticLog.Write("PWM_SAFE_MODE",fanInfo.Caption+" "+DiagnosticLog.Raw(fanInfo.Raw));return true;
            } catch(Exception ex) {
                fanError=ex.Message;DiagnosticLog.Write("PWM_SAFE_ERROR",ex.Message);return false;
            } finally {sensorBusy=false;if(!IsDisposed&&!Disposing)RefreshUI();}
        }
        async void QueueSafeRestore() {
            if(safetyPending||IsDisposed||Disposing)return;
            safetyPending=true;RefreshUI();
            try {
                while((pollInFlight||chargeTelemetryInFlight||userActionPending||busy||sensorBusy)&&!IsDisposed&&!Disposing)await Task.Delay(80);
                if(IsDisposed||Disposing)return;
                if(!await RestoreCustomSafe()) {
                    smartStatus="Falha na recuperação; verifique a ventilação";
                    if(tray!=null)tray.ShowBalloonTip(8000,"NitroSense Lite — falha térmica","Não foi possível sair de Custom. Interrompa a carga, selecione Máximo ou desligue o computador.",ToolTipIcon.Error);
                }
            } finally {safetyPending=false;if(!IsDisposed&&!Disposing)RefreshUI();}
        }
        void CheckSmartWatchdog() {
            if(!SmartActive || IsDisposed || Disposing || exitRequested)return;
            if(!OnAc) { StopSmartFan("Alimentação pela tomada interrompida; recuperação solicitada.",true); return; }
            if(!monitorEnabled || !FanControl.Compatible(last)) { StopSmartFan("Monitoramento ou hardware indisponível; recuperação solicitada.",true); return; }
            if(SmartNow-smartLastBatch>(smartWriting?20:8)){
                bool native=!smartWriting&&!smartCustomOwned&&fanInfo!=null&&(fanInfo.IsMode(1)||fanInfo.IsMode(2));
                bool retry=native&&WantsSmart(prefs)&&!manualPause&&recoveryGate.Arm(smartExpected);
                communicationStops++;if(outageSince<0)outageSince=SmartNow;
                StopSmartFan("Comunicação sem resposta; recuperação solicitada.",true);
                if(retry){pendingSmartUntil=SmartNow+120;recoveryChecks=0;nextRecoveryCheck=0;startupSample=null;WaitSmart("recuperação: três leituras nativas válidas");DiagnosticLog.Write("SMART_RETRY",recoveryGate.Attempts.ToString());}
                else recoveryGate.Cancel();
            }
        }
        async Task EnableSmartFan() {
            if(SmartActive)return;
            if(!startupRunning&&!restoringSmart)CancelPendingSmart();
            if(!OnAc || !monitorEnabled || !FanControl.Compatible(last)) {
                if(restoringSmart)return;
                MessageBox.Show(this,!OnAc?"Conecte o carregador para ativar o modo Inteligente.":!monitorEnabled?"Ative a coleta de sensores para usar o modo Inteligente.":FanControlUniversal.HasAcerWmi() ? "Hardware não confirmado." : "Controle de ventoinha indisponível neste PC (somente monitoramento).","PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
            }
            await RefreshFans();
            if(IsDisposed || Disposing || exitRequested)return;
            if(!OnAc || fanInfo==null || (!fanInfo.IsMode(1) && !fanInfo.IsMode(2))) {
                if(restoringSmart)return;
                MessageBox.Show(this,!OnAc?"Conecte o carregador para ativar o modo Inteligente.":"Modo Auto ou Máximo não confirmado pelo firmware. "+fanError,"PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;
            }
            if(restoringSmart && (pendingSmartUntil<=0||SmartNow>pendingSmartUntil||!WantsSmart(prefs)||
               !monitorEnabled||!FanControl.Compatible(last)||last.Calibration!=0||
               !SafeSample(startupSample,fanInfo,SmartNow,false)||(recoveryGate.Pending&&(recoveryGate.Samples<3||fanInfo.Raw!=smartExpected))))return;
            pendingSmartUntil=0;
            if(recoveryGate.Pending){recoveredStops++;recoveryGate.Cancel();}
            if(outageSince>=0){outageTotal+=SmartNow-outageSince;outageSince=-1;}
            activeSince=SmartNow;lastNativeReturn=-1;shortRebounds=0;LogAvailability();
            smartExpected=fanInfo.Raw;smartPolicy=new SmartFanPolicy();acquisition=new AutomaticAcquisition();acquisitionEligible=false;acquisitionTick=-1;nextShadowSave=nextShadowSummary=-1;if(prefs.fans.predictiveLearning)smartPolicy.Shadow.RestoreLearned(prefs.fans.shadowEnsembleV20,prefs.fans.shadowRiskV20);if(prefs.fans.motionCalibrated)smartPolicy.Motion.Restore(prefs.fans.motionCpuRate,prefs.fans.motionGpuRate,prefs.fans.motionCpuFloor,prefs.fans.motionGpuFloor,prefs.fans.motionResponse);smartPolicy.Motion.RestoreBins(prefs.fans.motionCpuBins,prefs.fans.motionGpuBins,prefs.fans.motionBinCounts);if(fanInfo.IsMode(2))smartPolicy.NativeMax(SmartNow);else smartPolicy.NativeAuto(SmartNow);smartCustomOwned=false;smartSession=new CancellationTokenSource();smartStatus="Aguardando leitura";smartLastBatch=SmartNow;
            DiagnosticLog.Write("SMART_START","Auto Acer prioritário; ESIF 85 C/3 s, 90 C/1 s fora de Auto nativo, 95 C imediato; GPU 78 C imediato; reforço RPM insuficiente 8 s; recuperação Max CPU<=75 GPU<=73 por 3 amostras/2 s. Esperado="+DiagnosticLog.Raw(smartExpected));
            // Safety cadence is never slowed by the user-selected passive interval.
            intervalSelecting=true;intervalButtons[0].Checked=true;intervalSelecting=false;
            intervalGeneration++;lastSampleTick=0;actualIntervalMs=0;
            monitorTimer.Interval=1000;
            DiagnosticLog.Write("INTERVAL","supervisão térmica=1000ms; seleção passiva bloqueada durante Inteligente");
            smartWatchdog.Start();RefreshUI();
            if(!restoringSmart){prefs.fans.preferredMode="Intelligent";prefs.monitoring.enabled=true;SavePrefs();}
        }
        async Task SelectManualFan(int target) {
            CancelPendingSmart();
            StopSmartFan("",false,false);
            await ChangeFanMode(target);
            if(fanInfo!=null&&fanInfo.IsMode(target)){
                prefs.fans.preferredMode=target==1?"Auto":"Maximum";SavePrefs();ApplyInterval();
            }
            if(smartCustomOwned) {
                if(fanInfo!=null&&(fanInfo.IsMode(1)||fanInfo.IsMode(2)))smartCustomOwned=false;
                else if(!await RestoreCustomSafe() && FanControlUniversal.HasAcerWmi())MessageBox.Show(this,"Não foi possível restaurar modo nativo. Interrompa a carga e desligue se necessário.","PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        static int? ReadTemperatureValue(string value) {
            int number;
            return value!=null && value.EndsWith(" °C",StringComparison.Ordinal) && Int32.TryParse(value.Substring(0,value.Length-3),NumberStyles.Integer,CultureInfo.InvariantCulture,out number) && number>=1 && number<=125?(int?)number:null;
        }
        static int Rpm(string text) {
            int n;return text!=null&&text.EndsWith(" RPM",StringComparison.Ordinal)&&Int32.TryParse(text.Substring(0,text.Length-4),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)&&n>=0&&n<=15000?n:-1;
        }
        async Task SuperviseFans(SensorBatch batch) {
            if(!SmartActive||userActionPending||exitRequested||IsDisposed||Disposing)return;
            CheckSmartWatchdog();if(!SmartActive)return;
            double now=SmartNow;smartLastBatch=now;
            var observed=batch.ObservedMode;
            if(observed==null||observed.Raw!=smartExpected||(!observed.IsMode(1)&&!observed.IsMode(2)&&!observed.IsMode(3))) {
                StopSmartFan("Modo alterado ou não confirmado; recuperação solicitada.",true);return;
            }
            fanInfo=observed;
            var policy=smartPolicy;
            double sample=(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency;
            bool fresh=sample>0&&now>=sample&&now-sample<=SmartFanPolicy.FreshSeconds;
            bool newSample=fresh&&sample>policy.LastSample;
            bool gap=policy.LastSample>0&&sample-policy.LastSample>4;
            double dt=policy.LastSample>0?sample-policy.LastSample:1;
            if(newSample)policy.LastSample=sample;
            if(gap){policy.CoolSince=policy.CpuCoolSince=policy.GpuCoolSince=policy.IdleSince=policy.WarmSince=policy.HotSince=policy.VeryHotSince=-1;policy.CoolSamples=0;}
            int? cpu=ReadTemperatureValue(batch.Values[0]),gpu=ReadTemperatureValue(batch.Values[1]);
            int cr=Rpm(batch.Values[3]),gr=Rpm(batch.Values[4]);
            // Use distinct, contiguous readings for short CPU bursts; preserve immediate
            // emergency at 95 C, GPU >=78 C or missing/stale CPU data. OEM Auto remains active.
            if(newSample)policy.ObserveHeat(cpu,sample,gap);
            bool nativeAuto=observed.IsMode(1);
            string emergency=policy.EmergencyReason(cpu,gpu,fresh,sample,nativeAuto);
            bool hot=emergency.Length!=0;
            bool nativeMax=observed.IsMode(2),custom=observed.IsMode(3);
            double loadValue;double? contextLoad=Double.TryParse((batch.CpuUsage??"").TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out loadValue)?(double?)loadValue:null;
            if(newSample){
                string motion=policy.Motion.Observe(nativeAuto?1:nativeMax?2:3,sample,cr,gr,cpu,contextLoad,batch.GpuPower);
                if(motion!=null)DiagnosticLog.Write("FAN_MOTION",motion);
                if(policy.Motion.Changed){
                    prefs.fans.motionCalibrated=true;prefs.fans.motionCpuRate=policy.Motion.CpuRate;prefs.fans.motionGpuRate=policy.Motion.GpuRate;
                    prefs.fans.motionCpuFloor=policy.Motion.CpuFloor;prefs.fans.motionGpuFloor=policy.Motion.GpuFloor;prefs.fans.motionResponse=policy.Motion.Response;
                    prefs.fans.motionCpuBins=policy.Motion.ExportCpuBins();prefs.fans.motionGpuBins=policy.Motion.ExportGpuBins();prefs.fans.motionBinCounts=policy.Motion.ExportBinCounts();
                    SavePrefs();
                }
            }
            if(nativeMax&&policy.LastChange>=0&&now-policy.LastChange>=5&&(cr<5000||gr<5000)) {
                StopSmartFan("Máximo informado mas RPM insuficiente; interrompa a carga e verifique a refrigeração.",true);return;
            }
            bool gpuKnown=batch.GpuDormant||batch.GpuIndependent&&gpu.HasValue;
            if(newSample)policy.Filter(cpu,gpu,dt,gap);
            int? fc=policy.FilterCpu,fg=policy.FilterGpu;
            // Native Auto is the default thermal controller. Missing GPU telemetry alone
            // does not prove overheating; do not override native cooling for that reason.
            // Never forget a measured hot GPU until qualified cooling evidence returns.
            if(newSample) {
                if(gpu.HasValue&&gpu.Value>=78)policy.GpuHotLatched=true;
                else if(gpuKnown&&(!gpu.HasValue||gpu.Value<=73))policy.GpuHotLatched=false;
            }
            bool gpuSafeForAuto=!policy.GpuHotLatched&&(!gpu.HasValue||gpu.Value<=(nativeMax?73:65));
            // Recovery uses current, distinct samples, not the slow rising-temperature filter.
            // Auto restores the complete OEM curve; it is not a command to stop fans.
            bool idle=fresh&&!hot&&cpu.HasValue&&cpu.Value<=(nativeMax?75:60)&&gpuSafeForAuto;
            bool cpuNeedsHelp=fresh&&cpu.HasValue&&fc.HasValue&&
                ((cpu.Value>=70&&fc.Value>=68&&cr<1000)||
                 (cpu.Value>=75&&fc.Value>=73&&cr<3000)||
                 (cpu.Value>=80&&fc.Value>=75&&cr<3500));
            bool gpuNeedsHelp=fresh&&gpu.HasValue&&fg.HasValue&&gpu.Value>=73&&fg.Value>=70&&gr<2500;
            bool warm=cpuNeedsHelp||gpuNeedsHelp;
            if(gap||!nativeAuto||!cpuNeedsHelp)policy.PredictCpuSince=-1;
            if(newSample&&nativeAuto&&cpuNeedsHelp&&policy.PredictCpuSince<0)policy.PredictCpuSince=sample;
            if(newSample) {
                if(!idle){policy.IdleSince=-1;policy.CoolSamples=0;}
                else {if(policy.IdleSince<0)policy.IdleSince=sample;policy.CoolSamples++;}
                if(!warm)policy.WarmSince=-1;else if(policy.WarmSince<0)policy.WarmSince=sample;
            }
            bool intervention=newSample&&warm&&policy.WarmSince>=0&&sample-policy.WarmSince>=8;
            double recoveryDwell=nativeMax&&shortRebounds>0?Math.Min(8,3+shortRebounds*2):2;
            bool cooled=newSample&&idle&&policy.CoolSamples>=3&&sample-policy.IdleSince>=recoveryDwell;
            // If Custom loses GPU evidence, hand the whole thermal policy back to firmware
            // at moderate CPU temperature instead of pinning the GPU fan at 100%.
            bool lostGpuReturn=custom&&newSample&&fresh&&!hot&&!gpuKnown&&gpuSafeForAuto&&cpu.HasValue&&cpu.Value<=70;
            // A short CPU-only burst can safely hand control back to the entire OEM
            // curve before the normal <=60 C recovery point. Never command a lower PWM.
            bool dormantCool=batch.GpuDormant&&gpuSafeForAuto&&(!gpu.HasValue||gpu.Value<=60);
            string context=null;
            if(predictionEnabled&&prefs.fans.predictiveLearning&&OnAc){
                try{context=processLaunch.Context();}catch(Exception ex){DiagnosticLog.Write("PREDICT_CONTEXT_ERROR",ex.GetType().Name);}
            }
            if(custom&&context!=policy.BriefContext)policy.ForgetBriefContext();
            bool learnedRecovery=custom&&prefs.fans.predictiveControl&&context!=null&&
                context==policy.BriefContext&&prediction.Context.CanCool(context);
            bool briefRecovery=false;
            if(custom){
                if(!fresh||hot||gap||!dormantCool||!cpu.HasValue||cpu.Value>=85)policy.CancelBriefRecovery();
                else if(newSample){
                    double percentSample=(double)batch.PercentTick/System.Diagnostics.Stopwatch.Frequency;
                    double recoveryLoad;
                    string cpuLoad=batch.CpuUsage;
                    double? briefLoad=cpuLoad!=null&&cpuLoad.EndsWith("%",StringComparison.Ordinal)&&
                        Double.TryParse(cpuLoad.Substring(0,cpuLoad.Length-1),NumberStyles.Float,CultureInfo.InvariantCulture,out recoveryLoad)?(double?)recoveryLoad:null;
                    bool verifiedCustom=!policy.VerifyEntry&&!policy.PendingResponse&&policy.LastChange>=0&&
                        now-policy.LastChange>=3&&percentSample>policy.LastChange&&now>=percentSample&&now-percentSample<=3&&
                        batch.CpuPercent==policy.Cpu&&batch.GpuPercent==policy.Gpu&&cr>=1800&&gr>=1800&&
                        (policy.Cpu!=100||cr>=5000)&&(policy.Gpu!=100||gr>=5000);
                    briefRecovery=policy.ObserveBriefRecovery(sample,cpu,briefLoad,true,dormantCool,verifiedCustom,learnedRecovery);
                }
            }else policy.CancelBriefRecovery();
            bool fastReturn=briefRecovery&&!cooled&&!lostGpuReturn;
            bool goAuto=!nativeAuto&&(cooled||lostGpuReturn||fastReturn);
            bool needMax=!nativeMax&&(hot||(!goAuto&&custom&&!gpuKnown)||
                (nativeAuto&&intervention&&(cr<0||gr<0)));
            // Emergency decisions above remain independent of prediction. Only the already
            // supported Auto -> verified Custom entry may be advanced; never request Max here.
            if(nativeAuto&&!needMax&&!goAuto)ObservePrediction(batch,context);
            else {prediction.Invalidate();prediction.Context.Invalidate();}
            double gpuTick=(double)batch.GpuTemperatureTick/System.Diagnostics.Stopwatch.Frequency;
            bool gpuFreshForPrediction=batch.GpuDormant||(batch.GpuIndependent&&gpu.HasValue&&
                gpuTick>0&&now>=gpuTick&&now-gpuTick<=SmartFanPolicy.FreshSeconds);
            bool earlyEntry=!intervention&&nativeAuto&&!needMax&&newSample&&!gap&&cpuNeedsHelp&&gpuSafeForAuto&&
                gpuKnown&&gpuFreshForPrediction&&cr>=0&&gr>=0&&cpu.HasValue&&cpu.Value<85&&OnAc&&
                predictionEnabled&&predictionLoaded&&prefs.fans.predictiveControl&&
                policy.PredictCpuSince>=0&&sample-policy.PredictCpuSince>=4&&prediction.Context.CanHeat(context,sample);
            bool directEntry=nativeAuto&&!needMax&&(intervention||earlyEntry)&&gpuKnown&&cr>=0&&gr>=0;
            // Independent of process inventory and its failure state; honors the existing
            // learning preference. APTC output is diagnostic ONLY, never a command or veto.
            if(prefs.fans.predictiveLearning&&!policy.ShadowDisabled&&OnAc) {
                try {
                    if(!fresh||!cpu.HasValue||gap){policy.Shadow.Reset();}
                    if(newSample&&fresh&&cpu.HasValue) {
                        double parsed;
                        string rawLoad=batch.CpuUsage;
                        double? shadowLoad=rawLoad!=null&&rawLoad.EndsWith("%",StringComparison.Ordinal)&&
                            Double.TryParse(rawLoad.Substring(0,rawLoad.Length-1),NumberStyles.Float,CultureInfo.InvariantCulture,out parsed)?(double?)parsed:null;
                        bool qualifiedCool=gpuKnown&&gpuFreshForPrediction&&gpuSafeForAuto&&
                            (!gpu.HasValue||gpu.Value<=60);
                        string info=policy.Shadow.Observe(sample,cpu,shadowLoad,cr,gr,qualifiedCool,
                            nativeAuto?1:nativeMax?2:3,nativeAuto&&!needMax&&!directEntry&&!hot,ReadTemperatureValue(batch.Values[2]),policy.Motion.CpuRate,policy.Motion.GpuRate,policy.Motion.ContextFloor(true,cpu,contextLoad,batch.GpuPower),policy.Motion.ContextFloor(false,cpu,contextLoad,batch.GpuPower),policy.Motion.Response,batch.GpuIndependent?gpu:null,batch.GpuLoad,batch.GpuWatts);
                        if(info!=null)DiagnosticLog.Write("APTC_SHADOW",info);
                        if(SmartNow>=nextShadowSummary)LogShadowSummary();
                        if(SmartNow>=nextShadowSave)SaveShadowLearning();
                    }
                }catch(Exception ex){policy.ShadowDisabled=true;DiagnosticLog.Write("APTC_ERROR",ex.GetType().Name);}
            }else if(!policy.ShadowDisabled)policy.Shadow.Reset();
            if(!nativeAuto||needMax||directEntry){lastIdleLog=-1;lastIdleWarm=null;}
            if(nativeAuto&&!needMax&&!directEntry) {
                smartStatus="Auto supervisionado; curva Acer prioritária";
                if(newSample&&(prefs.monitoring.detailedLog||lastIdleWarm!=warm||lastIdleLog<0||sample-lastIdleLog>=60||cpu.HasValue&&cpu.Value>=85)){
                    lastIdleWarm=warm;lastIdleLog=sample;
                    DiagnosticLog.Write("SMART_IDLE","filtro="+fc+" rapido="+policy.HeatFilterCpu+" filtroGPU="+fg+" reforço="+warm+" segundos="+(policy.WarmSince<0?0:sample-policy.WarmSince).ToString("0.0",CultureInfo.InvariantCulture));
                }
                return;
            }
            int tc=policy.Cpu,tg=policy.Gpu;
            bool enter=false,write=false;
            if(directEntry) {
                prediction.ConsumeAnticipation();
                if(earlyEntry)DiagnosticLog.Write("PREDICT_ACTION","Entrada Custom antecipada por contexto de uso; mesmos alvos e confirmações; Intel="+cpu+" RPM="+cr+"/"+gr);
                // Never intentionally reduce the observed native speed during takeover.
                // 70 RPM/% is a conservative conversion of the logged response, not a calibration guarantee.
                tc=Math.Min(100,Math.Max(50,Math.Max(ProgressiveFanCurve.CpuTarget(fc,fg,batch.GpuIndependent,batch.GpuDormant,fresh),5*(int)Math.Ceiling(cr/350.0))));
                tg=Math.Min(100,Math.Max(40,Math.Max(ProgressiveFanCurve.GpuTarget(fg,fc,batch.GpuIndependent,batch.GpuDormant,fresh),5*(int)Math.Ceiling(gr/350.0))));
                enter=true;write=true;
            } else if(custom&&!needMax&&!goAuto) {
                // A measured drop or lost tachometer after settling is a fault, not a reason to reduce more.
                double elapsed=now-policy.LastChange;
                if(elapsed>=3&&(cr<1800||gr<1800||(tc==100&&cr<5000)||(tg==100&&gr<5000))) {
                    DiagnosticLog.Write("PWM_RPM_FAULT","CPU="+cr+" GPU="+gr+" alvo="+tc+"/"+tg);
                    StopSmartFan("RPM insuficiente ou indisponível em Custom; recuperação solicitada.",true);return;
                }
                if(policy.VerifyEntry&&elapsed>=3) {
                    if(cr+350<policy.BeforeCpuRpm||gr+350<policy.BeforeGpuRpm) {
                        StopSmartFan("Rotação caiu na entrada em Custom; recuperação solicitada.",true);return;
                    }
                    policy.VerifyEntry=false;
                    DiagnosticLog.Write("PWM_ENTRY_RPM","Entrada confirmada CPU="+cr+" GPU="+gr);
                }
                double pt=(double)batch.PercentTick/System.Diagnostics.Stopwatch.Frequency;
                if(pt>policy.LastChange&&(batch.CpuPercent!=tc||batch.GpuPercent!=tg)) {
                    StopSmartFan("Leitura percentual divergente; recuperação solicitada.",true);return;
                }
                if(elapsed>5&&(pt<=policy.LastChange||now-pt>3)) {
                    StopSmartFan("Confirmação percentual expirada; recuperação solicitada.",true);return;
                }
                if(policy.PendingResponse&&elapsed>=5) {
                    bool cpuMoved=policy.BeforeCpu==tc||policy.BeforeCpu<tc||policy.BeforeCpuRpm-cr>=120;
                    bool gpuMoved=policy.BeforeGpu==tg||policy.BeforeGpu<tg||policy.BeforeGpuRpm-gr>=120;
                    DiagnosticLog.Write("PWM_RESPONSE","antes="+policy.BeforeCpuRpm+"/"+policy.BeforeGpuRpm+" atual="+cr+"/"+gr+" CPU="+cpuMoved+" GPU="+gpuMoved);
                    if(policy.BeforeCpu>tc)policy.CpuPlateau=cpuMoved?0:policy.CpuPlateau+1;
                    if(policy.BeforeGpu>tg)policy.GpuPlateau=gpuMoved?0:policy.GpuPlateau+1;
                    if(policy.CpuPlateau>=3||policy.GpuPlateau>=3||(tc<40&&policy.BeforeCpu>tc&&!cpuMoved)||(tg<40&&policy.BeforeGpu>tg&&!gpuMoved)){StopSmartFan("Redução sem resposta suficiente de RPM; recuperação solicitada.",true);return;}
                    policy.PendingResponse=false;
                }
                int dc=ProgressiveFanCurve.CpuTarget(fc,fg,batch.GpuIndependent,batch.GpuDormant,fresh);
                if(cpu.HasValue&&cpu.Value>=75&&policy.HeatFilterCpu.HasValue&&policy.HeatFilterCpu.Value>fc.GetValueOrDefault())
                    dc=Math.Max(dc,ProgressiveFanCurve.CpuTarget(Math.Min(cpu.Value,policy.HeatFilterCpu.Value),fg,batch.GpuIndependent,batch.GpuDormant,fresh));
                int dg=ProgressiveFanCurve.GpuTarget(fg,fc,batch.GpuIndependent,batch.GpuDormant,fresh);
                if(cpu.Value>=80||(gpu.HasValue&&gpu.Value>=75)) {
                    dc=Math.Max(dc,ProgressiveFanCurve.CpuTarget(cpu,gpu,batch.GpuIndependent,batch.GpuDormant,fresh));
                    dg=Math.Max(dg,ProgressiveFanCurve.GpuTarget(gpu,cpu,batch.GpuIndependent,batch.GpuDormant,fresh));
                }
                // Independent cool windows; add 3 C hysteresis to BOTH components for reductions.
                int? biasedCpu=cpu.HasValue&&fc.HasValue?(int?)(Math.Max(cpu.Value,fc.Value)+3):null;
                int? validGpu=(batch.GpuIndependent||batch.GpuDormant)?gpu:null;
                int? biasedGpu=validGpu.HasValue?(int?)(Math.Max(validGpu.Value,fg??validGpu.Value)+3):null;
                int lowerC=ProgressiveFanCurve.CpuTarget(biasedCpu,biasedGpu,batch.GpuIndependent,batch.GpuDormant,fresh);
                int lowerG=ProgressiveFanCurve.GpuTarget(biasedGpu,biasedCpu,batch.GpuIndependent,batch.GpuDormant,fresh);
                // A valid Acer fallback may raise demand; it never establishes independent GPU temperature.
                if(gpu.HasValue&&gpu.Value>=65)lowerC=Math.Max(lowerC,dc);
                if(newSample) {
                    if(lowerC>=tc)policy.CpuCoolSince=-1;else if(policy.CpuCoolSince<0)policy.CpuCoolSince=now;
                    if(lowerG>=tg)policy.GpuCoolSince=-1;else if(policy.GpuCoolSince<0)policy.GpuCoolSince=now;
                }
                bool ready=newSample&&elapsed>=5&&!policy.PendingResponse&&!policy.VerifyEntry&&pt>policy.LastChange&&now-pt<=3&&cr>=1800&&gr>=1800&&cpu.Value<70&&(!gpu.HasValue||gpu.Value<70);
                bool increasing=dc>tc||dg>tg;
                bool coolC=ready&&!increasing&&policy.CpuCoolSince>=0&&now-policy.CpuCoolSince>=5;
                bool coolG=ready&&!increasing&&policy.GpuCoolSince>=0&&now-policy.GpuCoolSince>=5;
                // Reduction hysteresis must never become an acceleration request.
                // Rate limit normal increases; critical/fault paths above are immediate.
                bool ramp=newSample&&elapsed>=3&&!policy.VerifyEntry;
                tc=dc>tc?(!gpuKnown?dc:ramp?Math.Min(dc,tc+5):tc):ProgressiveFanCurve.Step(tc,Math.Min(tc,lowerC),coolC);
                tg=dg>tg?(!gpuKnown?dg:ramp?Math.Min(dg,tg+5):tg):ProgressiveFanCurve.Step(tg,Math.Min(tg,lowerG),coolG);
                if(newSample)DiagnosticLog.Write("SMART_CURVE","Intel="+cpu+" filtro="+fc+" GPU="+gpu+" filtroGPU="+fg+" independente="+batch.GpuIndependent+" D3 qualificado="+batch.GpuDormant+" alvo="+dc+"/"+dg+" redução="+lowerC+"/"+lowerG+" permitido="+coolC+"/"+coolG+" próximo="+tc+"/"+tg);
                write=tc!=policy.Cpu||tg!=policy.Gpu;
                smartStatus="Custom "+policy.Cpu+"/"+policy.Gpu+"%";
            } else if(nativeMax) {
                // Do not re-enter Custom at 100% after an emergency. Wait for fresh
                // recovery readings, then let the OEM curve decelerate naturally.
                smartStatus="Máximo de segurança; retorno ao Auto "+policy.CoolSamples+"/3";
                if(newSample)DiagnosticLog.Write("SMART_RECOVERY",(cpu.HasValue?cpu.ToString():"?")+","+(gpu.HasValue?gpu.ToString():"?")+","+(policy.GpuHotLatched?1:0)+","+policy.CoolSamples+","+(goAuto?1:0)+","+(hot?1:0)+","+emergency);
            }
            if(!needMax&&!write&&!goAuto)return;
            Reading identity=last;ulong expected=smartExpected;CancellationToken token=smartSession.Token;
            if(!needMax&&enter)smartCustomOwned=true; // set before any possible custom write
            smartWriting=true;sensorBusy=true;RefreshUI();
            try {
                DiagnosticLog.Write("SMART_DECISION",goAuto?(fastReturn?(learnedRecovery?"Auto supervisionado: retorno rápido previsto pelo histórico de uso":"Auto supervisionado: retorno rápido após pico curto CPU"):lostGpuReturn?"Auto supervisionado: GPU sem leitura; firmware assume":"Auto supervisionado: 3 amostras de recuperação"):needMax?"Máximo de segurança: "+(hot?emergency:custom?"GPU sem leitura em Custom":"RPM indisponível sob carga"):"Custom CPU="+tc+" GPU="+tg+" entrada="+enter);
                FanModeInfo confirmed;
                acquisitionEligible=false;
                if(goAuto||needMax)policy.Motion.Begin(goAuto?1:2,SmartNow,cr,gr);
                if(nativeMax&&goAuto){double dwell=shortRebounds>0?Math.Min(8,3+shortRebounds*2):0;DiagnosticLog.Write("HYST_SHADOW","return;"+DiagnosticLog.CompactNumber(dwell)+";"+shortRebounds);}
                if(nativeAuto&&needMax&&lastNativeReturn>=0){double elapsed=SmartNow-lastNativeReturn;if(elapsed<=20)shortRebounds=Math.Min(3,shortRebounds+1);else shortRebounds=Math.Max(0,shortRebounds-1);DiagnosticLog.Write("HYST_SHADOW","rebound;"+DiagnosticLog.CompactNumber(elapsed)+";"+shortRebounds);lastNativeReturn=-1;}
                if(goAuto)confirmed=await Task.Run(()=>FanControl.Write(identity,expected,1,true,()=>!token.IsCancellationRequested&&OnAc&&SmartNow-sample<=SmartFanPolicy.FreshSeconds));
                else if(needMax)confirmed=await Task.Run(()=>FanControl.Write(identity,expected,2,true,()=>!token.IsCancellationRequested&&OnAc,true));
                else {
                    // If lowering is justified by D3, recheck it immediately before each firmware write.
                    bool dormantReduction=batch.GpuDormant&&!batch.GpuIndependent&&(enter||tg<policy.Gpu||tc<policy.Cpu);
                    confirmed=await Task.Run(()=>FanControl.WriteProgressive(identity,expected,policy.Cpu,policy.Gpu,tc,tg,()=>!token.IsCancellationRequested&&OnAc&&SmartNow-sample<=SmartFanPolicy.FreshSeconds&&(!dormantReduction||GpuPowerState.Read()==3)));
                }
                if(IsDisposed||Disposing)return;
                fanInfo=confirmed;
                if((needMax||goAuto)&&confirmed!=null&&(confirmed.IsMode(2)||confirmed.IsMode(1)))smartCustomOwned=false;
                if(!SmartActive)return;
                smartExpected=confirmed.Raw;smartLastBatch=SmartNow;
                if(goAuto) {if(nativeMax)lastNativeReturn=SmartNow;policy.NativeAuto(SmartNow);smartStatus="Auto supervisionado";}
                else if(needMax) {policy.NativeMax(SmartNow);smartStatus="Máximo confirmado";}
                else {policy.Changed(SmartNow,tc,tg,cr,gr);if(directEntry){policy.PendingResponse=false;policy.VerifyEntry=true;policy.BeginBriefRecovery(sample,cpu,dormantCool,context);}smartStatus="Custom "+tc+"/"+tg+"% confirmado (RPM em verificação)";}
            } catch(Exception ex) {
                fanError=ex.Message;DiagnosticLog.Write("SMART_ERROR",ex.Message);
                // If custom failed (including preload), restore native mode once and halt trials.
                if(SmartActive)StopSmartFan("Controle percentual não confirmado: "+ex.Message,true);
            } finally {smartWriting=false;sensorBusy=false;if(!IsDisposed&&!Disposing)RefreshUI();}
        }

        async Task RefreshFans() {
            if(IsDisposed || Disposing) return;
            if(!FanControl.Compatible(last)) { fanInfo=null; fanError=FanControlUniversal.HasAcerWmi() ? "Hardware não confirmado." : "Controle de ventoinha indisponível neste PC (somente monitoramento)."; PaintFanControls(false); return; }
            Reading identity=last;
            try { fanInfo=await Task.Run(()=>FanControl.Read(identity)); fanError=""; }
            catch(Exception ex) { fanInfo=null; fanError=ex.Message; DiagnosticLog.Write("FAN_READ_ERROR",ex.Message); }
            if(!IsDisposed && !Disposing) PaintFanControls(!startupRunning && !userActionPending && !busy && !sensorBusy);
        }
        async Task ChangeFanMode(int target, bool showWarning = true) {
            if(!FanControl.Compatible(last) || fanInfo==null || busy || sensorBusy || (target!=1 && target!=2)) return;
            if(target==2 && SystemInformation.PowerStatus.PowerLineStatus!=PowerLineStatus.Online) {
                if(showWarning)MessageBox.Show(this,"Conecte o carregador para ativar o modo Máximo.","PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
            }
            Reading identity=last;
            ulong expected=fanInfo.Raw;
            sensorBusy=true; RefreshUI();
            try {
                bool failed=false;
                string failure="";
                try {
                    bool restore=startupRunning;
                    var sample=startupSample;
                    fanInfo=await Task.Run(()=>FanControl.Write(identity,expected,target,restore,
                        ()=>!restore||(OnAc&&!exitRequested&&SafeSample(sample,fanInfo,SmartNow,target==1))));
                    operationStatus="Modo confirmado pelo firmware.";
                } catch(Exception ex) {
                    failure=ex.Message; operationStatus="Ventoinhas: "+failure; failed=true;DiagnosticLog.Write("FAN_ERROR",failure);
                }
                // Read-only confirmation after a user action; never retry a write.
                if(!IsDisposed && !Disposing) await RefreshFans();
                if(!IsDisposed && !Disposing) {
                    bool confirmed=fanInfo!=null && fanInfo.IsMode(target);
                    if(failed || !confirmed) {
                        if(String.IsNullOrEmpty(failure)) failure="Leitura final não confirmou o modo solicitado.";
                        operationStatus="Ventoinhas: "+failure;
                        fanError=failure;
                        if(showWarning) MessageBox.Show(this,"Modo não confirmado. "+failure+"\r\nVerifique a refrigeração antes de usar o computador sob carga.","PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }
                }
            } finally {
                sensorBusy=false;
                if(!IsDisposed && !Disposing) RefreshUI();
            }
        }
    }
}
