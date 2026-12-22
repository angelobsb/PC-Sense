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
        Label Heading(string text){string key=text.StartsWith("Bateria")?"battery":text.StartsWith("Retro")?"keyboard":text.StartsWith("Temperaturas")?"temperature":text.StartsWith("Ventoinhas")?"fan":"activity";var l=new IconHeading(key){Text=text,Dock=DockStyle.Fill,Margin=Padding.Empty,Font=new Font(NitroTheme.Ui,11,FontStyle.Bold),TextAlign=ContentAlignment.MiddleLeft,ForeColor=accent,AutoEllipsis=false};return l;}
        void FormatLabel(Label l,float size,bool bold,Color color){l.Dock=DockStyle.Fill;l.Margin=new Padding(0);l.TextAlign=ContentAlignment.MiddleLeft;l.Font=new Font(NitroTheme.Ui,size,bold?FontStyle.Bold:FontStyle.Regular);l.ForeColor=color;l.AutoEllipsis=false;}
        Button ActionButton(string caption,EventHandler action,bool fanMode=false){Button b=fanMode?(Button)new FanModeButton():new Button();b.Text=caption;b.Dock=DockStyle.Fill;b.Margin=new Padding(0,3,0,3);b.FlatStyle=FlatStyle.Flat;b.BackColor=tile;b.ForeColor=textMain;b.UseVisualStyleBackColor=false;b.Font=new Font(NitroTheme.Ui,10);b.Cursor=Cursors.Hand;b.FlatAppearance.BorderColor=border;b.FlatAppearance.MouseOverBackColor=NitroTheme.Hover;b.Click+=action;return b;}
        void FitDashboard(){
            if(sizing||viewport==null||shell==null||head==null||primaryRow==null||secondaryRow==null)return;
            sizing=true;
            try{
                float scale;using(var graphics=CreateGraphics())scale=graphics.DpiX/96f;
                int width=Math.Min((int)(1100*scale),viewport.ClientSize.Width);
                int mode=width/scale>=1060?0:width/scale>=800?1:width/scale>=700?2:3;
                int headerHeight=mode==0?72:mode>=2?154:112;
                int primaryHeight=mode<=1?354:696;
                int secondaryHeight=mode<=1?196:mode==2?392:588;
                int total=headerHeight+primaryHeight+secondaryHeight+24;
                bool scroll=total*scale>viewport.ClientSize.Height;
                if(scroll)width=Math.Max(1,width-SystemInformation.VerticalScrollBarWidth);
                viewport.AutoScroll=scroll;
                shell.Size=new Size(width,(int)Math.Round(total*scale));
                shell.Location=new Point(Math.Max(0,(viewport.ClientSize.Width-width)/2),viewport.AutoScrollPosition.Y);
                if(layoutMode!=mode){
                    layoutMode=mode;
                    shell.SuspendLayout();head.SuspendLayout();
                    try{
                        head.Controls.Remove(commandControls);
                        head.RowStyles[0].Height=40*scale;
                        head.RowStyles[1].Height=mode==0?0:(mode>=2?84:40)*scale;
                        head.SetColumnSpan(commandControls,mode==0?1:3);
                        head.Controls.Add(commandControls,mode==0?1:0,mode==0?0:1);
                        head.SetRowSpan(commandControls,1);
                        shell.RowStyles[0].Height=headerHeight*scale;
                        shell.RowStyles[1].Height=primaryHeight*scale;
                        shell.RowStyles[2].Height=secondaryHeight*scale;
                        ArrangeCards(primaryRow,new Control[]{metricTiles[0],metricTiles[1]},mode<=1?2:1);
                        ArrangeCards(secondaryRow,new Control[]{metricTiles[2],metricTiles[3],batteryCard},mode<=1?3:mode==2?2:1);
                    } finally{head.ResumeLayout(true);shell.ResumeLayout(true);}
                }
                if(roundedWindowSize!=Size){roundedWindowSize=Size;RoundedGeometry.Apply(this,12);}
            }finally{sizing=false;}
        }
        static void ArrangeCards(TableLayoutPanel grid,Control[] cards,int columns){
            grid.SuspendLayout();
            try{
                grid.Controls.Clear();grid.ColumnStyles.Clear();grid.RowStyles.Clear();
                grid.ColumnCount=columns;grid.RowCount=(cards.Length+columns-1)/columns;
                for(int i=0;i<columns;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/columns));
                for(int i=0;i<grid.RowCount;i++)grid.RowStyles.Add(new RowStyle(SizeType.Percent,100f/grid.RowCount));
                int gap;using(var g=grid.CreateGraphics())gap=(int)Math.Round(12*g.DpiX/96f);
                for(int i=0;i<cards.Length;i++){
                    grid.SetColumnSpan(cards[i],1);
                    cards[i].Margin=new Padding(0,0,i%columns==columns-1||i==cards.Length-1?0:gap,i/columns<grid.RowCount-1?gap:0);
                    grid.Controls.Add(cards[i],i%columns,i/columns);
                    if(i==cards.Length-1&&i%columns==0&&i>0&&columns>1)grid.SetColumnSpan(cards[i],columns);
                }
            }finally{grid.ResumeLayout(true);}
        }
        void FitWorkArea(){
            Rectangle work=prefs.ui.rememberWindowPosition&&prefs.ui.x.HasValue&&prefs.ui.y.HasValue
                ? Screen.FromPoint(new Point(prefs.ui.x.Value,prefs.ui.y.Value)).WorkingArea : Screen.FromControl(this).WorkingArea;
            float scale=1;using(var g=CreateGraphics())scale=g.DpiX/96f;
            int w=Math.Min((int)Math.Round(1100*scale),Math.Max(1,work.Width-16));
            int h=Math.Min((int)Math.Round(650*scale),Math.Max(1,work.Height-16));
            MinimumSize=Size.Empty;Size=new Size(w,h);
            int x=work.Left+(work.Width-Width)/2,y=work.Top+(work.Height-Height)/2;
            if(prefs.ui.rememberWindowPosition&&prefs.ui.x.HasValue&&prefs.ui.y.HasValue) {
                x=Math.Max(work.Left,Math.Min(work.Right-Width,prefs.ui.x.Value));
                y=Math.Max(work.Top,Math.Min(work.Bottom-Height,prefs.ui.y.Value));
            }
            Location=new Point(x,y);
            FitDashboard();
        }
        TableLayoutPanel SegmentGroup(float[] widths){
            var grid=new FluentSegmentPanel{Dock=DockStyle.Fill,ColumnCount=widths.Length,RowCount=1,BackColor=tile,Padding=new Padding(4),Margin=Padding.Empty};
            foreach(float w in widths)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,w));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));return grid;
        }
        Label FluentLabel(string text,ContentAlignment align){
            var label=MakeLabel(text,9.75f,false,align);label.Font=FluentFonts.Create("Label",9.75f,GraphicsUnit.Point);
            label.UseCompatibleTextRendering=false;return label;
        }
        Button HeaderIcon(string glyph,string name,EventHandler action){
            var b=new FluentIconButton(glyph){Size=new Size(36,36),Anchor=AnchorStyles.None,Margin=Padding.Empty,FlatStyle=FlatStyle.Flat,AccessibleName=name,Text=name,Cursor=Cursors.Hand};
            b.Click+=action;return b;
        }
        TableLayoutPanel Segments(){
            var grid=SegmentGroup(new[]{42f,42f,42f});string[] labels={"1s","2s","3s"};
            for(int i=0;i<3;i++){
                int index=i;
                var b=new IntervalRadioButton{Appearance=Appearance.Button,AutoCheck=true,AutoSize=false,Text=labels[i],Dock=DockStyle.Fill,Margin=new Padding(0,0,i==2?0:4,0),FlatStyle=FlatStyle.Flat,TextAlign=ContentAlignment.MiddleCenter,UseVisualStyleBackColor=false,Font=FluentFonts.Create("Label",9.75f,GraphicsUnit.Point),Cursor=Cursors.Hand,AccessibleName="Intervalo "+labels[i]};
                b.FlatAppearance.MouseOverBackColor=NitroTheme.Hover;b.FlatAppearance.MouseDownBackColor=NitroTheme.Pressed;
                intervalButtons[i]=b;grid.Controls.Add(b,i,0);
                b.CheckedChanged+=delegate{if(!intervalSelecting&&b.Checked)ChangeSensorInterval(index);};
            }
            intervalSelecting=true;intervalButtons[1].Checked=true;intervalSelecting=false;PaintSegments(true);return grid;
        }
        void PaintSegments(bool enabled){
            for(int i=0;i<3;i++){
                RadioButton b=intervalButtons[i];if(b==null)continue;bool selected=monitorTimer.Interval==intervalValues[i];
                if(b.Enabled!=enabled)b.Enabled=enabled;
                ((IntervalRadioButton)b).Selected=selected;
                Color back=selected?NitroTheme.Selected:tile;Color fore=selected?Color.White:enabled?textMain:NitroTheme.DisabledText;
                if(b.BackColor!=back)b.BackColor=back;if(b.ForeColor!=fore)b.ForeColor=fore;
                b.FlatAppearance.CheckedBackColor=back;b.FlatAppearance.BorderColor=selected?NitroTheme.SelectedEdge:border;
                b.FlatAppearance.MouseOverBackColor=selected&&NitroTheme.IsLight?NitroTheme.SelectedEdge:NitroTheme.Hover;
                b.FlatAppearance.MouseDownBackColor=selected&&NitroTheme.IsLight?NitroTheme.SelectedEdge:NitroTheme.Pressed;
                b.Invalidate();
            }
        }

        public MainForm() {
            prefs=store.Read();
            try{DiagnosticLog.ConfigureDrive(prefs.monitoring.driveLogEnabled?prefs.monitoring.driveLogFolder:null);}
            catch(Exception ex){DiagnosticLog.Write("DRIVE_CONFIG_ERROR",ex.GetType().Name);}
            if(installLogin && Array.IndexOf(Environment.GetCommandLineArgs(),"--prefer-smart")>=0) {
                prefs.fans.preferredMode="Intelligent";prefs.fans.restoreOnStartup=true;
                prefs.monitoring.enabled=true;SavePrefs();
            }
            manualPause=!prefs.monitoring.enabled;
            SuspendLayout();Text="NitroSense Lite | "+DiagnosticLog.AppVersion;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1100,650);DoubleBuffered=true;BackColor=bg;ForeColor=textMain;Font=new Font(NitroTheme.Ui,10);AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;FormBorderStyle=FormBorderStyle.None;
            viewport=new BufferedPanel{Dock=DockStyle.Fill,AutoScroll=false,BackColor=bg};Controls.Add(viewport);
            shell=Rows(62,354,196);shell.Dock=DockStyle.None;shell.Size=new Size(1100,644);shell.Padding=new Padding(12);shell.BackColor=bg;viewport.Controls.Add(shell);
            var header=new RoundedPanel{Dock=DockStyle.Fill,BackColor=surface,Padding=new Padding(12,7,12,7),Margin=new Padding(0,0,0,12)};shell.Controls.Add(header,0,0);
            head=Grid(3,2);head.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,205);head.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,100);head.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,82);
            head.RowStyles[0]=new RowStyle(SizeType.Absolute,40);head.RowStyles[1]=new RowStyle(SizeType.Absolute,0);header.Controls.Add(head);
            var brand=Grid(2,1);brand.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,40);brand.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,100);head.Controls.Add(brand,0,0);
            var logo=new FluentLogo{Dock=DockStyle.Fill,Margin=new Padding(0,2,4,2)};brand.Controls.Add(logo,0,0);
            var brandText=Rows(25,15);brand.Controls.Add(brandText,1,0);
            var titleLabel=MakeLabel("NitroSense Lite",15,true,ContentAlignment.MiddleLeft);titleLabel.Font=FluentFonts.Create("Title",15,GraphicsUnit.Point);titleLabel.UseCompatibleTextRendering=false;brandText.Controls.Add(titleLabel,0,0);
            var version=MakeLabel("v"+DiagnosticLog.AppVersion,8,false,ContentAlignment.MiddleLeft);version.Font=FluentFonts.Create("Number",8.25f,GraphicsUnit.Point);version.UseCompatibleTextRendering=false;version.ForeColor=textMute;brandText.Controls.Add(version,0,1);
            commandControls=new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=Padding.Empty,WrapContents=true,BackColor=surface};
            head.Controls.Add(commandControls,1,0);
            var fanGroup=Grid(2,1);fanGroup.Size=new Size(378,40);fanGroup.Dock=DockStyle.None;fanGroup.Margin=new Padding(0,0,8,0);
            fanGroup.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,130);fanGroup.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,100);
            fanGroup.Controls.Add(FluentLabel("Modo da ventoinha",ContentAlignment.MiddleLeft),0,0);
            var fanButtons=SegmentGroup(new[]{27f,43f,30f});fanGroup.Controls.Add(fanButtons,1,0);
            fanAuto=ActionButton("Auto",async delegate { await RunUserAction(()=>SelectManualFan(1)); },true);
            fanSmart=ActionButton("Inteligente",async delegate { await RunUserAction(EnableSmartFan); },true);
            fanMax=ActionButton("Máximo",async delegate { await RunUserAction(()=>SelectManualFan(2)); },true);
            foreach(var b in new[]{fanAuto,fanSmart,fanMax}){b.Margin=new Padding(0,0,b==fanMax?0:4,0);b.Font=FluentFonts.Create("Label",9.75f,GraphicsUnit.Point);}
            fanButtons.Controls.Add(fanAuto,0,0);fanButtons.Controls.Add(fanSmart,1,0);fanButtons.Controls.Add(fanMax,2,0);commandControls.Controls.Add(fanGroup);
            var divider=new Panel{Size=new Size(1,28),Margin=new Padding(0,5,8,5),BackColor=border};commandControls.Controls.Add(divider);
            var monitorGroup=Grid(2,1);monitorGroup.Dock=DockStyle.None;monitorGroup.Size=new Size(310,40);monitorGroup.Margin=Padding.Empty;monitorGroup.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,174);monitorGroup.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,100);
            switchMonitor.Compact=true;
            var monitorSwitch=SwitchRow("Monitoramento",switchMonitor,async delegate{await ToggleMonitor();});monitorSwitch.ColumnStyles[1].Width=45;monitorGroup.Controls.Add(monitorSwitch,0,0);
            monitorGroup.Controls.Add(Segments(),1,0);commandControls.Controls.Add(monitorGroup);
            var rightTop=Grid(2,1);head.Controls.Add(rightTop,2,0);
            preferencesButton=HeaderIcon("settings","Configurações",delegate{ShowPreferences();});preferencesButton.Enabled=false;rightTop.Controls.Add(preferencesButton,0,0);
            closeButton=HeaderIcon("close","Fechar",delegate{ClosePanel();});rightTop.Controls.Add(closeButton,1,0);
            foreach(Control drag in new Control[]{header,head,titleLabel,logo,version})drag.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,WM_NCLBUTTONDOWN,(IntPtr)HTCAPTION,IntPtr.Zero);}};
            primaryRow=Grid(2,1);primaryRow.Margin=new Padding(0,0,0,12);shell.Controls.Add(primaryRow,0,1);
            secondaryRow=Grid(3,1);shell.Controls.Add(secondaryRow,0,2);
            for(int i=0;i<4;i++)metricTiles[i]=new MetricTile(i,dashboardThermalHistory);
            primaryRow.Controls.Add(metricTiles[0],0,0);primaryRow.Controls.Add(metricTiles[1],1,0);
            secondaryRow.Controls.Add(metricTiles[2],0,0);secondaryRow.Controls.Add(metricTiles[3],1,0);
            batteryCard=Card();batteryCard.Margin=Padding.Empty;secondaryRow.Controls.Add(batteryCard,2,0);
            var battery=Rows(28,22,40,-1);batteryCard.Controls.Add(battery);
            var batteryHeader=Grid(2,1);batteryHeader.ColumnStyles[0].Width=67;batteryHeader.ColumnStyles[1].Width=33;
            var caption=new IconHeading("battery"){Text="Bateria e Carga",Dock=DockStyle.Fill,Font=FluentFonts.Create("Label",11,GraphicsUnit.Point),UseCompatibleTextRendering=false,ForeColor=textMain,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty};
            batteryHeader.Controls.Add(caption,0,0);
            FormatLabel(lblChargeWatts,9,false,textMute);lblChargeWatts.Font=FluentFonts.Create("Number",9,GraphicsUnit.Point);lblChargeWatts.UseCompatibleTextRendering=false;lblChargeWatts.TextAlign=ContentAlignment.MiddleRight;lblChargeWatts.Text="—";batteryHeader.Controls.Add(lblChargeWatts,1,0);battery.Controls.Add(batteryHeader,0,0);
            batteryStatus=FluentLabel("—",ContentAlignment.MiddleCenter);batteryStatus.ForeColor=good;battery.Controls.Add(batteryStatus,0,1);
            batteryBar.Margin=Padding.Empty;battery.Controls.Add(batteryBar,0,2);
            var protection=new RoundedPanel{Dock=DockStyle.Fill,Margin=new Padding(0,8,0,0),BackColor=NitroTheme.Panel,Padding=new Padding(12,0,12,0)};
            switchBattery.Compact=true;
            var protectionSwitch=SwitchRow("Proteção de carga (80%)",switchBattery,async delegate{if(last==null||!CanWriteBattery())return;int target=last.Limit==80?100:80;await RunUserAction(()=>ChangeLimit(target));});
            protectionSwitch.ColumnStyles[1].Width=45;protectionSwitch.BackColor=NitroTheme.Panel;switchBattery.BackColor=NitroTheme.Panel;protection.Controls.Add(protectionSwitch);battery.Controls.Add(protection,0,3);
            // Maintain the same authoritative formatted state for logs and the live settings view.
            var state=new Panel{Visible=false};Controls.Add(state);
            state.Controls.AddRange(new Control[]{deviceIdentity,lblCharge,lblPower,lblLimit,lblLimitState,lblCharging,intervalActual,fanStatusLabel});
            intervalActual.Text="Intervalo real: —";
            viewport.SizeChanged+=delegate{FitDashboard();};Shown+=delegate{FitWorkArea();};ResizeEnd+=delegate{RememberPosition();};
            ResumeLayout(true);FitDashboard();
            ApplyInterval();
            monitorTimer.Period=()=>SmartActive&&OnAc?adaptiveCadence.Period:monitorTimer.Interval;
            monitorTimer.Tick=async delegate {
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(lastPowerTick==0 || (now-lastPowerTick)*1000.0/System.Diagnostics.Stopwatch.Frequency>=1000){lastPowerTick=now;RefreshPower();}
                await PollSensors(false);
                await TryPendingSmart();
            };
            monitorTimer.Failed=delegate(Exception ex){
                if(IsDisposed||Disposing)return;
                monitorEnabled=false;retryMonitor=!manualPause;monitorTimer.Stop();ResetDashboard(true);
                if(SmartActive) StopSmartFan("Coleta interrompida; modo mantido.",true);

                SetText(intervalActual,"Sem leitura");
                RefreshUI();
            };
            recoveryTimer.Interval = 30000;
            recoveryTimer.Tick += async delegate { await HealthTick(); };
            smartWatchdog.Interval=1000;
            smartWatchdog.Tick+=delegate { CheckSmartWatchdog(); };
            // Independent of sensor polling (including when paused or a WMI read is slow).
            // Only reads the Windows power state; no additional Acer WMI calls.
            fanPowerTimer.Interval=1000;
            fanPowerTimer.Tick+=delegate {
                if(IsDisposed || Disposing || exitRequested || !Visible)return;
                long now=System.Diagnostics.Stopwatch.GetTimestamp();
                if(!monitorEnabled || lastPowerTick==0 || (now-lastPowerTick)*1000.0/System.Diagnostics.Stopwatch.Frequency>=1000) {
                    lastPowerTick=now;RefreshPower();
                }
            };
            VisibleChanged+=delegate {
                if(IsDisposed || Disposing || exitRequested)return;
                fanPowerTimer.Enabled=Visible;
                ResetDashboard(false);
                if(Visible)RefreshPower();
            };

            Resize += delegate { if(WindowState == FormWindowState.Minimized) Hide(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                RememberPosition();
                if(e.CloseReason == CloseReason.UserClosing && !exitRequested) {
                    e.Cancel = true;
                    // Closing the panel (including Alt+F4) keeps monitoring active.
                    if(Visible){if(prefs.ui.closeToTray)Hide();else BeginInvoke((Action)ExitApp);}
                    return;
                }
                if(e.CloseReason==CloseReason.WindowsShutDown || e.CloseReason==CloseReason.TaskManagerClosing) {
                    DiagnosticLog.Write("SYSTEM_CLOSE",e.CloseReason.ToString());
                    if(smartSession!=null)smartSession.Cancel();
                    smartWatchdog.Stop();smartPolicy=null;
                }
                if((startupRunning || busy || sensorBusy || pollInFlight || userActionPending) && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.TaskManagerClosing) {
                    e.Cancel = true; exitRequested = false;
                    MessageBox.Show(this, "Aguarde a conclusão da comunicação com o hardware.", "NitroSense Lite", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if(appIcon != null) Icon = appIcon; } catch { }
            trayMenu = new ContextMenuStrip { ShowItemToolTips = false };
            var itemOpen = new ToolStripMenuItem("Abrir painel"); itemOpen.Click += async delegate { await OpenPanel(); };
            var itemExit = new ToolStripMenuItem("Sair"); itemExit.Click += delegate { ExitApp(); };
            trayMenu.Items.Add(itemOpen);
            trayMonitor = new ToolStripMenuItem("Pausar monitoramento");
            trayMonitor.Click += async delegate { await ToggleMonitor(); };
            trayMenu.Items.Add(trayMonitor);
            var hardwareState = new ToolStripMenuItem("Estado do hardware");
            hardwareState.Click += delegate { ShowHardwareState(); };
            trayMenu.Items.Add(hardwareState);
            var logItem=new ToolStripMenuItem("Abrir log de diagnóstico");
            logItem.Click+=delegate {
                string path=DiagnosticLog.PathName;
                try {if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new IOException(DiagnosticLog.Error??"Log indisponível.");System.Diagnostics.Process.Start("notepad.exe","\""+path+"\"");}
                catch(Exception ex){MessageBox.Show(this,ex.Message,"NitroSense Lite — Log",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            };
            trayMenu.Items.Add(logItem);BuildChoices();
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(itemExit);
            tray = new NotifyIcon { Icon = appIcon ?? SystemIcons.Application, Visible = true, ContextMenuStrip = trayMenu, Text = "" };
            tray.MouseClick += async delegate(object sender, MouseEventArgs e) { if(e.Button == MouseButtons.Left) await OpenPanel(); };

            SetOpaqueBackgrounds(this);
            InitializeTheme();
            chargeTelemetryTimer.Interval=5000;
            chargeTelemetryTimer.Tick+=async delegate { await RefreshChargeTelemetry(); };
            VisibleChanged+=async delegate {
                if(IsDisposed||Disposing)return;
                chargeTelemetryGeneration++;
                chargeTelemetryTimer.Enabled=Visible;
                if(Visible&&!startupRunning){SetChargeTelemetry(null);await RefreshChargeTelemetry();}
            };
            RefreshUI();
        }

        void ClosePanel(){if(prefs.ui.closeToTray)Hide();else ExitApp();}

        void InitializeTheme(){
            themeMenu=new ContextMenuStrip { ShowItemToolTips = false };
            string[] names={"Escuro","Claro","Sistema"};
            for(int i=0;i<names.Length;i++){
                ThemePreference mode=(ThemePreference)i;
                var item=new ToolStripMenuItem(names[i]);
                item.Click+=delegate{SelectTheme(mode,true);};
                themeChoices[i]=item;themeMenu.Items.Add(item);
            }
            themeMenu.Renderer=new ThemeMenuRenderer();
            trayMenu.Renderer=new ThemeMenuRenderer();
            themeTimer.Interval=3000;
            themeTimer.Tick+=delegate{if(themePreference==ThemePreference.Automatic && Visible && ThemeSettings.WindowsIsLight(NitroTheme.IsLight)!=NitroTheme.IsLight)UpdateTheme();};
            VisibleChanged+=delegate{if(IsDisposed||Disposing)return;if(Visible && themePreference==ThemePreference.Automatic)UpdateTheme();UpdateThemeTimer();};
            SelectTheme((ThemePreference)Enum.Parse(typeof(ThemePreference),prefs.ui.theme),false);
        }
        void SelectTheme(ThemePreference mode,bool save){
            themePreference=mode;
            for(int i=0;i<themeChoices.Length;i++)themeChoices[i].Checked=(int)mode==i;
            if(save){prefs.ui.theme=mode.ToString();SavePrefs();}
            UpdateTheme();UpdateThemeTimer();
        }
        void UpdateThemeTimer(){
            bool run=themePreference==ThemePreference.Automatic && Visible && !IsDisposed && !Disposing;
            if(themeTimer.Enabled!=run)themeTimer.Enabled=run;
        }
        void UpdateTheme(){
            bool light=themePreference==ThemePreference.Light || (themePreference==ThemePreference.Automatic && ThemeSettings.WindowsIsLight(NitroTheme.IsLight));
            if(light!=NitroTheme.IsLight){
                bool previous=NitroTheme.IsLight;
                NitroTheme.SetLight(light);
                SuspendLayout();
                try {
                    RecolorTree(this,previous);
                    // Selected buttons have explicit contrast, independent of palette translation.
                    PaintSegments(intervalButtons[0].Enabled);
                    PaintFanControls(!startupRunning && !userActionPending && !exitRequested && !busy && !sensorBusy);
                } finally {ResumeLayout(false);}
                Invalidate(true);
            }
            RecolorMenu(themeMenu);RecolorMenu(trayMenu);if(settingsDialog!=null&&!settingsDialog.IsDisposed)settingsDialog.ApplyTheme();
        }
        static void RecolorMenu(ToolStrip menu){
            if(menu==null)return;
            menu.BackColor=NitroTheme.Surface;menu.ForeColor=NitroTheme.Text;
            foreach(ToolStripItem item in menu.Items){
                item.BackColor=NitroTheme.Surface;item.ForeColor=NitroTheme.Text;
                var dropDown=item as ToolStripDropDownItem;
                if(dropDown!=null && dropDown.HasDropDownItems){
                    dropDown.DropDown.Renderer=menu.Renderer;
                    RecolorMenu(dropDown.DropDown);
                }
            }
            menu.Invalidate();
        }
        void RecolorTree(Control control,bool previous){
            // Children first, so inherited colors are read before their parent changes.
            foreach(Control child in control.Controls)RecolorTree(child,previous);
            control.BackColor=NitroTheme.Translate(control.BackColor,previous);
            control.ForeColor=NitroTheme.Translate(control.ForeColor,previous);
            var button=control as ButtonBase;
            if(button!=null && (button is Button || button is RadioButton)){
                button.FlatAppearance.BorderColor=NitroTheme.Edge;
                button.FlatAppearance.MouseOverBackColor=button==closeButton?(NitroTheme.IsLight?Color.FromArgb(250,204,204):Color.FromArgb(145,45,45)):NitroTheme.Hover;
                button.FlatAppearance.MouseDownBackColor=NitroTheme.Pressed;
            }
        }
    }
}
