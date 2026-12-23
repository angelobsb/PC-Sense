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
        readonly ProcessLaunchObserver processLaunch=new ProcessLaunchObserver();
        readonly ThermalProfileStore thermalStore=new ThermalProfileStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NitroSenseLite"));
        PredictiveThermalModel prediction=new PredictiveThermalModel();
        Task<ThermalProfileSnapshot> predictionLoad;
        bool predictionLoaded,predictionEnabled,predictionFailed;
        double nextPredictionSave;
        void SavePrediction(bool force) {
            if(!predictionLoaded||!prediction.Dirty)return;
            double now=SmartNow;
            if(!force&&now<nextPredictionSave)return;
            try{thermalStore.Queue(prediction.Snapshot());prediction.Saved();nextPredictionSave=now+60;}
            catch(Exception ex){nextPredictionSave=now+60;DiagnosticLog.Write("PREDICT_STORE_ERROR",ex.GetType().Name);}
        }
        double nextShadowSave=-1,nextShadowSummary=-1;
        void LogShadowSummary(){if(SmartActive){DiagnosticLog.Write("APTC_SUMMARY",smartPolicy.Shadow.CompactSummary);DiagnosticLog.Write("RISK_QUALITY",smartPolicy.Shadow.RiskQuality);DiagnosticLog.Write("APTC_ABLATION",smartPolicy.Shadow.AblationSummary);nextShadowSummary=SmartNow+300;}}
        void SaveShadowLearning(){if(!SmartActive||!prefs.fans.predictiveLearning)return;prefs.fans.shadowEnsembleV20=smartPolicy.Shadow.ExportEnsemble();prefs.fans.shadowRiskV20=smartPolicy.Shadow.ExportRisk();SavePrefs();nextShadowSave=SmartNow+60;}
        void ClearPrediction() {
            if(MessageBox.Show(SettingsOwner,"Apagar o histórico térmico aprendido?","PC Sense",MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            prediction=new PredictiveThermalModel();predictionLoaded=true;predictionLoad=null;
            prefs.fans.shadowEnsembleV20=prefs.fans.shadowRiskV20=null;if(SmartActive)smartPolicy.Shadow.ClearLearned();SavePrefs();
            bool available;processLaunch.Take(out available);
            thermalStore.Queue(prediction.Snapshot());nextPredictionSave=SmartNow+60;
            DiagnosticLog.Write("PREDICT_RESET","Histórico limpo; novo treinamento necessário.");
        }
        void SyncPrediction() {
            bool wanted=!predictionFailed&&!IsDisposed&&!Disposing&&!exitRequested&&prefs!=null&&
                prefs.fans.predictiveLearning&&SmartActive&&monitorEnabled&&OnAc&&FanControl.Compatible(last);
            if(wanted==predictionEnabled)return;
            predictionEnabled=wanted;
            processLaunch.SetEnabled(wanted);
            if(!wanted){prediction.Invalidate();prediction.Context.Invalidate();SavePrediction(true);DiagnosticLog.Write("PREDICT_STOP",prediction.Summary);}
            else {
                if(!predictionLoaded&&predictionLoad==null)predictionLoad=Task.Run(()=>thermalStore.Read());
                DiagnosticLog.Write("PREDICT_START","Aprendizado persistente; antecipação experimental conforme preferência");
            }
        }
        void ObservePrediction(SensorBatch batch,string context) {
            if(!predictionEnabled)return;
            try {
                SyncPrediction();
                if(!predictionEnabled)return;
                bool available;
                var launch=processLaunch.Take(out available);
                if(!predictionLoaded){
                    if(predictionLoad==null||!predictionLoad.IsCompleted)return;
                    prediction.Restore(predictionLoad.GetAwaiter().GetResult());
                    predictionLoaded=true;predictionLoad=null;
                    DiagnosticLog.Write("PREDICT_LOADED",prediction.Summary);
                }
                double now=SmartNow,tick=(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency;
                bool valid=available&&SmartActive&&!safetyPending&&fanInfo!=null&&fanInfo.IsMode(1)&&
                    batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)&&tick>0&&now>=tick&&now-tick<=SmartFanPolicy.FreshSeconds;
                if(!valid){prediction.Invalidate();prediction.Context.Invalidate();return;}
                double usage;
                string value=batch.CpuUsage;
                double? load=value!=null&&value.EndsWith("%",StringComparison.Ordinal)&&
                    Double.TryParse(value.Substring(0,value.Length-1),NumberStyles.Float,CultureInfo.InvariantCulture,out usage)?(double?)usage:null;
                // Evaluate context after the launch model (legacy censoring is independent).
                prediction.Launch(launch,now);
                string result=prediction.Sample(tick,ReadTemperatureValue(batch.Values[0]),load,true);
                string contextual=prediction.Context.Sample(context,tick,ReadTemperatureValue(batch.Values[0]),load,true);
                if(contextual!=null)DiagnosticLog.Write("PREDICT_CONTEXT",contextual);
                if(result!=null)DiagnosticLog.Write("PREDICT_RESULT",result);
                SavePrediction(false);
            }catch(Exception ex) {
                predictionFailed=true;prediction.Invalidate();prediction.Context.Invalidate();SyncPrediction();
                DiagnosticLog.Write("PREDICT_ERROR",ex.GetType().Name);
            }
        }

        void RefreshUI() {
            SyncNitroKey();
            SyncPrediction();
            RefreshPower();
            SetText(deviceIdentity,last==null?"Aguardando hardware":last.Model+"  |  BIOS "+last.Bios);
            bool limitKnown=last!=null&&last.BatteryLimitKnown;
            SetText(lblLimit,limitKnown ? last.Limit + "%" : "—");
            SetFore(lblLimit,limitKnown ? textMain : textMute);
            SetText(lblLimitState,busy ? "Sincronizando…" : !limitKnown ? "Limite não confirmado" : last.Calibration != 0 ? "Calibração ativa" : "Limite de carga");
            SetFore(lblLimitState,!busy && last != null && last.Calibration != 0 ? accent : textMute);
            bool ready = !safetyPending && !startupRunning && !userActionPending && !exitRequested;
            switchBattery.SetConfirmed(!limitKnown ? (bool?)null : last.Limit==80,ready && CanWriteBattery(),busy);
            if(settingsDialog!=null&&!settingsDialog.IsDisposed&&!settingsDialog.Disposing)settingsDialog.RefreshKeyboardState();
            switchMonitor.SetConfirmed(startupRunning ? (bool?)null : (monitorEnabled || retryMonitor),ready && !busy && !sensorBusy && !SmartActive,startupRunning || retryMonitor);
            PaintSegments(ready && !busy && !sensorBusy && !SmartActive);
            PaintFanControls(ready && !busy && !sensorBusy);
            string monitorCaption = monitorEnabled || retryMonitor ? "Pausar monitoramento" : "Retomar monitoramento";
            if(trayMonitor != null) { trayMonitor.Text=monitorCaption; trayMonitor.Enabled=ready && !busy && !sensorBusy && !SmartActive; }

        }
        void PaintFanControls(bool ready) {
            if(fanAuto == null || fanMax == null || fanSmart==null) return;
            ready=ready&&!safetyPending;
            bool known = FanControl.Compatible(last) && fanInfo != null;
            bool ac=OnAc;
            foreach(Button b in new[]{fanAuto,fanSmart,fanMax}) {
                bool selected = b==fanSmart ? SmartActive : !SmartActive && known && fanInfo.IsMode(b == fanAuto ? 1 : 2);
                ((FanModeButton)b).Selected=selected;
                bool enabled=ready && known && (b==fanAuto || ac) && (b!=fanSmart || monitorEnabled);
                string reason=!ready?"Sincronizando hardware":!known?"Modo do firmware não confirmado":b!=fanAuto&&!ac?"Conecte o carregador para usar este modo":b==fanSmart&&!monitorEnabled?"Ative o monitoramento para usar este modo":"";
                if(b.Enabled != enabled) b.Enabled = enabled;
                if(b.AccessibleDescription!=reason)b.AccessibleDescription=reason;
                Cursor cursor=enabled?Cursors.Hand:Cursors.Default;
                if(b.Cursor!=cursor)b.Cursor=cursor;
                Color back = selected ? NitroTheme.Selected : tile;
                if(b.BackColor != back) b.BackColor = back;
                b.FlatAppearance.BorderColor = selected ? NitroTheme.SelectedEdge : border;
                SetFore(b,selected?Color.White:enabled?textMain:NitroTheme.DisabledText);
                b.FlatAppearance.MouseOverBackColor=selected&&NitroTheme.IsLight?NitroTheme.SelectedEdge:NitroTheme.Hover;
                b.FlatAppearance.MouseDownBackColor=selected&&NitroTheme.IsLight?NitroTheme.SelectedEdge:NitroTheme.Pressed;
                b.Invalidate();
            }
            if(fanStatusLabel!=null) {
                string caption;
                if(!ac)caption="VENTOINHAS · LIGUE À TOMADA";
                else if(safetyPending)caption="VENTOINHAS · RECUPERANDO";
                else if(SmartActive)caption="INTELIGENTE · "+(fanInfo==null?"SEM MODO":fanInfo.IsMode(3)?smartPolicy.Cpu+"/"+smartPolicy.Gpu+"%":fanInfo.IsMode(2)?"MÁXIMO":"AUTO SUPERVISIONADO");
                else if(!known)caption="VENTOINHAS · SEM MODO";
                else if(fanInfo.IsMode(3))caption="CUSTOM · SELECIONE MÁXIMO";
                else if(!ready)caption="VENTOINHAS · SINCRONIZANDO";
                else if(pendingSmartUntil>0)caption="INTELIGENTE · AGUARDANDO";
                else if(!monitorEnabled)caption="VENTOINHAS · COLETA PAUSADA";
                else caption=String.IsNullOrEmpty(smartStatus)?"VENTOINHAS · RPM":"INTELIGENTE · INATIVO";
                SetText(fanStatusLabel,caption);
                SetFore(fanStatusLabel,!ac||SmartActive||!known||!String.IsNullOrEmpty(smartStatus)?accent:textMute);
            }
        }
    }
}
