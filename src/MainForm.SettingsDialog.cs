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
        // Settings are presentation only; existing hardware, safety and persistence paths remain authoritative.
        sealed class SettingsDialog : Form {
            readonly MainForm owner;
            readonly TableLayoutPanel shell,body;
            readonly Panel nav,viewport,footer,header;
            readonly Label heading,subtitle,sectionTitle,sectionDescription,saveHint;
            readonly Button close;
            const int StartupPage=0,InterfacePage=1,FansPage=2,MaintenancePage=3,ExperimentsPage=4,HardwareTestsPage=5,TestLogsPage=6,MonitoringPage=7,BatteryPage=8;
            readonly Button[] sections=new Button[9];
            readonly Panel[] pages=new Panel[9];
            readonly TableLayoutPanel[] lists=new TableLayoutPanel[9];
            readonly string[] titles={"Sistema e Sobre","Aparência","Desempenho e Ventoinhas","Manutenção","Experimentos","Testes de hardware","Logs de testes","Monitoramento e Sensores","Bateria"};
            readonly string[] descriptions={
                "Inicialização, fechamento e informações do dispositivo.",
                "Personalize a experiência e o acesso ao painel.",
                "Preferências de uso diário do modo Inteligente e da restauração das ventoinhas.",
                "Restaure as preferências do aplicativo quando necessário.",
                "Ajustes experimentais e manutenção do aprendizado.",
                "Testes supervisionados. As proteções térmicas permanecem ativas.",
                "Diagnóstico e envio de dados para análise do projeto.",
                "Sensores disponíveis e histórico de até 60 segundos.",
                "Carga, telemetria e recursos disponíveis no equipamento."
            };
            Label dailyHeading,developmentHeading;
            Label deviceDetails,fanDetails,monitorDetails,gpuDetails,batteryDetails;
            static bool Development(int page){return page==ExperimentsPage||page==HardwareTestsPage||page==TestLogsPage;}
            sealed class ToggleBinding {
                public CheckBox Control;public Func<bool> Read,Allowed;
            }
            sealed class ActionBinding {
                public Button Control;public Func<bool> Allowed;
            }
            readonly System.Collections.Generic.List<ToggleBinding> toggles=new System.Collections.Generic.List<ToggleBinding>();
            readonly System.Collections.Generic.List<ActionBinding> actions=new System.Collections.Generic.List<ActionBinding>();
            Label drivePath,driveState,keyboardStatus;
            readonly WindowsSwitch keyboardSwitch=new WindowsSwitch();
            ComboBox theme;
            bool refreshing,actionBusy;
            int selected;
            readonly System.Windows.Forms.Timer statusTimer=new System.Windows.Forms.Timer();
            readonly ToolTip detailTip=new ToolTip { AutoPopDelay=15000,InitialDelay=400,ReshowDelay=100,ShowAlways=true };
            public SettingsDialog(MainForm owner){
                this.owner=owner;
                Text="PC Sense — Configurações";Font=new Font(NitroTheme.Ui,10);
                AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
                StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MinimizeBox=false;MaximizeBox=false;
                // Fixed logical layout avoids scroll jumps and prevents shrinking below the content.
                FormBorderStyle=FormBorderStyle.FixedDialog;ClientSize=new Size(920,640);
                AutoScroll=false;
                shell=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12)};
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute,72));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
                Controls.Add(shell);
                header=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,6),Padding=new Padding(14,4,14,4)};
                var headerRows=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
                headerRows.RowStyles.Add(new RowStyle(SizeType.Absolute,35));headerRows.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                heading=LabelOf("Configurações",19,true);heading.Dock=DockStyle.Fill;
                subtitle=LabelOf("PC Sense  •  v"+DiagnosticLog.AppVersion,9,false);subtitle.Dock=DockStyle.Fill;
                headerRows.Controls.Add(heading,0,0);headerRows.Controls.Add(subtitle,0,1);
                header.Controls.Add(headerRows);shell.Controls.Add(header,0,0);
                body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
                body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,238));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                shell.Controls.Add(body,0,1);
                nav=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8),Margin=new Padding(0,0,10,0),AutoScroll=true};
                var navList=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
                navList.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                dailyHeading=LabelOf("Preferências",9,true);
                developmentHeading=LabelOf("Diagnóstico e testes",9,true);
                AddRow(navList,dailyHeading,29);
                foreach(int i in new[]{InterfacePage,FansPage,MonitoringPage,BatteryPage,StartupPage,MaintenancePage,ExperimentsPage,HardwareTestsPage,TestLogsPage}){
                    if(i==ExperimentsPage)AddRow(navList,developmentHeading,32);
#if !DEV_TEST
                    if(i==HardwareTestsPage)continue;
#endif
                    int index=i;
                    sections[i]=MakeButton(titles[i]);sections[i].TextAlign=ContentAlignment.MiddleLeft;sections[i].Padding=new Padding(10,0,4,0);
                    sections[i].AccessibleDescription=Development(i)?"Área exclusiva de testes e desenvolvimento":"Configuração de uso diário";
                    sections[i].Click+=delegate{ShowSection(index);};
                    AddRow(navList,sections[i],35);
                    sections[i].Margin=new Padding(0,0,0,5);
                }
                nav.Controls.Add(navList);body.Controls.Add(nav,0,0);
                var content=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(12),Margin=Padding.Empty};
                content.RowStyles.Add(new RowStyle(SizeType.Absolute,34));content.RowStyles.Add(new RowStyle(SizeType.Absolute,34));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                sectionTitle=LabelOf("",16,true);sectionTitle.Dock=DockStyle.Fill;sectionDescription=LabelOf("",9,false);sectionDescription.Dock=DockStyle.Fill;
                content.Controls.Add(sectionTitle,0,0);content.Controls.Add(sectionDescription,0,1);
                viewport=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};content.Controls.Add(viewport,0,2);body.Controls.Add(content,1,0);
                for(int i=0;i<pages.Length;i++){
                    pages[i]=new Panel{Dock=DockStyle.Fill,AutoScroll=true,Visible=false,Margin=Padding.Empty};
                    lists[i]=new TableLayoutPanel{Dock=DockStyle.Top,ColumnCount=1,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
                    lists[i].ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                    pages[i].Controls.Add(lists[i]);viewport.Controls.Add(pages[i]);
                }

                AddAsyncToggle(0,"Iniciar com o Windows","Registra esta versão para o próximo login.",()=>owner.prefs.system.startWithWindows,async value=>{await owner.ConfigureLogin(value);});
                AddToggle(0,"Iniciar na bandeja","Abre o aplicativo minimizado, sem exibir o painel.",()=>owner.prefs.ui.startMinimized,v=>owner.prefs.ui.startMinimized=v);
                AddToggle(StartupPage,"Minimizar ao fechar","Se desativado, encerra pelo fluxo seguro de saída.",()=>owner.prefs.ui.closeToTray,v=>owner.prefs.ui.closeToTray=v);
                deviceDetails=AddLiveInfo(StartupPage,"Dispositivo e versão",72);
                // Normal updates already register the validated build; manual promotion is a development/recovery tool.

                AddTheme();
                AddKeyboard();
                AddToggle(1,"Lembrar posição da janela","Restaura a última posição do painel.",()=>owner.prefs.ui.rememberWindowPosition,v=>{
                    owner.prefs.ui.rememberWindowPosition=v;
                    if(!v){owner.prefs.ui.x=null;owner.prefs.ui.y=null;}else owner.RememberPosition();
                });
                AddToggle(1,"Abrir com a tecla NitroSense","Mantém o atalho físico do notebook integrado.",()=>owner.prefs.ui.nitroKeyEnabled,v=>{owner.prefs.ui.nitroKeyEnabled=v;owner.SyncNitroKey();});

                fanDetails=AddLiveInfo(FansPage,"Modo supervisionado",70);
                AddToggle(2,"Restaurar modo das ventoinhas","Aplica o modo preferido na inicialização, se permitido pelas proteções.",()=>owner.prefs.fans.restoreOnStartup,v=>{owner.prefs.fans.restoreOnStartup=v;if(!v)owner.CancelPendingSmart();});
                AddToggle(2,"Aprendizado térmico preditivo","Aprende com o histórico térmico quando o modo Inteligente está ativo.",()=>owner.prefs.fans.predictiveLearning,v=>{owner.prefs.fans.predictiveLearning=v;owner.SyncPrediction();});
                 AddToggle(2,"Permitir restaurar Máximo na tomada","Autoriza restaurar esse modo somente com alimentação externa.",()=>owner.prefs.fans.allowMaximum,v=>owner.prefs.fans.allowMaximum=v,()=>owner.prefs.fans.restoreOnStartup);

                monitorDetails=AddLiveInfo(MonitoringPage,"Coleta de sensores",82);
                gpuDetails=AddLiveInfo(MonitoringPage,"Origem dos sensores",124);
                AddAction(MonitoringPage,"Estado do hardware","Consulte sensores, modo do firmware e informações de diagnóstico.","Consultar",()=>{owner.ShowHardwareState();return Task.FromResult(0);});
                batteryDetails=AddLiveInfo(BatteryPage,"Estado da bateria e carga",105);
                AddLiveInfo(BatteryPage,"Proteção de carga",66).Text="O controle de 80% fica no painel quando o firmware é compatível. A alteração exige confirmação e a calibração bloqueia comandos.";
                AddAction(MaintenancePage,"Restaurar padrões","Restaura preferências e desativa o login automático após confirmação. Não altera os ajustes do firmware.","Restaurar",()=>owner.ResetSettings());

                AddToggle(ExperimentsPage,"Antecipar ventoinhas (experimental)","Permite a antecipação existente, sujeita às proteções do firmware.",()=>owner.prefs.fans.predictiveControl,v=>owner.prefs.fans.predictiveControl=v,()=>owner.prefs.fans.predictiveLearning);
                AddAction(ExperimentsPage,"Limpar histórico preditivo","Apaga os perfis aprendidos após confirmação. O aprendizado recomeça.","Limpar histórico",()=>{owner.ClearPrediction();return Task.FromResult(0);});
                AddAction(ExperimentsPage,"Usar esta versão no próximo login","Registro manual do executável atual. A atualização normal já registra a versão testada.","Registrar versão",async()=>{await owner.ConfigureLogin(true);});
#if DEV_TEST
                AddAction(HardwareTestsPage,"Executar todos os testes de ventoinhas","Sequência de sete passos, com progresso, cancelamento e exportação do log.","Executar todos",()=>owner.StartSettingsFanTest(2));
                AddAction(HardwareTestsPage,"Testar reforço só na CPU","Teste rápido do reforço e da recuperação para Auto.","Teste rápido",()=>owner.StartSettingsFanTest(0));
                AddAction(HardwareTestsPage,"Comparar Auto e reforço só na CPU","Comparação de três pares de medições com carga leve.","Comparar",()=>owner.StartSettingsFanTest(1));
#endif

                AddToggle(TestLogsPage,"Log detalhado (diagnóstico)","O formato compacto é padrão; ative detalhes extras apenas para investigar falhas.",()=>owner.prefs.monitoring.detailedLog,v=>{owner.prefs.monitoring.detailedLog=v;DiagnosticLog.Write("LOG_LEVEL",v?"detailed":"compact");});
                AddToggle(TestLogsPage,"Copiar logs para Google Drive","Cópias periódicas na pasta logs existente do projeto.",()=>owner.prefs.monitoring.driveLogEnabled,v=>owner.ChangeDriveLog(v));
                AddAction(TestLogsPage,"Pasta de logs do projeto","Selecione a pasta sincronizada logs ou a raiz do projeto.","Selecionar pasta",()=>{owner.SelectDriveLogFolder();return Task.FromResult(0);});
                AddDriveInfo();
                AddAction(TestLogsPage,"Copiar log agora","Copia o log para a pasta sincronizada. O envio à nuvem depende do Google Drive.","Copiar agora",()=>owner.SendSettingsLog(),()=>owner.prefs.monitoring.driveLogEnabled);

                footer=new Panel{Dock=DockStyle.Fill,Padding=new Padding(10,4,10,0),Margin=new Padding(0,6,0,0)};
                close=MakeButton("Concluir");close.Dock=DockStyle.Right;close.Width=120;close.Click+=delegate{Close();};
                saveHint=LabelOf("Alterações salvas automaticamente.",9,false);saveHint.Dock=DockStyle.Fill;saveHint.TextAlign=ContentAlignment.MiddleLeft;
                footer.Controls.Add(saveHint);footer.Controls.Add(close);shell.Controls.Add(footer,0,2);
                CancelButton=close;
                statusTimer.Interval=2000;statusTimer.Tick+=delegate{RefreshDrive();RefreshLive();};statusTimer.Start();
                FormClosing+=delegate(object sender,FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing&&actionBusy)e.Cancel=true;};
                FormClosed+=delegate{statusTimer.Stop();};
                Shown+=delegate{
                    Rectangle area=Screen.FromControl(owner).WorkingArea;
                    Size=new Size(Math.Min(Width,Math.Max(1,area.Width-16)),Math.Min(Height,Math.Max(1,area.Height-16)));
                    Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
                };
                ShowSection(InterfacePage);ApplyTheme();RefreshState();
            }
            static Label LabelOf(string text,float size,bool bold){
                return new Label{Text=text,Font=new Font(NitroTheme.Ui,size,bold?FontStyle.Bold:FontStyle.Regular),AutoSize=false,Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleLeft};
            }
            static Button MakeButton(string text){
                var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Cursor=Cursors.Hand,Font=new Font(NitroTheme.Ui,10)};
                b.FlatAppearance.BorderSize=1;return b;
            }
            TableLayoutPanel Card(int page,int height){
                var card=new TableLayoutPanel{ColumnCount=1,RowCount=0,Dock=DockStyle.Fill,Margin=new Padding(0,0,0,6),Padding=new Padding(10,5,10,5)};
                card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var list=lists[page];int row=list.RowCount++;list.RowStyles.Add(new RowStyle(SizeType.Absolute,height+6));list.Controls.Add(card,0,row);
                return card;
            }
            void AddRow(TableLayoutPanel card,Control control,int height){
                int row=card.RowCount++;card.RowStyles.Add(new RowStyle(SizeType.Absolute,height));control.Dock=DockStyle.Fill;control.Margin=Padding.Empty;card.Controls.Add(control,0,row);
            }
            void AddToggle(int page,string title,string description,Func<bool> read,Action<bool> write,Func<bool> allowed=null){
                AddAsyncToggle(page,title,description,read,delegate(bool value){write(value);owner.SavePrefs();return Task.FromResult(0);},allowed);
            }
            void AddAsyncToggle(int page,string title,string description,Func<bool> read,Func<bool,Task> write,Func<bool> allowed=null){
                var card=Card(page,64);
                var check=new CheckBox{Text=title,Font=new Font(NitroTheme.Ui,10,FontStyle.Bold),AutoSize=false,AccessibleName=title,UseVisualStyleBackColor=false};
                AddRow(card,check,25);var desc=LabelOf(description,9,false);desc.Padding=new Padding(22,0,0,0);AddRow(card,desc,29);
                toggles.Add(new ToggleBinding{Control=check,Read=read,Allowed=allowed});
                check.CheckedChanged+=async delegate{
                    if(refreshing||actionBusy)return;
                    bool value=check.Checked;await RunAction(()=>write(value));
                };
            }
            void AddAction(int page,string title,string description,string caption,Func<Task> run,Func<bool> allowed=null){
                var card=Card(page,72);
                card.ColumnCount=2;card.ColumnStyles.Clear();
                card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,164));
                AddRow(card,LabelOf(title,10,true),25);AddRow(card,LabelOf(description,9,false),37);
                var button=MakeButton(caption);button.Dock=DockStyle.Fill;button.Margin=new Padding(10,10,0,10);
                card.Controls.Add(button,1,0);card.SetRowSpan(button,2);
                actions.Add(new ActionBinding{Control=button,Allowed=allowed});
                button.Click+=async delegate{await RunAction(run);};
            }
            Label AddLiveInfo(int page,string title,int height){
                var card=Card(page,height);
                AddRow(card,LabelOf(title,10,true),24);
                var live=LabelOf("—",9,false);AddRow(card,live,height-34);return live;
            }
            void RefreshLive(){
                if(IsDisposed||Disposing||deviceDetails==null)return;
                deviceDetails.Text=owner.deviceIdentity.Text+"  •  v"+DiagnosticLog.AppVersion;
                fanDetails.Text=owner.fanStatusLabel.Text+"\r\n"+(String.IsNullOrEmpty(owner.smartStatus)?"Comandos dependem do hardware e do modo confirmados.":owner.smartStatus);
                monitorDetails.Text=owner.intervalActual.Text+"  •  Solicitado: "+owner.monitorTimer.Interval+" ms\r\nHistórico: últimos 60 s; lacunas quando não há amostra válida.";
                gpuDetails.Text=owner.last!=null&&owner.last.Model=="PC Genérico"
                    ? "CPU e GPU: seleção genérica pelo LibreHardwareMonitor.\r\nLeituras dependem dos sensores disponíveis e da identificação do dispositivo."
                    : "CPU: "+(IndependentTemperatures.CpuStatus??"—")+"\r\nGPU: "+(owner.dashboardIntelSelected?"Intel integrada (uso); temperatura/RPM NVIDIA. "+(IndependentTemperatures.GpuStatus??"—"):IndependentTemperatures.GpuStatus??"—")+"\r\n"+(IndependentTemperatures.GpuComparison??"Comparação Windows: aguardando amostra válida.");
                batteryDetails.Text=owner.lblCharge.Text+"  •  "+owner.lblPower.Text+"  •  "+owner.lblCharging.Text+"\r\nPotência de carga: "+owner.lblChargeWatts.Text+"\r\n"+owner.lblLimitState.Text+": "+owner.lblLimit.Text+"\r\nSaúde da bateria: não disponível neste sensor.";
            }
            void AddDriveInfo(){
                var card=Card(TestLogsPage,54);
                drivePath=LabelOf("Pasta: não selecionada",9,false);drivePath.AutoEllipsis=true;AddRow(card,drivePath,22);
                driveState=LabelOf("Situação: desativado",9,false);driveState.AutoEllipsis=true;AddRow(card,driveState,22);
            }
            void AddKeyboard(){
                var card=Card(InterfacePage,84);
                AddRow(card,LabelOf("Retroiluminação do teclado",10,true),23);
                var row=owner.SwitchRow("Desligar após 30 s",keyboardSwitch,async delegate{
                    if(!owner.CanWriteKeyboard()||owner.userActionPending||owner.safetyPending)return;
                    bool target=!owner.keyboardInfo.TimeoutEnabled;
                    await RunAction(()=>owner.RunUserAction(()=>owner.ChangeKeyboardAndRefresh(target)));
                });
                AddRow(card,row,28);
                keyboardStatus=LabelOf("Estado do firmware: —",9,false);
                keyboardStatus.AutoEllipsis=true;AddRow(card,keyboardStatus,23);
            }
            public void RefreshKeyboardState(){
                if(IsDisposed||Disposing||keyboardStatus==null)return;
                bool known=owner.keyboardInfo!=null&&owner.keyboardInfo.Supported;
                bool ready=owner.preferencesAvailable&&!actionBusy&&!owner.safetyPending&&!owner.startupRunning&&!owner.userActionPending&&!owner.exitRequested;
                keyboardSwitch.SetConfirmed(known?(bool?)owner.keyboardInfo.TimeoutEnabled:null,ready&&owner.CanWriteKeyboard(),owner.sensorBusy);
                string state=owner.sensorBusy&&!String.IsNullOrEmpty(owner.keyboardOperationState)?owner.keyboardOperationState:
                    known?(owner.keyboardInfo.TimeoutEnabled?"30 segundos":"Sempre ligada"):"Não confirmado";
                keyboardStatus.Text="Estado do firmware: "+state;
                keyboardStatus.ForeColor=known?NitroTheme.Green:NitroTheme.Muted;
            }
            void AddTheme(){
                var card=Card(InterfacePage,64);
                card.ColumnCount=2;card.ColumnStyles.Clear();card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,164));
                AddRow(card,LabelOf("Tema",10,true),25);AddRow(card,LabelOf("Escolha o modo visual ou acompanhe o tema do Windows.",9,false),29);
                theme=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,AccessibleName="Tema",Dock=DockStyle.Top,Margin=new Padding(10,12,0,0)};
                theme.Items.AddRange(new object[]{"Escuro","Claro","Sistema"});card.Controls.Add(theme,1,0);card.SetRowSpan(theme,2);
                theme.SelectedIndexChanged+=delegate{if(!refreshing&&!actionBusy&&theme.SelectedIndex>=0){owner.SelectTheme((ThemePreference)theme.SelectedIndex,true);RefreshState();}};
            }
            async Task RunAction(Func<Task> action){
                if(actionBusy||!owner.preferencesAvailable||owner.exitRequested)return;
                actionBusy=true;RefreshState();
                try{await action();}
                catch(Exception ex){DiagnosticLog.Write("SETTINGS_ERROR",ex.GetType().Name);if(!IsDisposed&&!Disposing)MessageBox.Show(this,ex.Message,"PC Sense",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                finally{actionBusy=false;if(!IsDisposed&&!Disposing)RefreshState();}
            }
            public void RefreshState(){
                if(IsDisposed||Disposing)return;
                refreshing=true;
                try{
                    bool enabled=owner.preferencesAvailable&&!actionBusy&&!owner.exitRequested;
                    foreach(var item in toggles){item.Control.Checked=item.Read();item.Control.Enabled=enabled&&(item.Allowed==null||item.Allowed());}
                    foreach(var item in actions)item.Control.Enabled=enabled&&(item.Allowed==null||item.Allowed());
                    theme.SelectedIndex=(int)owner.themePreference;theme.Enabled=enabled;close.Enabled=!actionBusy;
                    saveHint.Text=actionBusy||owner.loginBusy?"Aplicando configuração…":"Alterações salvas automaticamente.";
                    RefreshKeyboardState();RefreshDrive();RefreshLive();
                }finally{refreshing=false;}
            }
            void RefreshDrive(){
                if(IsDisposed||Disposing)return;
                string path=owner.prefs.monitoring.driveLogFolder;
                string location="Pasta: "+(String.IsNullOrEmpty(path)?"não selecionada":path);
                if(drivePath.Text!=location){drivePath.Text=location;detailTip.SetToolTip(drivePath,location);}
                drivePath.AccessibleDescription=path;
                string state="Situação: "+DiagnosticLog.DriveStatus;
                if(driveState.Text!=state){driveState.Text=state;detailTip.SetToolTip(driveState,state);}
            }
            void ShowSection(int index){
                selected=index;sectionTitle.Text=titles[index];sectionDescription.Text=descriptions[index];
                sectionTitle.ForeColor=Development(index)?NitroTheme.Orange:NitroTheme.Text;
                for(int i=0;i<pages.Length;i++)pages[i].Visible=i==index;
                pages[index].BringToFront();PaintNavigation();
            }
            void PaintNavigation(){
                for(int i=0;i<sections.Length;i++){
                    if(sections[i]==null)continue;
                    sections[i].BackColor=i==selected?NitroTheme.Selected:NitroTheme.Surface;
                    sections[i].ForeColor=i==selected?Color.White:NitroTheme.Text;
                    sections[i].FlatAppearance.BorderColor=i==selected?NitroTheme.SelectedEdge:NitroTheme.Surface;
                }
            }
            void PaintTree(Control root){
                bool isCard=root is TableLayoutPanel&&Array.IndexOf(lists,root.Parent as TableLayoutPanel)>=0;
                root.BackColor=isCard?NitroTheme.Panel:root.Parent==null?NitroTheme.Surface:root.Parent.BackColor;
                root.ForeColor=root is Label&&((Label)root).Font.Size<=9?NitroTheme.Muted:NitroTheme.Text;
                var button=root as Button;
                if(button!=null){button.BackColor=NitroTheme.Tile;button.FlatAppearance.BorderColor=NitroTheme.Edge;button.FlatAppearance.MouseOverBackColor=NitroTheme.Hover;button.FlatAppearance.MouseDownBackColor=NitroTheme.Pressed;}
                foreach(Control child in root.Controls)PaintTree(child);
            }
            public void ApplyTheme(){
                if(IsDisposed||Disposing)return;
                PaintTree(this);BackColor=shell.BackColor=NitroTheme.Background;
                heading.ForeColor=NitroTheme.Text;subtitle.ForeColor=NitroTheme.Muted;
                dailyHeading.ForeColor=NitroTheme.Muted;developmentHeading.ForeColor=NitroTheme.Orange;
                close.BackColor=NitroTheme.Selected;close.ForeColor=Color.White;close.FlatAppearance.BorderColor=NitroTheme.SelectedEdge;
                sectionTitle.ForeColor=Development(selected)?NitroTheme.Orange:NitroTheme.Text;
                PaintNavigation();RefreshKeyboardState();Invalidate(true);
            }
            protected override void Dispose(bool disposing){if(disposing){statusTimer.Dispose();detailTip.Dispose();}base.Dispose(disposing);}
        }
    }
}
