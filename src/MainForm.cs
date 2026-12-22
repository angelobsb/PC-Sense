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
    sealed partial class MainForm : Form {
        Color bg { get { return NitroTheme.Background; } }
        Color surface { get { return NitroTheme.Surface; } }
        Color tile { get { return NitroTheme.Tile; } }
        Color border { get { return NitroTheme.Edge; } }
        Color accent { get { return NitroTheme.OrangeLight; } }
        Color textMain { get { return NitroTheme.Text; } }
        Color textMute { get { return NitroTheme.Muted; } }
        Color good { get { return NitroTheme.Green; } }
        readonly SensorHistory history=new SensorHistory();
        readonly SensorHistory dashboardThermalHistory=new SensorHistory();
        readonly BatteryBar batteryBar=new BatteryBar();
        readonly MetricTile[] metricTiles=new MetricTile[4];
        DashboardSampler dashboardSampler=new DashboardSampler();
        bool dashboardInFlight;
        int dashboardGeneration;
        bool dashboardIntelSelected;
        readonly DashboardGpuSelection gpuSelection=new DashboardGpuSelection();
        void ResetDashboard(bool clear){
            dashboardGeneration++;dashboardSampler=new DashboardSampler();gpuSelection.Reset();
            for(int i=0;i<metricTiles.Length;i++)if(metricTiles[i]!=null&&(clear||i>=2))metricTiles[i].ClearValue();
        }
        async void RefreshDashboard(SensorBatch batch){
            try{
                if(!monitorEnabled||IsDisposed||Disposing||exitRequested||batch==null)return;
                double now=DashboardSampler.Now();
                metricTiles[0].Usage(DashboardSampler.Percent(batch.CpuUsage),now,"Indisponível");
                double? gpu=DashboardSampler.GpuPercent(batch.GpuPower,batch.GpuIndependent,batch.DashboardGpuLoad);
                double gpuTick=gpu.HasValue&&batch.DashboardGpuLoadTick>0?(double)batch.DashboardGpuLoadTick/System.Diagnostics.Stopwatch.Frequency:now;
                bool fallback=gpuSelection.UseIntel(batch.GpuPower,gpu,gpuTick);
                dashboardIntelSelected=fallback;
                string gpuStatus=batch.GpuPower==3?(batch.GpuDormant?"Suspensa (D3)":"D3 · sem leitura"):"Indisponível";
                if(!fallback)metricTiles[1].Gpu(gpu,gpuTick,gpuStatus,false);
                else metricTiles[1].PrepareIntel(gpuStatus);
                if(!Visible||dashboardInFlight)return;
                dashboardInFlight=true;
                int generation=dashboardGeneration;var sampler=dashboardSampler;
                try{
                    DashboardReading reading=await Task.Run(()=>sampler.Read(fallback));
                    if(!IsDisposed&&!Disposing&&!exitRequested&&Visible&&monitorEnabled&&generation==dashboardGeneration){
                        if(fallback&&dashboardIntelSelected)metricTiles[1].Gpu(reading.IntelLoad,DashboardSampler.Now(),"Intel indisponível",true);
                        metricTiles[0].SetHardwareName(reading.CpuName);
                        metricTiles[1].SetHardwareName(dashboardIntelSelected?reading.IntelName:reading.NvidiaName);
                        metricTiles[2].Ram(reading.Used,reading.Total);metricTiles[3].Network(reading);
                    }
                }finally{dashboardInFlight=false;}
            }catch(Exception){/* optional presentation must never disrupt supervision */}
        }
        Panel viewport;
        TableLayoutPanel shell,head,primaryRow,secondaryRow;
        FlowLayoutPanel commandControls;
        Panel batteryCard;
        Label batteryStatus;
        int layoutMode=-1;
        readonly Label fanStatusLabel=new Label();
        void RefreshBatteryStatus(){
            if(batteryStatus!=null)SetText(batteryStatus,lblPower.Text+" • "+lblCharging.Text);
        }
        bool sizing;
        readonly Label deviceIdentity = new Label();
        readonly Label lblCharge = new Label(), lblPower = new Label(), lblLimit = new Label(), lblLimitState = new Label();
        string keyboardOperationState="";
        readonly Label lblCharging = new Label(), lblChargeWatts = new Label();
        readonly System.Windows.Forms.Timer chargeTelemetryTimer = new System.Windows.Forms.Timer();
        bool chargeTelemetryInFlight;
        int chargeTelemetryGeneration;
        long chargeTelemetryStarted;
        // Last operation result in memory only; no report or footer.
        string operationStatus = "";
        readonly WindowsSwitch switchBattery = new WindowsSwitch();
        readonly WindowsSwitch switchMonitor = new WindowsSwitch();
        readonly SensorPollScheduler monitorTimer = new SensorPollScheduler();
        readonly AdaptiveCadence adaptiveCadence=new AdaptiveCadence();
        readonly RadioButton[] intervalButtons=new RadioButton[3];
        readonly int[] intervalValues={1000,2000,3000};
        bool intervalSelecting;
        Size roundedWindowSize;
        readonly Label intervalActual=new Label();
        long lastSampleTick, lastVisualTick, lastPowerTick;
        double actualIntervalMs;
        int intervalGeneration;
        readonly System.Windows.Forms.Timer recoveryTimer = new System.Windows.Forms.Timer();
        bool retryMonitor, manualPause;
        DateTime lastHealthTick = DateTime.UtcNow;
        ToolStripMenuItem trayMonitor;
        const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 0x2;
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        Icon appIcon;
        Reading last;
        KeyboardTimeoutInfo keyboardInfo;
        FanModeInfo fanInfo;
        string fanError = "";
        Button fanAuto, fanMax, fanSmart, closeButton, preferencesButton;
        SmartFanPolicy smartPolicy;
        ulong smartExpected;
        string smartStatus="";
        double smartLastBatch;
        readonly SmartRecoveryGate recoveryGate=new SmartRecoveryGate();
        double activeSince=-1,activeTotal,outageSince=-1,outageTotal;
        int communicationStops,recoveredStops;
        double lastNativeReturn=-1;int shortRebounds;
        double lastAvailabilityLog=-1;
        void LogAvailability(){double now=SmartNow;DiagnosticLog.Write("SMART_AVAIL",DiagnosticLog.CompactNumber(activeTotal+(activeSince<0?0:now-activeSince))+";"+DiagnosticLog.CompactNumber(outageTotal+(outageSince<0?0:now-outageSince))+";"+communicationStops+";"+recoveredStops);}
        bool smartWriting;
        bool smartCustomOwned,safetyPending;
        CancellationTokenSource smartSession;
        bool? lastAc;
        bool intelPeakLogged;
        string lastSensorStatus,lastSensorError="";
        double lastSensorErrorLog=-1;
        string lastGpuAvailability="";double gpuAvailabilityStart=-1;int gpuAvailabilityCount;
        internal static string GpuAvailability(bool hasTemperature,int power,bool qualified,bool independent){
            if(hasTemperature)return independent?"measured":"fallback";
            if(power==3&&qualified)return "expected_d3";
            if(power==3)return "d3_unqualified";
            if(power==0)return "missing_d0";
            return "transition_or_unknown";
        }
        void ObserveGpuAvailability(SensorBatch batch,int? gpu,double now){
            string kind=GpuAvailability(gpu.HasValue,batch.GpuPower,batch.GpuDormant,batch.GpuIndependent);
            if(kind!=lastGpuAvailability){
                DiagnosticLog.Write("GPU_DIAG",kind+";"+batch.GpuPower+";"+(batch.GpuDormant?1:0)+";"+(batch.GpuIndependent?1:0));
                if(gpuAvailabilityCount>0)DiagnosticLog.Write("GPU_AVAIL",lastGpuAvailability+";"+gpuAvailabilityCount+";"+LogNum(now-gpuAvailabilityStart));
                lastGpuAvailability=kind;gpuAvailabilityStart=now;gpuAvailabilityCount=0;
                DiagnosticLog.Write("GPU_AVAIL_STATE",kind);
            }
            gpuAvailabilityCount++;
        }
        double lastIdleLog=-1;
        bool? lastIdleWarm;
        static readonly Regex LogNumberPattern=new Regex(@"^-?\d+(?:[.,]\d+)?",RegexOptions.CultureInvariant);
        static string LogNumber(string text) {
            if(String.IsNullOrEmpty(text))return "?";
            var m=LogNumberPattern.Match(text);
            return m.Success?m.Value.Replace(',','.'):"?";
        }
        static string LogNum(double n){return DiagnosticLog.CompactNumber(n);}
        static string GpuSourceCode(SensorBatch batch){
            if(!batch.GpuIndependent)return batch.Values[1]=="Não disponível"?"?":"A";
            if(batch.GpuSource!=null&&batch.GpuSource.StartsWith("NVIDIA NVML",StringComparison.Ordinal))return "N";
            if(batch.GpuSource!=null&&batch.GpuSource.StartsWith("D3DKMT",StringComparison.Ordinal))return "K";
            return "?";
        }
        string lastRpmDiagnostic="";double rpmDiagnosticStart=-1;int rpmDiagnosticCount;
        internal static string RpmDiagnostic(int cpuRpm,int gpuRpm,int mask,bool fresh,int? cpu,int? gpu,bool nativeAuto,bool gpuDormant,double? load){
            if(cpuRpm!=0&&gpuRpm!=0)return (cpuRpm<0||gpuRpm<0)?"unavailable":"normal";
            if((mask&56)!=0||cpuRpm<0||gpuRpm<0)return "communication_or_invalid";
            if(!fresh||!cpu.HasValue||(!gpu.HasValue&&!gpuDormant))return "thermal_unknown";
            if(cpu.Value>=70||(gpu.HasValue&&gpu.Value>=65)||(load.HasValue&&load.Value>=30))return "zero_under_load_or_heat";
            if(nativeAuto&&cpu.Value<50&&(gpuDormant||(gpu.HasValue&&gpu.Value<50))&&load.HasValue&&load.Value<15)return "possible_oem_stop";
            return "zero_unconfirmed";
        }
        void ObserveRpmDiagnostic(SensorBatch batch,int mask,bool fresh,int? cpu,int? gpu,double now){
            double usage;bool known=Double.TryParse(LogNumber(batch.CpuUsage),NumberStyles.Float,CultureInfo.InvariantCulture,out usage);
            int c=Rpm(batch.Values[3]),g=Rpm(batch.Values[4]);
            string kind=RpmDiagnostic(c,g,mask,fresh,cpu,gpu,batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1),batch.GpuDormant,known?(double?)usage:null);
            if(kind!=lastRpmDiagnostic){
                if(rpmDiagnosticCount>0&&lastRpmDiagnostic!="normal")DiagnosticLog.Write("RPM_DIAG_END",lastRpmDiagnostic+";"+rpmDiagnosticCount+";"+LogNum(now-rpmDiagnosticStart));
                lastRpmDiagnostic=kind;rpmDiagnosticStart=now;rpmDiagnosticCount=0;
                if(kind!="normal")DiagnosticLog.Write("RPM_DIAG",kind+";"+c+";"+g+";"+mask+";"+(cpu.HasValue?cpu.Value.ToString(CultureInfo.InvariantCulture):"?")+";"+(gpu.HasValue?gpu.Value.ToString(CultureInfo.InvariantCulture):"?")+";"+LogNumber(batch.CpuUsage));
            }
            rpmDiagnosticCount++;
        }
        void LogBatch(SensorBatch batch,double durationMs) {
            double now=SmartNow,sample=(double)batch.TemperatureTick/System.Diagnostics.Stopwatch.Frequency;
            bool fresh=sample>0&&now>=sample&&now-sample<=SmartFanPolicy.FreshSeconds;
            int? cpu=ReadTemperatureValue(batch.Values[0]),gpu=ReadTemperatureValue(batch.Values[1]);
            // Normal D0/D3/source transitions are represented by fields on every SAMPLE.
            string source=IndependentTemperatures.CpuStatus+" | AcerErro="+batch.AcerError;
            if(!batch.GpuIndependent&&!batch.GpuDormant)source+=" | GPU="+batch.GpuSource;
            if(source!=lastSensorStatus){lastSensorStatus=source;DiagnosticLog.Write("SENSOR_STATE",source);}
            int errorMask=DiagnosticLog.SensorErrorMask(batch.AcerError,batch.RawSensors);
            ObserveRpmDiagnostic(batch,errorMask,fresh,cpu,gpu,now);
            ObserveGpuAvailability(batch,gpu,now);
            string[] fields={OnAc?"1":"0",LogNumber(lblCharge.Text),LogNumber(lblLimit.Text),LogNumber(lblChargeWatts.Text),
                LogNum(actualIntervalMs),LogNum(durationMs),LogNumber(batch.Values[0]),LogNumber(batch.Values[1]),LogNumber(batch.Values[2]),
                LogNumber(batch.Values[3]),LogNumber(batch.Values[4]),batch.ObservedMode==null?"?":DiagnosticLog.Raw(batch.ObservedMode.Raw),SmartActive?"1":"0",
                sample>0?LogNum(now-sample):"?",batch.GpuTemperatureTick>0?LogNum(Math.Max(0,now-(double)batch.GpuTemperatureTick/System.Diagnostics.Stopwatch.Frequency)):"?",
                LogNumber(batch.CpuUsage),batch.GpuPower.ToString(CultureInfo.InvariantCulture),batch.GpuIndependent?"1":"0",batch.GpuDormant?"1":"0",
                ProgressiveFanCurve.CpuTarget(cpu,gpu,batch.GpuIndependent,batch.GpuDormant,fresh).ToString(CultureInfo.InvariantCulture),
                ProgressiveFanCurve.GpuTarget(gpu,cpu,batch.GpuIndependent,batch.GpuDormant,fresh).ToString(CultureInfo.InvariantCulture),
                SmartActive&&smartCustomOwned?smartPolicy.Cpu+"/"+smartPolicy.Gpu:"-",
                (batch.CpuPercent.HasValue?batch.CpuPercent.ToString():"?")+"/"+(batch.GpuPercent.HasValue?batch.GpuPercent.ToString():"?"),
                sample>0?LogNum(sample):"?",LogNum(batch.CpuReadMs),LogNum(batch.GpuReadMs),GpuSourceCode(batch),errorMask.ToString(CultureInfo.InvariantCulture)};
            DiagnosticLog.Write("SAMPLE",String.Join(";",fields));
            if(prefs!=null&&prefs.monitoring.detailedLog)
                DiagnosticLog.Write("SAMPLE_DETAIL","IntelFonte="+IndependentTemperatures.CpuStatus+" | GPUFonte="+batch.GpuSource+" | raw="+String.Join("/",batch.RawSensors)+" | estado="+(SmartActive?smartStatus:"inativo")+" | bateria="+lblCharging.Text+" "+lblChargeWatts.Text+" | intervalo pedido="+monitorTimer.Interval+"ms");
            // Keep every error occurrence in err_mask; only repeat diagnostic text when needed.
            bool expectedD3=errorMask==2&&batch.GpuPower==3&&batch.GpuDormant&&!gpu.HasValue;
            string error=(expectedD3?"D3:":"")+DiagnosticLog.SensorErrorSignature(batch.AcerError,batch.RawSensors);
            bool detailed=prefs!=null&&prefs.monitoring.detailedLog;
            if(error!=lastSensorError||(errorMask!=0&&(detailed||(!expectedD3&&(lastSensorErrorLog<0||now-lastSensorErrorLog>=60))))){
                if(errorMask!=0)DiagnosticLog.Write(errorMask==2&&batch.GpuPower==3&&!gpu.HasValue?(batch.GpuDormant?"GPU_D3_NO_TEMP":"GPU_D3_UNQUALIFIED"):"SENSOR_ERROR",error+(detailed?" | raw="+String.Join("/",batch.RawSensors):""));
                else DiagnosticLog.Write("SENSOR_RECOVERY","0");
                lastSensorError=error;lastSensorErrorLog=now;
            }
        }
        readonly System.Windows.Forms.Timer smartWatchdog=new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer fanPowerTimer=new System.Windows.Forms.Timer();
        static double SmartNow { get { return (double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency; } }
        bool SmartActive { get { return smartPolicy!=null; } }
        static bool OnAc { get { return SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online; } }
        ContextMenuStrip themeMenu;
        readonly ToolStripMenuItem[] themeChoices=new ToolStripMenuItem[3];
        readonly System.Windows.Forms.Timer themeTimer=new System.Windows.Forms.Timer();
        ThemePreference themePreference=ThemePreference.Dark;
        bool busy, sensorBusy, pollInFlight, userActionPending, monitorEnabled, exitRequested, startupTriggered, startupRunning;
        int sensorFailures;

        Label MakeLabel(string text, float size, bool bold, ContentAlignment align) {
            return new Label {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = align,
                ForeColor = textMain,
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
                AutoEllipsis = false,
                Margin = new Padding(0)
            };
        }
        Panel Card() {
            return new RoundedPanel { Dock = DockStyle.Fill, BackColor = surface, Padding = new Padding(12), Margin = new Padding(0, 0, 0, 14) };
        }
        TableLayoutPanel Grid(int cols, int rows) {
            var t = new BufferedTable { Dock = DockStyle.Fill, ColumnCount = cols, RowCount = rows, Margin = new Padding(0), Padding = new Padding(0), BackColor = Color.Transparent };
            for(int i = 0; i < cols; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            for(int i = 0; i < rows; i++) t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            return t;
        }
        TableLayoutPanel SwitchRow(string caption, WindowsSwitch control, EventHandler action) {
            var row = new BufferedTable { Dock=DockStyle.Fill, ColumnCount=2, RowCount=1, Margin=new Padding(0), Padding=new Padding(0,2,0,2), BackColor=surface };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,124));
            row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var label=control.Compact?FluentLabel(caption,ContentAlignment.MiddleLeft):MakeLabel(caption,10,true,ContentAlignment.MiddleLeft);
            control.Dock=DockStyle.Fill; control.Margin=new Padding(0); control.BackColor=surface; control.ForeColor=textMain;
            control.Font=new Font(NitroTheme.Ui,9); control.AccessibleName=caption;
            control.Click += action;
            row.Controls.Add(label,0,0); row.Controls.Add(control,1,0);
            return row;
        }
        TableLayoutPanel Rows(params int[] heights) {
            var t=new BufferedTable{Dock=DockStyle.Fill,ColumnCount=1,RowCount=heights.Length,Margin=new Padding(0),BackColor=Color.Transparent};
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in heights)t.RowStyles.Add(h<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));return t;
        }
    }
}
