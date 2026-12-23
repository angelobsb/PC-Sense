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
        // Displays only already collected states. No additional firmware call or file.
        void ShowHardwareState() {
            string battery = last == null || !last.BatteryLimitKnown ? "Não confirmado" : last.Limit + "%";
            string keyboard = keyboardInfo == null || !keyboardInfo.Supported ? "Indisponível" : keyboardInfo.TimeoutEnabled ? "30 segundos" : "Sem temporizador";
            string sensors = !monitorEnabled ? (retryMonitor ? "Aguardando recuperação" : "Pausados") : "Últimas amostras em memória";
            if(monitorEnabled) {
                for(int i=0;i<5;i++) sensors += "\r\n  " + NitroTheme.Names[i] + ": " + NitroTheme.Value(history.Current(i),i);
            }
            string text = (last == null ? "Hardware não confirmado" : last.Model + " | BIOS " + last.Bios) + "\r\n\r\nBatteryControl: " + battery + "\r\nAPGeAction: " + keyboard + "\r\nSensores: " + sensors;
            text += "\r\nVentoinhas: " + (fanInfo==null ? "Não confirmado" : fanInfo.Caption);
            text += "\r\nInteligente: " + (SmartActive?"Ativo — "+smartStatus:"Inativo"+(String.IsNullOrEmpty(smartStatus)?"":" — "+smartStatus));
            if(last!=null && last.Model=="PC Genérico") {
                text += "\r\nSensores genéricos: seleção de leituras pelo LibreHardwareMonitor. A disponibilidade depende do equipamento.";
                text += "\r\nComandos Acer de bateria, teclado e ventoinhas dependem de hardware e firmware compatíveis.";
            } else {
                text += "\r\nInteligente experimental: curva híbrida v3.1, Auto supervisionado e alvos individuais; proteção imediata Intel >=85 °C, GPU >=78 °C ou Intel 80–84 °C sustentado. Apenas na tomada.";
                if(monitorEnabled && (history.Current(3)==0 || history.Current(4)==0))
                    text += "\r\n0 RPM é o valor retornado pelo firmware; não confirma parada física.";
                text += "\r\nIntel: " + (IndependentTemperatures.CpuStatus ?? "Aguardando leitura Intel ESIF") + "\r\nGPU: " + (IndependentTemperatures.GpuStatus ?? "Aguardando leitura D3DKMT");
                text += "\r\nGPU sem fonte independente: alvo GPU 100%; Acer WMI alternativo só indica aquecimento.";
                text += "\r\nPWM individual requer confirmação do modo e dos percentuais. A resposta física deve ser verificada por RPM.";
            }
            text += "\r\nColeta passiva em 1–3 s (padrão 2 s); Inteligente fixa 1 s. Consultas gráficas passivas espaçadas.";
            text += "\r\nLog: "+(DiagnosticLog.PathName??"Indisponível")+(String.IsNullOrEmpty(DiagnosticLog.Error)?"":" — "+DiagnosticLog.Error);
            if(!String.IsNullOrEmpty(fanError)) text += "\r\n" + fanError;
            if(!String.IsNullOrEmpty(operationStatus)) text += "\r\n\r\n" + operationStatus;
            MessageBox.Show(SettingsOwner,text, "PC Sense | Estado do hardware", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
#if DEV_TEST
        internal static bool CpuOnlyTestSample(SensorBatch batch, int cpuMode, out int cpuRpm) {
            cpuRpm = Rpm(batch.Values[3]);
            var mode = batch.ObservedMode;
            return mode != null && mode.Cpu == cpuMode && mode.Gpu == 1 &&
                batch.GpuDormant && cpuRpm > 0 && CpuOnlySampleCool(batch);
        }
        internal static bool CpuOnlySampleCool(SensorBatch sample) {
            int? temperature = ReadTemperatureValue(sample.Values[0]);
            double age = SmartNow - (double)sample.TemperatureTick / System.Diagnostics.Stopwatch.Frequency;
            return sample.TemperatureTick > 0 && age >= 0 && age <= SmartFanPolicy.FreshSeconds &&
                temperature.HasValue && temperature.Value <= 70 && Rpm(sample.Values[4]) >= 0;
        }
        internal static string CpuOnlyWaitReason(SensorBatch sample, int rpm) {
            if (sample.ObservedMode == null) return "Modo das ventoinhas sem resposta.";
            int? temperature = ReadTemperatureValue(sample.Values[0]);
            if (sample.TemperatureTick <= 0 || !temperature.HasValue) return "Sensor Intel sem leitura válida.";
            if (temperature.Value > 70) return "Sensor Intel acima de 70 °C (" + sample.Values[0] + ").";
            if (!sample.GpuDormant) return "Aguardando repouso da GPU (D3). " + sample.GpuSource;
            if (rpm <= 0 || Rpm(sample.Values[4]) < 0) return "RPM das ventoinhas não confirmado.";
            if (rpm >= 3500) return "Aguardando a rotação da CPU cair abaixo de 3.500 RPM em Auto.";
            return "Aguardando telemetria recente.";
        }
        async Task<string> ExportTestLogMessage() {
            LogShadowSummary();
            string local;
            try {
                await Task.Run(() => DiagnosticLog.ExportTestLog());
                local="\r\nLog salvo na Área de Trabalho.";
            } catch (Exception ex) {
                DiagnosticLog.Write("TEST_LOG_EXPORT_ERROR",ex.Message);
                local="\r\nNão foi possível copiar o log para a Área de Trabalho. Confira o log da sessão pelo menu da bandeja.";
            }
            if(!DiagnosticLog.DriveEnabled)return local;
            // Independent destinations: a Drive failure must never invalidate a local export.
            // Bound the asynchronous wait; a slow sync does not block completion of hardware tests.
            try {
                Task copy=DiagnosticLog.RequestDriveCopy();
                if(await Task.WhenAny(copy,Task.Delay(3000))!=copy)
                    return local+"\r\nCópia para o Google Drive ainda em processamento.";
                await copy;
                return local+"\r\n"+DiagnosticLog.DriveStatus+". A publicação na nuvem depende da sincronização.";
            }catch(Exception ex){
                DiagnosticLog.Write("DRIVE_EXPORT_ERROR",ex.GetType().Name);
                return local+"\r\nNão foi possível concluir a cópia para o Google Drive.";
            }
        }
        async Task StartSettingsFanTest(int kind) {
            if(safetyPending||userActionPending||startupRunning||busy||sensorBusy||exitRequested||IsDisposed||Disposing){
                MessageBox.Show(SettingsOwner,"Aguarde a conclusão da operação atual.","Testes de ventoinhas",MessageBoxButtons.OK,MessageBoxIcon.Information);
                return;
            }
            if(kind==2){
                if(MessageBox.Show(SettingsOwner,"Iniciar os sete passos de teste? Mantenha o notebook na tomada e em atividade leve.","Testes de ventoinhas",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                await RunUserAction(RunCpuTestSuite);return;
            }
            await RunUserAction(async delegate {
                string failure=null;
                try{await TestCpuOnly(kind==1);}
                catch(Exception ex){failure=ex.Message;DiagnosticLog.Write(kind==1?"CPU_COMPARE_ERROR":"CPU_ONLY_ERROR",failure);}
                if(failure!=null)MessageBox.Show(SettingsOwner,failure+await ExportTestLogMessage(),"Teste de ventoinhas",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            });
        }
        async Task RunCpuTestSuite() {
            if (SmartActive || smartCustomOwned || !OnAc || !FanControl.Compatible(last)) {
                DiagnosticLog.Write("CPU_SUITE_ERROR", "Pré-condições iniciais não atendidas.");
                MessageBox.Show(SettingsOwner,"Selecione Auto e conecte o carregador antes de iniciar." + await ExportTestLogMessage(),
                                "Testes de ventoinhas", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var window = new Form {
                Text = "Testes de ventoinhas", FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(480, 213)
            }) {
                var title = new Label { Left = 16, Top = 16, Width = 448, Height = 23 };
                var detail = new Label { Left = 16, Top = 43, Width = 448, Height = 112,
                    Text = "Mantenha o Acer na tomada e a mesma atividade leve durante os testes." };
                var elapsed = new Label { Left = 16, Top = 177, Width = 295, Height = 23 };
                var button = new Button { Left = 355, Top = 171, Width = 109, Height = 28, Text = "Cancelar" };
                window.Controls.AddRange(new Control[] { title, detail, elapsed, button });

                int step = 1;
                bool completed = false;
                using (var cancel = new CancellationTokenSource())
                using (var clock = new System.Windows.Forms.Timer { Interval = 500 }) {
                    button.Click += delegate {
                        if (completed) { window.Close(); return; }
                        cancel.Cancel();
                        button.Enabled = false;
                        button.Text = "Cancelando…";
                    };
                    window.FormClosing += delegate(object sender, FormClosingEventArgs args) {
                        if (completed) return;
                        cancel.Cancel();
                        button.Enabled = false;
                        button.Text = "Cancelando…";
                        args.Cancel = true;
                    };
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    clock.Tick += delegate { elapsed.Text = "Tempo decorrido: " + timer.Elapsed.ToString(@"mm\:ss"); };
                    clock.Start();
                    title.Text = "Passo 1 de 7 · Checagem rápida";
                    window.Show(SettingsOwner);
                    var progress = new Progress<Tuple<int,string>>(value => {
                        if (completed || window.IsDisposed) return;
                        step = value.Item1;
                        title.Text = "Passo " + step + " de 7";
                        detail.Text = value.Item2;
                    });
                    IProgress<Tuple<int,string>> uiProgress = progress;
                    Action<int,string> report = (number, text) => uiProgress.Report(Tuple.Create(number,text));
                    var identity = last;
                    Func<bool> permitted = () => !cancel.IsCancellationRequested && OnAc &&
                        !exitRequested && !IsDisposed && !Disposing;
                    try {
                        await Task.Run(() => {
                            FanControl.TestCpuOnly(identity, permitted, 0,
                                status => report(1, "Checagem rápida\r\n" + status));
                            FanControl.CompareCpuOnly(identity, permitted, report);
                        });
                        title.Text = "7 de 7 passos concluídos";
                        detail.Text = "O Auto foi confirmado.";
                    } catch (Exception ex) {
                        DiagnosticLog.Write("CPU_SUITE_ERROR", ex.Message);
                        title.Text = "Interrompido no passo " + step + " de 7";
                        detail.Text = ex.Message;
                    }
                    try {
                        detail.Text += await ExportTestLogMessage();
                    } finally {
                        completed = true;
                        clock.Stop();
                        button.Text = "Fechar";
                        button.Enabled = true;
                    }
                    // Keep the result visible while releasing the main panel after the dialog closes.
                    if (!window.IsDisposed) {
                        var closed = new TaskCompletionSource<bool>();
                        window.FormClosed += delegate { closed.TrySetResult(true); };
                        await closed.Task;
                    }
                }
            }
        }

        async Task TestCpuOnly(bool compare = false) {
            if (SmartActive || smartCustomOwned || !OnAc || !FanControl.Compatible(last)) {
                DiagnosticLog.Write("CPU_ONLY_ERROR", "Pré-condições iniciais não atendidas.");
                MessageBox.Show(SettingsOwner,"Selecione Auto, conecte o carregador e confirme o hardware antes do teste." + await ExportTestLogMessage(),
                                "Teste de ventoinhas", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string question = compare
                ? "Serão três pares de medições na tomada. Mantenha a mesma atividade leve durante o teste, sem abrir ou fechar aplicativos. Iniciar?"
                : "Deixe o notebook em repouso e na tomada. O teste vai aumentar a CPU brevemente e tentar confirmar o retorno ao Auto. Iniciar?";
            if (MessageBox.Show(SettingsOwner,question,
                                "Teste de ventoinhas", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var identity = last;
            Func<bool> permitted = () => OnAc && !exitRequested && !IsDisposed && !Disposing;
            operationStatus = "Preparando teste. Aguardando confirmação de Auto, GPU em repouso e temperaturas.";
            RefreshUI();
            if (compare) await Task.Run(() => FanControl.CompareCpuOnly(identity, permitted));
            else await Task.Run(() => FanControl.TestCpuOnly(identity, permitted));
            operationStatus = compare ? "Comparação concluída. Abra o log de diagnóstico." :
                "Teste concluído. CPU respondeu no modo misto e Auto foi restaurado.";
            MessageBox.Show(SettingsOwner,operationStatus + await ExportTestLogMessage(), "Teste de ventoinhas", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
#endif
    }
}
