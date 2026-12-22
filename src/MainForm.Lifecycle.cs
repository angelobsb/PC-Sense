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
        // Called by Program only after creating the hidden form handle.

        // The one-shot Idle event runs on the UI thread inside Application.Run.
        readonly double launchTick=SmartNow;
        internal void QueueStartup() {
            if(startupTriggered) return;
            if(!IsHandleCreated) throw new InvalidOperationException("Janela oculta ainda não inicializada.");
            startupTriggered = true;
            startupRunning = true;
            ScheduleSmart();
            if(!prefs.ui.startMinimized)Show();
            RefreshUI();
            Application.Idle += OnStartupIdle;
        }
        async void OnStartupIdle(object sender, EventArgs e) {
            Application.Idle -= OnStartupIdle;
            if(IsDisposed || Disposing) return;
            try {
                operationStatus = "Sincronizando…";
                double stageStart=SmartNow;
                await ExecuteBattery(null);
                DiagnosticLog.Write("START_STAGE","bateria/identidade ms="+((SmartNow-stageStart)*1000).ToString("0",CultureInfo.InvariantCulture));
                DiagnosticLog.Write("HARDWARE",last==null?"Identidade não confirmada":last.Model+" BIOS "+last.Bios+" | bateria limite="+last.Limit);
                if(IsDisposed || Disposing) return;
                if(last != null) {
                    if(!logon)await Task.Delay(500);
                    if(IsDisposed||Disposing)return;
                    stageStart=SmartNow;await RefreshKeyboard();
                    DiagnosticLog.Write("START_STAGE","teclado ms="+((SmartNow-stageStart)*1000).ToString("0",CultureInfo.InvariantCulture));
                    if(!logon)await Task.Delay(500);
                    if(IsDisposed||Disposing)return;
                    stageStart=SmartNow;await RefreshFans();
                    DiagnosticLog.Write("START_STAGE","modo ventoinhas ms="+((SmartNow-stageStart)*1000).ToString("0",CultureInfo.InvariantCulture));
                    ConfirmFirmwarePreferences();
                }
                if(IsDisposed || Disposing) return;
                if(!logon)await Task.Delay(500);
                if(IsDisposed||Disposing)return;
                if(store.Warning!=null)Notice(store.Warning);
                if(!manualPause) {
                    await StartMonitor();
                    if(monitorEnabled && !IsDisposed && !Disposing) {
                        monitorTimer.Stop();
                        try {await RestoreFanPreference();}
                        finally {if(monitorEnabled&&!IsDisposed&&!Disposing)monitorTimer.Start();}
                    }
                } else SetText(intervalActual,"Intervalo real: pausado");
                if(IsDisposed||Disposing||exitRequested)return;
                await SyncLogin();
                DiagnosticLog.Write("START_TIMING","login="+logon+" ms="+((SmartNow-launchTick)*1000).ToString("0",CultureInfo.InvariantCulture));
                SavePrefs();
#if DEV_TEST
                DiagnosticLog.Write("DEV_READY",DevSession.Build);
#endif
            } catch(Exception ex) {
                if(!IsDisposed && !Disposing) {
                    operationStatus = "Falha na inicialização: " + ex.Message;DiagnosticLog.Write("START_ERROR",ex.Message);
                }
            } finally {
                startupRunning = false;
                if(!IsDisposed && !Disposing) { SetPreferencesAvailable(!loginBusy); lastHealthTick=DateTime.UtcNow; recoveryTimer.Start(); RefreshUI(); }
            }
        }

        async Task RunUserAction(Func<Task> action) {
            if(safetyPending || userActionPending || startupRunning || busy || sensorBusy || exitRequested || IsDisposed || Disposing) return;
            userActionPending = true;
            RefreshUI();
            try {
                while((pollInFlight || chargeTelemetryInFlight) && !IsDisposed && !Disposing) await Task.Delay(40);
                if(!IsDisposed && !Disposing) await action();
            } catch(Exception ex) {
                if(!IsDisposed && !Disposing) {
                    operationStatus = "Falha na operação: " + ex.Message;DiagnosticLog.Write("ACTION_ERROR",ex.Message);
                }
            } finally {
                userActionPending = false;
                if(!IsDisposed && !Disposing) RefreshUI();
            }
        }
        // Registration is attempted only after the existing hardware identity is confirmed.
        bool nitroKeyRegistered,nitroKeyAttempted,nitroKeyOpenPending;
        double lastNitroKeyEvent=-1;
        void SyncNitroKey() {
            bool wanted=IsHandleCreated&&!IsDisposed&&!Disposing&&prefs!=null&&prefs.ui.nitroKeyEnabled&&FanControl.Compatible(last);
            if(!wanted){ReleaseNitroKey();return;}
            if(nitroKeyAttempted)return;
            nitroKeyAttempted=true;
            try {
                nitroKeyRegistered=NitroKeyInput.Register(Handle,true);
                DiagnosticLog.Write("NITRO_KEY",nitroKeyRegistered?"Raw Input ativo; tecla 0x75 normal/E0 (experimental)":"Registro Raw Input indisponível; Win32="+Marshal.GetLastWin32Error());
            }catch(Exception ex){DiagnosticLog.Write("NITRO_KEY_ERROR",ex.Message);}
        }
        void ReleaseNitroKey() {
            if(nitroKeyRegistered){
                try { NitroKeyInput.Register(IntPtr.Zero,false); }
                catch(Exception ex){DiagnosticLog.Write("NITRO_KEY_ERROR",ex.Message);}
            }
            nitroKeyRegistered=false;nitroKeyAttempted=false;lastNitroKeyEvent=-1;
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            SyncNitroKey();
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            ReleaseNitroKey();
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m) {
            bool open=false;
            if(m.Msg==NitroKeyInput.InputMessage&&nitroKeyRegistered&&!exitRequested&&!IsDisposed&&!Disposing){
                try {open=NitroKeyInput.Read(m.LParam,SmartNow,ref lastNitroKeyEvent);}
                catch(Exception ex){DiagnosticLog.Write("NITRO_KEY_ERROR",ex.Message);ReleaseNitroKey();nitroKeyAttempted=true;}
            }
            // Preserve normal window processing (including required WM_INPUT cleanup).
            base.WndProc(ref m);
            if(open&&!nitroKeyOpenPending&&!exitRequested&&!IsDisposed&&!Disposing&&IsHandleCreated&&
                prefs!=null&&prefs.ui.nitroKeyEnabled&&FanControl.Compatible(last)){
                nitroKeyOpenPending=true;
                try { BeginInvoke(new MethodInvoker(OpenFromNitroKey)); }
                catch(InvalidOperationException){nitroKeyOpenPending=false;}
            }
        }
        async void OpenFromNitroKey() {
            try {
                if(!exitRequested&&!IsDisposed&&!Disposing&&prefs.ui.nitroKeyEnabled&&FanControl.Compatible(last)){
                    DiagnosticLog.Write("NITRO_KEY","Abertura do painel solicitada.");
                    await OpenPanel();
                }
            }catch(Exception ex){DiagnosticLog.Write("NITRO_KEY_ERROR",ex.Message);}
            finally {nitroKeyOpenPending=false;}
        }

        async Task OpenPanel() {
            if(IsDisposed || Disposing || exitRequested) return;
            bool wasVisible = Visible;
            WindowState = FormWindowState.Normal;
            Rectangle work=Screen.FromControl(this).WorkingArea;
            if(Width>work.Width||Height>work.Height){Size=new Size(Math.Min(Width,work.Width),Math.Min(Height,work.Height));Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);}
            Show(); BringToFront(); Activate(); FitDashboard();
            RefreshPower();
            if(!wasVisible && !startupRunning) await RunUserAction(async delegate {
                bool resume = !manualPause && (monitorEnabled || retryMonitor || last == null);
                await ExecuteBattery(null);
                if(last != null) {
                    await RefreshKeyboard();
                    await RefreshFans();
                    if(resume && !monitorEnabled) await StartMonitor();
                }
            });
        }
#if DEV_TEST
        internal void RequestDevExit() {
            if (!exitRequested && !userActionPending) ExitApp();
        }
#endif
        async void ExitApp() {
        if (!FanControlUniversal.HasAcerWmi()) { exitRequested = true; try { ReleaseNitroKey(); } catch { } Close(); return; }

            if(loginBusy || safetyPending || startupRunning || busy || sensorBusy || userActionPending) {
                MessageBox.Show("Aguarde a conclusão da comunicação com o hardware.", "PC Sense", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool previousMonitoring=monitorEnabled;
            CancelPendingSmart();StopSmartFan("",false,false);
            userActionPending = true;
            monitorEnabled = false; monitorTimer.Stop(); recoveryTimer.Stop();
            while((pollInFlight||chargeTelemetryInFlight) && !IsDisposed && !Disposing) await Task.Delay(40);
            if(IsDisposed||Disposing)return;
            Exception exitFailure=null;
            try {
                Reading identity=last;
                if(!FanControl.Compatible(identity) && FanControlUniversal.HasAcerWmi())throw new InvalidOperationException("Hardware não confirmado.");
                fanInfo=await Task.Run(()=>{
                    var observed=FanControl.Read(identity);
                    if(observed.IsMode(1))return observed;
                    if(!observed.IsMode(2)&&!(observed.IsMode(3)&&smartCustomOwned))
                        throw new InvalidOperationException("Modo externo ou misto não autorizado.");
                    return FanControl.Write(identity,observed.Raw,1);
                });
                if(fanInfo==null||!fanInfo.IsMode(1))throw new InvalidOperationException("Auto não confirmado.");
                smartCustomOwned=false;
                DiagnosticLog.Write("EXIT_AUTO","Auto confirmado");
            } catch(Exception ex) { exitFailure=ex; }
            if(exitFailure!=null) {
                DiagnosticLog.Write("EXIT_AUTO_ERROR",exitFailure.Message);
                if(smartCustomOwned)await RestoreCustomSafe();
                history.MarkDiscontinuity();dashboardThermalHistory.MarkDiscontinuity();
                userActionPending=false;monitorEnabled=previousMonitoring;
                if(monitorEnabled)monitorTimer.Start();
                recoveryTimer.Start();RefreshUI();
                MessageBox.Show(this,"Não foi possível confirmar o Auto da Acer. O aplicativo permanecerá aberto. "+exitFailure.Message,"PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;
            }
            await Task.Run(() => IndependentTemperatures.Close());
            SavePrediction(true);await Task.WhenAny(thermalStore.Pending,Task.Delay(1500));
            userActionPending = false;
            if(IsDisposed || Disposing) return;
            exitRequested = true;
            Close();
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {
                processLaunch.SetEnabled(false);
                SavePrediction(true);
                store.Flush();
                if(smartSession!=null){smartSession.Cancel();smartSession.Dispose();smartSession=null;}
                smartWatchdog.Stop();smartWatchdog.Dispose();
                fanPowerTimer.Stop();fanPowerTimer.Dispose();
                chargeTelemetryTimer.Stop();chargeTelemetryTimer.Dispose();
                themeTimer.Stop();themeTimer.Dispose();
                if(themeMenu!=null){themeMenu.Dispose();themeMenu=null;}
                if(settingsDialog!=null){settingsDialog.Dispose();settingsDialog=null;}
                Application.Idle -= OnStartupIdle; monitorTimer.Stop(); monitorTimer.Dispose(); recoveryTimer.Stop(); recoveryTimer.Dispose();
                if(tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
                if(trayMenu != null) { trayMenu.Dispose(); trayMenu = null; }
            }
            base.Dispose(disposing);
            if(disposing) {
                if(appIcon != null) { appIcon.Dispose(); appIcon = null; }


            }
        }

        bool CanWriteBattery() {
            return !busy && !sensorBusy && last != null && last.Calibration == 0 && FanControlUniversal.HasAcerWmi();
        }
        bool CanWriteKeyboard() {
            return !startupRunning && CanWriteBattery() && keyboardInfo != null && keyboardInfo.Supported;
        }
        static void SetText(Control c, string value) { if(c.Text != value) c.Text = value; }
        static void SetFore(Control c, Color value) { if(c.ForeColor != value) c.ForeColor = value; }
        static void SetOpaqueBackgrounds(Control parent) {
            foreach(Control c in parent.Controls) {
                if(c is Label || c.BackColor == Color.Transparent) c.BackColor = parent.BackColor;
                SetOpaqueBackgrounds(c);
            }
        }

        void SetChargeTelemetry(BatteryChargeReading reading) {
            string state=reading==null?"—":reading.State;
            SetText(lblCharging,state);RefreshBatteryStatus();
            SetFore(lblCharging,state=="Carregando"?good:state=="Descarregando"?accent:textMute);
            bool wattsKnown=reading!=null&&reading.Watts.HasValue;
            SetText(lblChargeWatts,wattsKnown?reading.Watts.Value.ToString("0.0",CultureInfo.CurrentCulture)+" W":"—");
            SetFore(lblChargeWatts,wattsKnown?textMain:textMute);
        }
        async Task RefreshChargeTelemetry() {
            if(IsDisposed||Disposing||!Visible||exitRequested||startupRunning)return;
            if(safetyPending || chargeTelemetryInFlight) {
                // Never overlap reads; clear stale values if a driver stalls.
                if((System.Diagnostics.Stopwatch.GetTimestamp()-chargeTelemetryStarted)/(double)System.Diagnostics.Stopwatch.Frequency>10)SetChargeTelemetry(null);
                return;
            }
            // Do not contend with Acer WMI calls, including startup and writes.
            if(startupRunning || busy || sensorBusy || pollInFlight || userActionPending) return;
            int generation=chargeTelemetryGeneration;
            chargeTelemetryInFlight=true;
            chargeTelemetryStarted=System.Diagnostics.Stopwatch.GetTimestamp();
            BatteryChargeReading reading=null;
            try { reading=await Task.Run(()=>BatteryChargeTelemetry.Read()); }
            catch(Exception) { /* Optional read-only telemetry; no logs or dialogs. */ }
            finally { chargeTelemetryInFlight=false; }
            if(!IsDisposed&&!Disposing&&Visible&&generation==chargeTelemetryGeneration&&!exitRequested)SetChargeTelemetry(reading);
        }
        void RefreshPower() {
            var p = SystemInformation.PowerStatus;
            SetText(lblCharge,p.BatteryChargeStatus == BatteryChargeStatus.Unknown || (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 ? "—" : (p.BatteryLifePercent * 100).ToString("0") + "%");
            batteryBar.SetValue(p.BatteryChargeStatus == BatteryChargeStatus.Unknown || (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) != 0 ? (int?)null : (int)Math.Round(p.BatteryLifePercent*100));
            SetText(lblPower,p.PowerLineStatus == PowerLineStatus.Online ? "Na tomada" : p.PowerLineStatus == PowerLineStatus.Offline ? "Na bateria" : "Energia desconhecida");
            RefreshBatteryStatus();
            bool ac=p.PowerLineStatus==PowerLineStatus.Online;
            if(lastAc!=ac){lastAc=ac;DiagnosticLog.Write("POWER","AC="+ac);PaintFanControls(!startupRunning && !userActionPending && !exitRequested && !busy && !sensorBusy);}
        }
    }
}
