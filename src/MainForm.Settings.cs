using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NitroControleLite {
    sealed partial class MainForm {
        void SelectDriveLogFolder(){
            using(var dialog=new FolderBrowserDialog()){
                dialog.Description="Selecione a pasta existente 02-NitroSenseLite\\logs (ou a raiz do projeto) no Google Drive para computador. Os logs serão copiados para essa pasta, inclusive se ela for compartilhada.";
                dialog.ShowNewFolderButton=false;
                if(!String.IsNullOrEmpty(prefs.monitoring.driveLogFolder))dialog.SelectedPath=prefs.monitoring.driveLogFolder;
                if(dialog.ShowDialog(SettingsOwner)!=DialogResult.OK)return;
                try{
                    string folder=DiagnosticLog.NormalizeDriveFolder(dialog.SelectedPath);
                    if(folder==null||!Directory.Exists(folder))throw new DirectoryNotFoundException();
                    prefs.monitoring.driveLogFolder=folder;prefs.monitoring.driveLogEnabled=true;
                    DiagnosticLog.ConfigureDrive(folder);SavePrefs();UpdateChoices();
                }catch(Exception ex){MessageBox.Show(SettingsOwner,ex.Message,"NitroSense Lite — Google Drive",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }
        }
        void ShowPreferences(){
            if(IsDisposed||Disposing||exitRequested||!preferencesAvailable)return;
            if(settingsDialog!=null&&!settingsDialog.IsDisposed){settingsDialog.Activate();return;}
            using(var dialog=new SettingsDialog(this)){
                settingsDialog=dialog;
                try{dialog.ShowDialog(this);}
                finally{settingsDialog=null;}
            }
        }
        async Task<bool> ConfigureLogin(bool enabled) {
            if(loginBusy||exitRequested||IsDisposed||Disposing)return false;
            loginBusy=true;SetPreferencesAvailable(false);
            try {
                await Task.Run(()=>LoginTask.Set(enabled));
                prefs.system.startWithWindows=enabled;SavePrefs();
                DiagnosticLog.Write("LOGIN_TASK",enabled?"ENABLED | EXE direto, sem console | "+Path.GetFileName(Application.ExecutablePath):"DISABLED");
                return true;
            } catch(Exception ex) {
                DiagnosticLog.Write("LOGIN_ERROR",ex.Message);
                Notice("Não foi possível configurar o login: "+ex.Message);return false;
            } finally {
                loginBusy=false;
                if(!IsDisposed&&!Disposing){SetPreferencesAvailable(!startupRunning);}
            }
        }
        async Task SyncLogin() {
            if(installLogin){await ConfigureLogin(true);return;}
            if(logon){prefs.system.startWithWindows=true;UpdateChoices();return;}
            try {
                bool actual=await Task.Run(()=>LoginTask.Enabled());
                if(IsDisposed||Disposing)return;
                prefs.system.startWithWindows=actual;UpdateChoices();SavePrefs();
            }catch(Exception ex){Notice("Agendador indisponível: "+ex.Message);}
        }
        void RememberPosition() {
            if(!prefs.ui.rememberWindowPosition||!Visible||WindowState!=FormWindowState.Normal)return;
            if(prefs.ui.x==Left&&prefs.ui.y==Top)return;
            prefs.ui.x=Left;prefs.ui.y=Top;SavePrefs();
        }
        void ApplyInterval(){
            if(SmartActive)return;
            int index=prefs.monitoring.intervalSeconds-1;
            intervalSelecting=true;intervalButtons[index].Checked=true;intervalSelecting=false;
            monitorTimer.Interval=intervalValues[index];intervalGeneration++;lastSampleTick=0;actualIntervalMs=0;
            PaintSegments(!startupRunning);
        }
        void ConfirmFirmwarePreferences() {
            if(!FanControl.Compatible(last))return;
            bool mismatch=false;
            if(last.Limit==80||last.Limit==100) {
                if(!prefs.battery.chargeLimit80.HasValue)prefs.battery.chargeLimit80=last.Limit==80;
                else mismatch=prefs.battery.chargeLimit80.Value!=(last.Limit==80);
            }
            if(keyboardInfo!=null&&keyboardInfo.Supported) {
                if(!prefs.keyboard.timeoutEnabled.HasValue)prefs.keyboard.timeoutEnabled=keyboardInfo.TimeoutEnabled;
                else mismatch|=prefs.keyboard.timeoutEnabled.Value!=keyboardInfo.TimeoutEnabled;
            }
            if(mismatch)Notice("Bateria ou teclado diferem das preferências. Confira o painel. Os valores do firmware foram mantidos.");
            SavePrefs();
        }
        internal static bool SafeSample(SensorBatch b,FanModeInfo mode,double now,bool reduce) {
            if(b==null||mode==null||(!mode.IsMode(1)&&!mode.IsMode(2))||b.ObservedMode==null||b.ObservedMode.Raw!=mode.Raw)return false;
            double freq=System.Diagnostics.Stopwatch.Frequency;
            double age=now-b.TemperatureTick/freq, gpuAge=now-b.GpuTemperatureTick/freq;
            int? cpu=ReadTemperatureValue(b.Values[0]),gpu=ReadTemperatureValue(b.Values[1]);
            if(b.TemperatureTick<=0||age<0||age>SmartFanPolicy.FreshSeconds||!cpu.HasValue||Rpm(b.Values[3])<0||Rpm(b.Values[4])<0)return false;
            bool gpuFresh=gpu.HasValue&&b.GpuTemperatureTick>0&&gpuAge>=0&&gpuAge<=SmartFanPolicy.FreshSeconds;
            if(!gpuFresh&&!b.GpuDormant)return false;
            return !reduce || (cpu.Value<=75 && gpuFresh && b.GpuIndependent && gpu.Value<=73);
        }
        double pendingSmartUntil;
        bool restoringSmart;
        int recoveryChecks;double nextRecoveryCheck;
        string lastWait;
        internal static bool WantsSmart(Preferences p) {
            return p.monitoring.enabled && p.fans.restoreOnStartup && p.fans.preferredMode=="Intelligent";
        }
        internal static string SmartReadiness(bool ac,bool compatible,bool monitoring,FanModeInfo mode,SensorBatch sample,double now) {
            if(!ac)return "aguardando alimentação externa";
            if(!compatible)return "aguardando identidade e firmware compatíveis";
            if(!monitoring)return "aguardando monitoramento";
            if(mode==null||(!mode.IsMode(1)&&!mode.IsMode(2)))return "aguardando modo nativo confirmado";
            if(!SafeSample(sample,mode,now,false))return "aguardando temperaturas, RPM e modo confirmados";
            return "";
        }
        void ScheduleSmart() {
            DiagnosticLog.Write("RESTORE","preferido="+prefs.fans.preferredMode+" restaurar="+prefs.fans.restoreOnStartup+" monitor="+prefs.monitoring.enabled+" AC="+OnAc);
            if(!WantsSmart(prefs))return;
            pendingSmartUntil=SmartNow+120;
            WaitSmart("aguardando primeira leitura");
        }
        void WaitSmart(string reason) {
            if(reason==lastWait)return;
            lastWait=reason;DiagnosticLog.Write("SMART_DEFER",reason);
        }
        void CancelPendingSmart() {
            if(pendingSmartUntil>0)DiagnosticLog.Write("SMART_CANCEL","seleção alterada ou encerramento");
            pendingSmartUntil=0;
            recoveryGate.Reset();recoveryChecks=0;nextRecoveryCheck=0;
            if(outageSince>=0){outageTotal+=SmartNow-outageSince;outageSince=-1;LogAvailability();}
        }
        async Task TryPendingSmart() {
            if(pendingSmartUntil<=0||IsDisposed||Disposing||exitRequested||restoringSmart)return;
            if(SmartActive||manualPause||!WantsSmart(prefs)){CancelPendingSmart();return;}
            if(SmartNow>pendingSmartUntil){
                pendingSmartUntil=0;recoveryGate.Cancel();
                DiagnosticLog.Write("SMART_TIMEOUT",lastWait);
                if(OnAc)Notice("Inteligente não restaurado: "+lastWait+". Confira o painel.");
                return;
            }
            if(pollInFlight||userActionPending||chargeTelemetryInFlight||busy||sensorBusy||safetyPending)return;
            // A telemetry sample alone cannot authorize a command. RefreshFans rechecks the firmware.
            bool compatible=FanControl.Compatible(last)&&last.Calibration==0;
            var mode=fanInfo??(startupSample==null?null:startupSample.ObservedMode);
            string wait=SmartReadiness(OnAc,compatible,monitorEnabled,mode,startupSample,SmartNow);
            if(wait.Length!=0){WaitSmart(wait);return;}
            if(recoveryGate.Pending){
                if(recoveryGate.Samples<3){WaitSmart("recuperação: três leituras nativas válidas");return;}
                if(SmartNow<nextRecoveryCheck)return;
                if(recoveryChecks>=3){pendingSmartUntil=0;recoveryGate.Cancel();DiagnosticLog.Write("SMART_TIMEOUT","reconfirmações esgotadas");return;}
                recoveryChecks++;nextRecoveryCheck=SmartNow+5*recoveryChecks;
            }
            restoringSmart=true;
            try {
                if(startupRunning)await EnableSmartFan();
                else await RunUserAction(EnableSmartFan);
                if(SmartActive)DiagnosticLog.Write("SMART_RESTORED","modo confirmado");
                else if(pendingSmartUntil>0)WaitSmart("aguardando reconfirmação do firmware");
            } finally {restoringSmart=false;}
        }
        async Task RestoreFanPreference() {
            var f=prefs.fans;
            if(f.preferredMode=="Intelligent"){await TryPendingSmart();return;}
            if(!f.restoreOnStartup||f.preferredMode=="Unchanged"||(f.preferredMode=="Maximum"&&!f.allowMaximum))return;
            if(!OnAc||!monitorEnabled||!FanControl.Compatible(last)||last.Calibration!=0||fanInfo==null||exitRequested)return;
            if((f.preferredMode=="Auto"&&fanInfo.IsMode(1))||(f.preferredMode=="Maximum"&&fanInfo.IsMode(2)))return;
            if(!SafeSample(startupSample,fanInfo,SmartNow,f.preferredMode=="Auto")){
                Notice("Modo salvo não aplicado. Leituras insuficientes ou estado térmico incompatível. Confira o painel.");return;
            }
            if(f.preferredMode=="Maximum")await ChangeFanMode(2);
            else if(f.preferredMode=="Auto"&&fanInfo.IsMode(2)) {
                // Preserve the native maximum until a sequence of cool, independent readings.
                ulong expected=fanInfo.Raw;
                for(int i=0;i<2;i++) {
                    await Task.Delay(1100);
                    if(!OnAc||exitRequested||IsDisposed||Disposing||!monitorEnabled)return;
                    var sample=await Task.Run(()=>Sensors.Read(last,false));
                    if(!OnAc||IsDisposed||Disposing||exitRequested||fanInfo==null||fanInfo.Raw!=expected||
                       !SafeSample(sample,fanInfo,SmartNow,true)||sample.TemperatureTick<=startupSample.TemperatureTick)return;
                    startupSample=sample;
                }
                await ChangeFanMode(1);
            }
        }
    }
}
