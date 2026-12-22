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
        readonly PreferenceStore store=new PreferenceStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NitroSenseLite"));
        Preferences prefs;
        readonly bool logon=Array.IndexOf(Environment.GetCommandLineArgs(),"--login")>=0;
        readonly bool installLogin=Array.IndexOf(Environment.GetCommandLineArgs(),"--install-login")>=0;
        bool preferencesAvailable;
        SettingsDialog settingsDialog;
        IWin32Window SettingsOwner {get{return settingsDialog!=null&&!settingsDialog.IsDisposed?(IWin32Window)settingsDialog:this;}}
        bool loginBusy;
        SensorBatch startupSample;
        void SavePrefs(){store.Save(prefs);}
        void Notice(string text) {
            DiagnosticLog.Write("PREFERENCES",text);
            if(tray!=null&&!IsDisposed&&!Disposing)tray.ShowBalloonTip(6000,"NitroSense Lite",text,ToolTipIcon.Warning);
        }
        void SetPreferencesAvailable(bool enabled){
            preferencesAvailable=enabled;
            if(preferencesButton!=null&&!preferencesButton.IsDisposed)preferencesButton.Enabled=enabled;
            UpdateChoices();
        }
        void UpdateChoices(){
            if(settingsDialog!=null&&!settingsDialog.IsDisposed&&!settingsDialog.Disposing)settingsDialog.RefreshState();
        }
        void BuildChoices(){SetPreferencesAvailable(false);}
        void ChangeDriveLog(bool enabled){
            if(!enabled){prefs.monitoring.driveLogEnabled=false;DiagnosticLog.ConfigureDrive(null);}
            else if(String.IsNullOrEmpty(prefs.monitoring.driveLogFolder))SelectDriveLogFolder();
            else{DiagnosticLog.ConfigureDrive(prefs.monitoring.driveLogFolder);prefs.monitoring.driveLogEnabled=true;}
        }
        async Task SendSettingsLog(){
            LogShadowSummary();
            Task copy=DiagnosticLog.RequestDriveCopy();
            await Task.WhenAny(copy,Task.Delay(3000));
            UpdateChoices();
            if(!IsDisposed&&!Disposing&&settingsDialog!=null&&!settingsDialog.IsDisposed)
                MessageBox.Show(SettingsOwner,DiagnosticLog.DriveStatus+"\r\nA publicação na nuvem depende do Google Drive para computador.","NitroSense Lite — Google Drive",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
        async Task ResetSettings(){
            if(SmartActive||busy||sensorBusy||userActionPending||safetyPending||exitRequested){
                MessageBox.Show(SettingsOwner,"Finalize a operação e saia do modo Inteligente antes de restaurar os padrões.","NitroSense Lite",MessageBoxButtons.OK,MessageBoxIcon.Information);return;
            }
            if(MessageBox.Show(SettingsOwner,"Restaurar preferências e desativar o início com o Windows? Os ajustes do firmware serão preservados.","NitroSense Lite",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(!await ConfigureLogin(false))return;
            if(IsDisposed||Disposing||exitRequested)return;
            CancelPendingSmart();prefs=new Preferences();DiagnosticLog.ConfigureDrive(null);SelectTheme(ThemePreference.Light,false);UpdateChoices();
            ApplyInterval();manualPause=false;FitWorkArea();SavePrefs();
            if(!monitorEnabled)await RunUserAction(StartMonitor);
        }
    }
}
