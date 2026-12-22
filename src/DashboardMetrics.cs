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
    // Presentation telemetry only. No Acer/NVML calls, no thermal policy dependency.
    sealed class DashboardRate {
        string identity;
        long received,sent;
        double tick;
        public void Reset(){identity=null;}
        public bool Observe(string id,long rx,long tx,double now,out double down,out double up){
            down=up=0;
            if(String.IsNullOrEmpty(id)||rx<0||tx<0||Double.IsNaN(now)||Double.IsInfinity(now)){Reset();return false;}
            double dt=now-tick;
            bool valid=identity==id&&dt>0&&dt<=10&&rx>=received&&tx>=sent;
            if(valid){down=(rx-received)*8.0/dt/1000000.0;up=(tx-sent)*8.0/dt/1000000.0;}
            identity=id;received=rx;sent=tx;tick=now;
            return valid;
        }
    }
    // Avoid switching the graph identity on a single zero utilization sample.
    sealed class DashboardGpuSelection {
        double firstZero=-1,lastTick=-1;
        public void Reset(){firstZero=lastTick=-1;}
        public bool UseIntel(int power,double? load,double tick){
            if(power==3){Reset();return true;}
            if(power!=0||!load.HasValue||load.Value!=0||tick<=0){Reset();return false;}
            if(firstZero<0||tick<lastTick||tick-lastTick>7){firstZero=tick;lastTick=tick;return false;}
            if(tick>lastTick)lastTick=tick;
            return lastTick-firstZero>=1;
        }
    }
    sealed class DashboardReading {
        public double? Used,Total,Down,Up,IntelLoad;
        public string Network="Rede",NetworkId,NetworkDetail,CpuName,NvidiaName,IntelName;
        public double Tick;
        public bool? NetworkConnected;
    }
    sealed class DashboardSampler {
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus {
            public uint Length,Load;
            public ulong TotalPhys,AvailPhys,TotalPageFile,AvailPageFile,TotalVirtual,AvailVirtual,AvailExtendedVirtual;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        [return:MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus value);
        [DllImport("iphlpapi.dll")]
        static extern uint GetBestInterfaceEx([In] byte[] destination,out uint index);
        static readonly byte[] V4=Address("1.1.1.1"),V6=Address("2606:4700:4700::1111");
        readonly DashboardRate rate=new DashboardRate();
        static byte[] Address(string s){
            var address=new System.Net.IPEndPoint(System.Net.IPAddress.Parse(s),0).Serialize();
            var bytes=new byte[address.Size];for(int i=0;i<bytes.Length;i++)bytes[i]=address[i];return bytes;
        }
        static bool Best(byte[] address,out uint index){return GetBestInterfaceEx(address,out index)==0&&index>0;}
        static string CpuName(){
            try{return Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null) as string;}
            catch(Exception){return null;}
        }
        readonly string cpuName=CpuName();
        string intelPrefix;
        double nextIntelDiscovery;
        double? ReadIntel(){
            try{
                if(intelPrefix==null&&Now()>=nextIntelDiscovery){nextIntelDiscovery=Now()+60;intelPrefix=WindowsGpuTemperature.IntelEnginePrefix();}
                if(intelPrefix==null)return null;
                var engines=new System.Collections.Generic.Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
                using(var search=new ManagementObjectSearcher(@"root\CIMV2","SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine")){
                    search.Options.Timeout=TimeSpan.FromSeconds(2);
                    using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                        string name=Convert.ToString(row["Name"],CultureInfo.InvariantCulture);
                        int at=name.IndexOf(intelPrefix,StringComparison.OrdinalIgnoreCase);
                        if(at<0||row["UtilizationPercentage"]==null)continue;
                        string key=name.Substring(at);int type=key.IndexOf("_engtype_",StringComparison.OrdinalIgnoreCase);if(type<0)continue;key=key.Substring(0,type);
                        double value=Convert.ToDouble(row["UtilizationPercentage"],CultureInfo.InvariantCulture);if(value<0||value>100)continue;
                        double previous;engines.TryGetValue(key,out previous);engines[key]=previous+value;
                    }
                }
                return engines.Count==0?(double?)null:Math.Min(100,engines.Values.Max());
            }catch(Exception){return null;}
        }
        public DashboardReading Read(bool intelFallback){
            var result=new DashboardReading{CpuName=cpuName,NvidiaName=GpuPowerState.NvidiaName,IntelName=GpuPowerState.IntelName};
            if(intelFallback)result.IntelLoad=ReadIntel();
            try{
                var m=new MemoryStatus();m.Length=(uint)Marshal.SizeOf(typeof(MemoryStatus));
                if(GlobalMemoryStatusEx(ref m)&&m.TotalPhys>0&&m.AvailPhys<=m.TotalPhys){
                    result.Total=m.TotalPhys/1073741824.0;result.Used=(m.TotalPhys-m.AvailPhys)/1073741824.0;
                }
            }catch(Exception){/* optional, no impact on thermal acquisition */}
            try{
                uint index;bool ipv4=Best(V4,out index);
                if(!ipv4&&!Best(V6,out index)){rate.Reset();result.NetworkConnected=false;result.Tick=Now();return result;}
                foreach(var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
                    if(nic.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up||nic.NetworkInterfaceType==System.Net.NetworkInformation.NetworkInterfaceType.Loopback)continue;
                    int idx;
                    try{
                        var p=nic.GetIPProperties();
                        idx=ipv4?p.GetIPv4Properties().Index:p.GetIPv6Properties().Index;
                    }catch(Exception){continue;}
                    if((uint)idx!=index)continue;
                    result.NetworkId=nic.Id;result.NetworkConnected=true;
                    var kind=nic.NetworkInterfaceType;
                    result.Network=kind==System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211?"Rede · Wi-Fi":
                        kind==System.Net.NetworkInformation.NetworkInterfaceType.Ethernet||kind==System.Net.NetworkInformation.NetworkInterfaceType.GigabitEthernet||kind==System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetFx||kind==System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetT?"Rede · Ethernet":
                        kind==System.Net.NetworkInformation.NetworkInterfaceType.Tunnel||kind==System.Net.NetworkInformation.NetworkInterfaceType.Ppp?"Rede · VPN":"Rede";
                    result.NetworkDetail=nic.Name+" · rota "+(ipv4?"IPv4":"IPv6")+" · tráfego total da interface (inclui rede local)";
                    var stats=nic.GetIPStatistics();
                    result.Tick=Now();
                    double down,up;
                    if(rate.Observe(nic.Id,stats.BytesReceived,stats.BytesSent,result.Tick,out down,out up)){result.Down=down;result.Up=up;}
                    return result;
                }
                rate.Reset();
            }catch(Exception){rate.Reset();result.Down=result.Up=null;}
            result.Tick=Now();return result;
        }
        internal static double Now(){return (double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;}
        internal static double? Percent(string value){
            double number;
            return value!=null&&Double.TryParse(value.TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out number)&&number>=0&&number<=100?(double?)number:null;
        }
        internal static double? GpuPercent(int power,bool independent,double? load){
            return power==0&&independent&&load.HasValue&&load.Value>=0&&load.Value<=100?load:null;
        }
    }
    sealed class MetricHistory {
        // 60 seconds at the fastest qualified 250 ms cadence (241 samples), with margin.
        internal const int Capacity=256;
        readonly double[] ticks=new double[Capacity];
        readonly double?[] a=new double?[Capacity],b=new double?[Capacity];
        int head,count;
        public int Count{get{return count;}}
        int Slot(int i){return (head-count+i+Capacity)%Capacity;}
        public double Time(int i){return ticks[Slot(i)];}
        public double? Value(int i,bool second){return second?b[Slot(i)]:a[Slot(i)];}
        public void Clear(){head=count=0;}
        public void Add(double tick,double? x,double? y){
            if(Double.IsNaN(tick)||Double.IsInfinity(tick)||(count>0&&tick<=Time(count-1)))return;
            ticks[head]=tick;a[head]=x;b[head]=y;head=(head+1)%Capacity;if(count<Capacity)count++;
            while(count>0&&tick-Time(0)>60)count--;
        }
        public double Max(double end){double max=1;for(int i=0;i<count;i++)if(end-Time(i)<=60){max=Math.Max(max,Math.Max(Value(i,false)??0,Value(i,true)??0));}return max;}
    }
    // Presentation only: fixed comparable scales are expanded when a valid sample exceeds them.
    sealed class MetricTile : Control {
        readonly int kind;
        readonly SensorHistory thermal;
        readonly MetricHistory history=new MetricHistory();
        readonly Font caption=FluentFonts.Create("Title",18);
        readonly Font section=FluentFonts.Create("Label",15);
        readonly Font number=FluentFonts.Create("Title",24);
        readonly Font rpmFont=FluentFonts.Create("Title",18);
        readonly Font small=FluentFonts.Create("Label",13);
        readonly Font legendFont=FluentFonts.Create("Body",11);
        readonly Font mono=FluentFonts.Create("Number",11);
        readonly Font barValue=FluentFonts.Create("NumberStrong",13);
        readonly Font netValue=FluentFonts.Create("NumberStrong",11);
        double? first,second; double lastGpuTick;
        bool intel,thermalActive=true;
        bool? networkConnected;
        string title,detail="",networkId,hardwareName;
        public MetricTile(int k,SensorHistory sensorHistory){
            kind=k;thermal=sensorHistory;title=k==0?"CPU":k==1?"GPU":k==2?"Memória RAM":"Rede";
            AccessibleName=title;Dock=DockStyle.Fill;BackColor=NitroTheme.Surface;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        }
        public void SetHardwareName(string name){
            if(!String.IsNullOrWhiteSpace(name)&&hardwareName!=name.Trim()){
                hardwareName=name.Trim();RefreshValue();
            }
        }
        public void RefreshThermal(bool active){thermalActive=active;RefreshValue();}
        public void Usage(double? value,double tick,string status){
            first=value;detail=value.HasValue?"Utilização total":status;
            if(kind==0||!value.HasValue||tick!=lastGpuTick){history.Add(tick,value,null);lastGpuTick=tick;}
            RefreshValue();
        }
        public void PrepareIntel(string status){
            if(!intel){intel=true;hardwareName=null;first=null;history.Clear();lastGpuTick=0;detail=status;RefreshValue();}
        }
        public void Gpu(double? value,double tick,string status,bool isIntel){
            if(intel!=isIntel){intel=isIntel;hardwareName=null;history.Clear();lastGpuTick=0;}
            Usage(value,tick,status);
            if(intel){detail=value.HasValue?"Intel integrada · utilização":status;RefreshValue();}
        }
        public void Ram(double? used,double? total){
            first=used;second=total;history.Add(DashboardSampler.Now(),RamPercent(used,total),null);RefreshValue();
        }
        public void Network(DashboardReading reading){
            if(networkId!=reading.NetworkId){history.Clear();networkId=reading.NetworkId;}
            title=reading.Network;detail=reading.NetworkDetail;networkConnected=reading.NetworkConnected;first=reading.Down;second=reading.Up;
            history.Add(reading.Tick>0?reading.Tick:DashboardSampler.Now(),first,second);RefreshValue();
        }
        public void ClearValue(){first=second=null;detail="";history.Clear();lastGpuTick=0;networkId=null;networkConnected=null;if(kind==3)title="Rede";RefreshValue();}
        internal static double? RamPercent(double? used,double? total){
            return used.HasValue&&total.HasValue&&total.Value>0&&used.Value>=0&&used.Value<=total.Value?(double?)(100*used.Value/total.Value):null;
        }
        internal static double FanScale(int k,int? observed){return Math.Max(k==0?3000:2000,Math.Ceiling(Math.Max(0,observed??0)/1000.0)*1000);}
        internal static double Ratio(double value,double max){return Math.Max(0,Math.Min(1,value/max));}
        string F(double? v,string fmt){return v.HasValue?v.Value.ToString(fmt,CultureInfo.GetCultureInfo("pt-BR")):"—";}
        int? Current(int series){return thermalActive?thermal.Current(series):null;}
        string DeviceName(){return hardwareName??(kind==0?"Hardware não identificado":intel?"Intel integrada":"GPU dedicada");}
        internal static string UsageLabel(int kind,bool intel){return kind==0?"Uso da CPU":intel?"Uso da GPU (Intel)":"Uso da GPU";}
        internal static string TemperatureLegend(int kind,bool intel){return kind==1&&intel?"Temperatura NVIDIA":"Temperatura";}
        string Percent(double? p){return p.HasValue?F(p,"0")+"%":"—";}
        void RefreshValue(){
            AccessibleName=title;
            AccessibleDescription=kind==3?F(first,"0.0")+" Mbps download; "+F(second,"0.0")+" Mbps upload; "+detail:
                kind==2?F(first,"0.0")+" / "+F(second,"0.0")+" GB":
                DeviceName()+"; "+Percent(first)+"; "+NitroTheme.Value(Current(kind),kind)+"; "+NitroTheme.Value(Current(kind+3),kind+3)+"; "+detail+(kind==0?"; Intel ESIF (CPU Package não confirmado)":intel?"; temperatura e RPM da GPU dedicada":"");
            if(Visible)Invalidate();
        }
        protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(Visible)Invalidate();}
        static void TextAt(Graphics g,string value,Font font,Color color,RectangleF rect,StringAlignment alignment=StringAlignment.Near){
            FluentText.Draw(g,value,font,color,rect,alignment);
        }
        static void Card(Graphics g,RectangleF r,Color fill,float radius){
            if(r.Width<2||r.Height<2)return;
            using(var path=RoundedGeometry.Path(new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1,r.Height-1),radius))
            using(var b=new SolidBrush(fill))using(var p=new Pen(NitroTheme.Edge)){g.FillPath(b,path);g.DrawPath(p,path);}
        }
        static void Ring(Graphics g,RectangleF r,double? value,double max,Color color){
            // Same 9:96 stroke/diameter ratio as the Stitch SVG. Explicit round
            // endpoints avoid the flat GDI+ DrawArc caps on some drivers.
            float weight=r.Width*9f/96f;
            using(var pen=new Pen(NitroTheme.Edge,weight))g.DrawEllipse(pen,r);
            if(!value.HasValue||value.Value<=0)return;
            float sweep=(float)(360*Ratio(value.Value,max));
            using(var pen=new Pen(color,weight))using(var brush=new SolidBrush(color)){
                if(sweep>=359.99f){g.DrawEllipse(pen,r);return;}
                g.DrawArc(pen,r,-90,sweep);
                double ang=(sweep-90)*Math.PI/180;
                float cx=r.X+r.Width/2,cy=r.Y+r.Height/2,half=weight/2;
                g.FillEllipse(brush,cx-half,r.Y-half,weight,weight);
                g.FillEllipse(brush,cx+(float)Math.Cos(ang)*r.Width/2-half,cy+(float)Math.Sin(ang)*r.Height/2-half,weight,weight);
            }
        }
        internal static void HorizontalBar(Graphics g,RectangleF r,double? value,Color color,Font font){
            Card(g,r,NitroTheme.Tile,8);
            if(value.HasValue){
                float fill=(float)Ratio(value.Value,100)*r.Width;
                if(fill>1){GraphicsState state=g.Save();using(var path=RoundedGeometry.Path(r,8))g.SetClip(path);using(var b=new SolidBrush(color))g.FillRectangle(b,r.X,r.Y,fill,r.Height);g.Restore(state);}
                string text=value.Value.ToString("0",CultureInfo.InvariantCulture)+"%";
                bool inside=fill>=FluentText.Measure(g,text,font)+14;
                TextAt(g,text,font,inside?Color.White:NitroTheme.Text,new RectangleF(r.X+4,r.Y,Math.Max(1,(inside?fill:r.Width)-12),r.Height),StringAlignment.Far);
            }else TextAt(g,"—",font,NitroTheme.Muted,r,StringAlignment.Center);
        }
        void Legend(Graphics g,float x,float y,string label,Color color,float width){
            using(var brush=new SolidBrush(color))g.FillEllipse(brush,x,y+5,10,10);
            TextAt(g,label,legendFont,NitroTheme.Muted,new RectangleF(x+15,y,width-15,20));
        }
        void CombinedLegend(Graphics g,float w,float y,Color blue,Color orange,Color teal){
            string[] labels={"Uso (%)",TemperatureLegend(kind,intel),"Ventoinha (RPM)"};
            Color[] colors={blue,orange,teal};
            float[] widths=new float[3];float total=0;
            for(int i=0;i<3;i++){widths[i]=FluentText.Measure(g,labels[i],legendFont)+17;total+=widths[i];}
            const float gap=12;float x=Math.Max(12,(w-total-2*gap)/2);
            for(int i=0;i<3;i++){Legend(g,x,y,labels[i],colors[i],widths[i]);x+=widths[i]+gap;}
        }
        void GridLines(Graphics g,RectangleF r,double max,bool time){
            using(var pen=new Pen(NitroTheme.Edge)){pen.DashStyle=DashStyle.Dash;for(int i=0;i<3;i++){
                float y=r.Top+i*r.Height/2;g.DrawLine(pen,r.Left,y,r.Right,y);
                TextAt(g,F(max*(2-i)/2,"0.#"),mono,NitroTheme.Muted,new RectangleF(r.Left-37,y-8,32,16),StringAlignment.Far);
            }}
            if(time){TextAt(g,"-60 s",mono,NitroTheme.Muted,new RectangleF(r.Left,r.Bottom+2,65,16));TextAt(g,"0 s",mono,NitroTheme.Muted,new RectangleF(r.Right-55,r.Bottom+2,55,16),StringAlignment.Far);}
        }
        void Plot(Graphics g,RectangleF r,double end,double max,int count,Func<int,double> time,Func<int,double?> value,Func<int,bool> connect,Color color,bool dash,bool fill){
            if(r.Width<4||r.Height<4)return;
            GraphicsState state=g.Save();g.SetClip(r);
            try{
                using(var pen=new Pen(color,1.8f))using(var brush=new SolidBrush(color))using(var area=new LinearGradientBrush(r,Color.FromArgb(kind==2?20:36,color),Color.FromArgb(0,color),LinearGradientMode.Vertical)){
                    if(dash)pen.DashStyle=DashStyle.Dash;
                    PointF prev=PointF.Empty;bool had=false;
                    for(int i=0;i<count;i++){
                        double tick=time(i);double? v=value(i);
                        if(!v.HasValue||tick<end-60||tick>end){had=false;continue;}
                        var next=new PointF(r.Left+(float)((tick-end+60)/60)*r.Width,r.Bottom-(float)Ratio(v.Value,max)*r.Height);
                        if(had&&connect(i)){
                            if(fill)g.FillPolygon(area,new[]{prev,next,new PointF(next.X,r.Bottom),new PointF(prev.X,r.Bottom)});
                            g.DrawLine(pen,prev,next);
                        }else g.FillEllipse(brush,next.X-1,next.Y-1,2,2);
                        had=true;prev=next;
                    }
                }
            }finally{g.Restore(state);}
        }
        void MetricPlot(Graphics g,RectangleF r,double now,double max,bool secondSeries,Color color,bool dash,bool fill){
            Plot(g,r,now,max,history.Count,history.Time,i=>history.Value(i,secondSeries),i=>i>0&&history.Time(i)-history.Time(i-1)<=6,color,dash,fill);
        }
        void ThermalPlot(Graphics g,RectangleF r,double now,int series,double max,Color color,bool dash){
            Plot(g,r,now,max,thermal.Count,thermal.Time,i=>thermal.Get(i,series),thermal.CanConnect,color,dash,false);
        }
        void Processor(Graphics g,float w,float h){
            Color main=NitroTheme.Text,muted=NitroTheme.Muted,blue=NitroTheme.Primary,orange=NitroTheme.OrangeLight,teal=NitroTheme.Fan;
            Glyphs.Draw(g,kind==0?"cpu":"gpu",teal,12,14,20);
            TextAt(g,title,caption,main,new RectangleF(40,8,48,32));
            TextAt(g,"•  "+DeviceName()+(kind==1&&intel?" · temp. NVIDIA":""),mono,muted,new RectangleF(90,8,w-102,32));
            using(var pen=new Pen(NitroTheme.Edge,1))g.DrawLine(pen,12,44,w-12,44);
            float gap=8,cw=(w-24-2*gap)/3,top=56,boxH=Math.Min(152,Math.Max(115,h*.46f));
            float[] x={12,12+cw+gap,12+2*(cw+gap)};
            for(int i=0;i<3;i++)Card(g,new RectangleF(x[i],top,cw,boxH),NitroTheme.Panel,8);
            float gaugeHeight=boxH-35;
            float bw=Math.Min(56,cw*.40f),bh=Math.Min(96,gaugeHeight-8),bx=x[0]+Math.Max(8,(cw-bw-54)/2),by=top+(gaugeHeight-bh)/2;
            Card(g,new RectangleF(bx,by,bw,bh),NitroTheme.Tile,8);
            if(first.HasValue){
                float f=(float)Ratio(first.Value,100)*(bh-2);
                if(f>0){
                    var state=g.Save();
                    using(var clip=RoundedGeometry.Path(new RectangleF(bx+1,by+1,bw-2,bh-2),7))g.SetClip(clip);
                    using(var shape=RoundedGeometry.Path(new RectangleF(bx+1,by+bh-1-f,bw-2,f+6),6))
                    using(var brush=new SolidBrush(blue))g.FillPath(brush,shape);
                    g.Restore(state);
                }
            }
            using(var pen=new Pen(NitroTheme.Edge)){pen.DashStyle=DashStyle.Dash;g.DrawLine(pen,bx,by+bh/2,bx+bw,by+bh/2);}
            TextAt(g,Percent(first),cw<139?rpmFont:number,main,new RectangleF(bx+bw+4,top,Math.Max(1,x[0]+cw-bx-bw-5),gaugeHeight),StringAlignment.Center);
            TextAt(g,UsageLabel(kind,intel),small,main,new RectangleF(x[0],top+gaugeHeight,cw,28),StringAlignment.Center);
            int? lo,hi,fanLo,fanHi;double? avg;
            thermal.Stats(kind,out lo,out hi,out avg);thermal.Stats(kind+3,out fanLo,out fanHi,out avg);
            double maxFan=FanScale(kind,fanHi);
            int? temp=Current(kind),rpm=Current(kind+3);
            // Intel ESIF is not a confirmed CPU Package; fallback GPU usage is Intel, while the
            // thermal channels remain tied to the original dedicated GPU/physical fan.
            string minmax=lo.HasValue&&thermalActive?"Mín "+lo.Value+" °C | Máx "+hi.Value+" °C":"Mín — | Máx —";
            float dia=Math.Min(96,Math.Min(cw-22,gaugeHeight-17));
            if(dia>16)for(int i=1;i<=2;i++){
                var ring=new RectangleF(x[i]+(cw-dia)/2,top+(gaugeHeight-dia)/2,dia,dia);
                Ring(g,ring,i==1?(double?)temp:rpm,i==1?100:maxFan,i==1?orange:teal);
                if(i==1)TextAt(g,temp.HasValue?F(temp,"0")+" °C":"—",dia<90?rpmFont:number,main,ring,StringAlignment.Center);
                else{
                    TextAt(g,rpm.HasValue?F(rpm,"N0"):"—",rpmFont,main,new RectangleF(ring.X,ring.Y+ring.Height/2-18,ring.Width,24),StringAlignment.Center);
                    TextAt(g,"RPM",mono,muted,new RectangleF(ring.X,ring.Y+ring.Height/2+6,ring.Width,16),StringAlignment.Center);
                }
            }
            if(cw>=145)TextAt(g,minmax,mono,muted,new RectangleF(x[1]+1,top+gaugeHeight,cw-2,28),StringAlignment.Center);
            else{
                TextAt(g,"Mín "+(lo.HasValue&&thermalActive?lo.Value+" °C":"—"),mono,muted,new RectangleF(x[1],top+gaugeHeight,cw,14),StringAlignment.Center);
                TextAt(g,"Máx "+(hi.HasValue&&thermalActive?hi.Value+" °C":"—"),mono,muted,new RectangleF(x[1],top+gaugeHeight+14,cw,14),StringAlignment.Center);
            }
            TextAt(g,"0–"+F(maxFan,"0")+" RPM",mono,muted,new RectangleF(x[2],top+gaugeHeight,cw,28),StringAlignment.Center);
            float ly=top+boxH+4,cy=ly+23,ch=h-cy-12;
            CombinedLegend(g,w,ly,blue,orange,teal);
            Card(g,new RectangleF(12,cy,w-24,ch),NitroTheme.Panel,8);
            var plot=new RectangleF(51,cy+12,w-76,Math.Max(4,ch-23));GridLines(g,plot,100,false);
            double now=DashboardSampler.Now();
            MetricPlot(g,plot,now,100,false,blue,false,true);
            ThermalPlot(g,plot,now,kind,100,orange,false);
            ThermalPlot(g,plot,now,kind+3,maxFan,teal,true);
        }
        void Secondary(Graphics g,float w,float h){
            Color blue=NitroTheme.Primary,orange=NitroTheme.Orange,muted=NitroTheme.Muted;
            Glyphs.Draw(g,kind==2?"ram":"network",kind==2?blue:NitroTheme.Fan,12,14,20);
            TextAt(g,title,section,NitroTheme.Text,new RectangleF(39,8,w*.58f-30,32));
            TextAt(g,kind==2?F(first,"0.0")+" / "+F(second,"0.0")+" GB":networkConnected==true?"Conectado":networkConnected==false?"Desconectado":"—",mono,kind==2?muted:NitroTheme.Fan,new RectangleF(w*.58f,8,w*.42f-12,32),StringAlignment.Far);
            if(kind==2)HorizontalBar(g,new RectangleF(12,48,w-24,40),RamPercent(first,second),blue,barValue);
            else{
                bool sideBySide=(w-32)/2>=145;
                float bw=sideBySide?(w-32)/2:w-24;
                for(int i=0;i<2;i++){
                    float x=sideBySide?12+i*(bw+8):12,y=sideBySide?48:47+i*23,bh=sideBySide?40:21;
                    Color c=i==0?blue:orange;double? value=i==0?first:second;
                    Card(g,new RectangleF(x,y,bw,bh),NitroTheme.Panel,8);
                    string label=i==0?"Download":"Upload",speed=(i==0?"↓ ":"↑ ")+F(value,"0.0")+" Mbps";
                    using(var brush=new SolidBrush(c))g.FillEllipse(brush,x+6,y+(bh-6)/2,6,6);
                    float labelW=FluentText.Measure(g,label,legendFont)+2;
                    TextAt(g,label,legendFont,muted,new RectangleF(x+15,y,labelW,bh));
                    float valueX=x+15+labelW,valueW=Math.Max(1,x+bw-6-valueX);
                    TextAt(g,speed,netValue,c,new RectangleF(valueX,y,valueW,bh),StringAlignment.Far);
                }
            }
            Card(g,new RectangleF(12,98,w-24,h-110),NitroTheme.Panel,8);
            var plot=new RectangleF(50,110,w-72,Math.Max(4,h-132));double now=DashboardSampler.Now(),max=kind==2?100:Math.Max(100,Math.Ceiling(history.Max(now)/100)*100);
            GridLines(g,plot,max,false);MetricPlot(g,plot,now,max,false,blue,false,true);
            if(kind==3)MetricPlot(g,plot,now,max,true,orange,true,false);
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;float sc=g.DpiX/96f,w=Width/sc,h=Height/sc;if(w<100||h<105)return;
            g.ScaleTransform(sc,sc);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.Clear(NitroTheme.Background);
            Card(g,new RectangleF(0,0,w,h),NitroTheme.Surface,12);
            if(kind<2)Processor(g,w,h);else Secondary(g,w,h);
        }
        protected override void Dispose(bool disposing){if(disposing){caption.Dispose();section.Dispose();number.Dispose();rpmFont.Dispose();small.Dispose();legendFont.Dispose();mono.Dispose();netValue.Dispose();barValue.Dispose();}base.Dispose(disposing);}
    }

}
