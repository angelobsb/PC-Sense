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
    // In-memory presentation history, independent of WMI and polling intervals.
    // A common monotonic timestamp aligns all series. Invalid values are gaps, never zeros.
    sealed class SensorHistory {
        const int Capacity=4096; // Bounded history; capacity retained for compatibility.
        public const double Window=60;
        readonly double[] time=new double[Capacity];
        readonly double[] gapLimit=new double[Capacity];
        readonly bool[] breakBefore=new bool[Capacity];
        bool breakNext;
        readonly int?[,] samples=new int?[Capacity,5];
        int head,count;
        public double End { get { return count==0?0:Time(count-1); } }
        public int Count { get { return count; } }
        int Slot(int i) { return (head-count+i+Capacity)%Capacity; }
        public double Time(int i) { return time[Slot(i)]; }
        public int? Get(int i,int series) { return samples[Slot(i),series]; }
        public int? Current(int series) { return count==0?(int?)null:Get(count-1,series); }
        // Collection is serialized with WMI writes and their confirmations (up to several seconds).
        // Connect actual adjacent samples across brief scheduling delays only.
        public bool CanConnect(int i) {
            if(i<=0 || i>=count)return false;
            int currentSlot=Slot(i);
            if(breakBefore[currentSlot])return false;
            int previousSlot=Slot(i-1);
            double elapsed=time[currentSlot]-time[previousSlot];
            return elapsed>=0 && elapsed<=Math.Max(gapLimit[previousSlot],gapLimit[currentSlot]);
        }
        public void MarkDiscontinuity(){breakNext=true;}
        public void Add(string[] values, double expectedDelay) {
            double now=(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;
            time[head]=now;
            gapLimit[head]=Math.Max(6.0,expectedDelay+4.0);
            breakBefore[head]=breakNext;
            breakNext=false;
            for(int i=0;i<5;i++) {
                int n; string v=values[i]; string suffix=i<3?" °C":" RPM";
                samples[head,i]=v!=null && v.EndsWith(suffix,StringComparison.Ordinal) && Int32.TryParse(v.Substring(0,v.Length-suffix.Length),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?(int?)n:null;
            }
            head=(head+1)%Capacity; if(count<Capacity) count++;
            while(count>0 && End-Time(0)>Window) count--;
        }
        public void Stats(int series,out int? min,out int? max,out double? avg) {
            min=null;max=null;avg=null;
            long sum=0;
            int validCount=0;
            for(int i=0;i<count;i++) {
                int? value=Get(i,series);
                if(!value.HasValue) continue;
                int sample=value.Value;
                min=!min.HasValue?sample:Math.Min(min.Value,sample);
                max=!max.HasValue?sample:Math.Max(max.Value,sample);
                sum+=sample;
                validCount++;
            }
            if(validCount>0) avg=(double)sum/validCount;
        }
    }
    // One small GDI+ surface per sensor; only visible surfaces are invalidated.
    sealed class SensorTile : Control {
        readonly SensorHistory history; readonly int series;
        readonly Font caption=new Font(NitroTheme.Ui,12,FontStyle.Bold,GraphicsUnit.Pixel), small=new Font(NitroTheme.Ui,11,FontStyle.Regular,GraphicsUnit.Pixel), number=new Font(NitroTheme.Mono,32,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font compactNumber=new Font(NitroTheme.Mono,23,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly StringFormat right=new StringFormat{Alignment=StringAlignment.Far,LineAlignment=StringAlignment.Center};
        public SensorTile(SensorHistory h,int i) {history=h;series=i;Dock=DockStyle.Fill;Margin=new Padding(0,0,8,0);BackColor=NitroTheme.Panel;AccessibleName=NitroTheme.Names[i];SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        public void RefreshSample(){if(history!=null && Visible){AccessibleDescription=NitroTheme.Value(history.Current(series),series);Invalidate();}}
        protected override void OnVisibleChanged(EventArgs e){base.OnVisibleChanged(e);if(Visible)RefreshSample();}
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);RoundedGeometry.Apply(this,8);}
        float ChartTop(float h){float start=h>=190?Math.Min(128,h*.52f):h>=150?Math.Min(101,h*.53f):h>=125?Math.Min(83,h*.55f):Math.Min(65,h*.58f);return start+(h>=190?10:h>=150?8:h>=125?5:2);}
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;float scale=g.DpiX/96f;float w=Width/scale,h=Height/scale;if(w<70||h<55)return;
            g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            int? current=history.Current(series);Color c=NitroTheme.ThermalColor(series,current), seriesColor=NitroTheme.Series(series);
            using(var bg=new SolidBrush(NitroTheme.Panel))g.FillRectangle(bg,0,0,w,h);
            using(var path=RoundedGeometry.Path(new RectangleF(.5f,.5f,w-1,h-1),8))using(var pen=new Pen(NitroTheme.Edge))g.DrawPath(pen,path);
            Glyphs.Draw(g,series>=3?"fan":series==2?"temperature":series==1?"gpu":"cpu",seriesColor,9,8,15);
            using(var b=new SolidBrush(NitroTheme.Text))g.DrawString(NitroTheme.Names[series],caption,b,new RectangleF(29,7,Math.Max(1,w-70),20));
            using(var b=new SolidBrush(NitroTheme.Muted))g.DrawString(NitroTheme.Unit(series),small,b,new RectangleF(w-41,6,32,20),right);
            if(w>=260&&h>=66){DrawWide(g,w,h,current,c,seriesColor);return;}
            float chartY=ChartTop(h),top=h>=150?36:32,band=chartY-top;bool compact=band<49||w<120;
            int? lo,hi;double? avg;history.Stats(series,out lo,out hi,out avg);
            float max=series<3?125:Math.Max(1000,(float)Math.Ceiling((hi??0)/1000.0)*1000);
            using(var main=new SolidBrush(NitroTheme.Text))using(var muted=new SolidBrush(NitroTheme.Muted)){
                string value=current.HasValue?current.Value.ToString("N0",CultureInfo.CurrentCulture)+(series<3?" °C":""):"—";
                float diameter=Math.Min(Math.Min(band-7,h>=190?78:72),w*.36f);
                if(!compact&&diameter>=39){
                    float x=12,y=top+(band-diameter)/2;
                    using(var track=new Pen(NitroTheme.Edge,5))g.DrawArc(track,x,y,diameter,diameter,140,260);
                    if(current.HasValue)using(var pen=new Pen(c,5)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;float sweep=Math.Max(0,Math.Min(260,260f*current.Value/max));if(sweep>0)g.DrawArc(pen,x,y,diameter,diameter,140,sweep);}
                    // Both the dial and chart share the explicitly labeled scale.
                    float left=x+diameter+7;
                    using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(value,series<3?compactNumber:number,main,new RectangleF(left,top,Math.Max(1,w-left-5),band-13),fmt);
                    g.DrawString(current.HasValue?"0–"+max.ToString("0",CultureInfo.InvariantCulture)+" "+NitroTheme.Unit(series):"Indisponível",small,muted,new RectangleF(left,chartY-17,Math.Max(1,w-left-4),16));
                } else {
                    using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center})g.DrawString(value,band<30||series<3?compactNumber:number,main,new RectangleF(10,top,w-20,Math.Max(20,band)),fmt);
                    if(!current.HasValue&&w>=125)g.DrawString("Indisponível",small,muted,new RectangleF(48,top+8,w-52,20));
                }
                float bottom=h-(h>=150?32:28);
                if(bottom-chartY>=28)DrawChart(g,new RectangleF(10,chartY,w-20,bottom-chartY),seriesColor,max);
                string stats=lo.HasValue?"Mín "+lo.Value+(series<3?" °C":"")+"   Máx "+hi.Value+(series<3?" °C":""):"Sem amostras válidas";
                if(h>=80)g.DrawString(stats,small,muted,new RectangleF(10,h-21,w-20,17));
            }
        }
        void DrawWide(Graphics g,float w,float h,int? current,Color color,Color seriesColor){
            int? lo,hi;double? avg;history.Stats(series,out lo,out hi,out avg);
            float max=series<3?125:Math.Max(1000,(float)Math.Ceiling((hi??0)/1000.0)*1000);
            float top=27,body=Math.Max(18,h-top-4),diam=Math.Min(65,Math.Min(body-6,w*.16f));
            float left=10;
            if(diam>=26){
                var arc=new RectangleF(10,top+(body-diam)/2,diam,diam);
                using(var pen=new Pen(NitroTheme.Edge,5))g.DrawArc(pen,arc,140,260);
                if(current.HasValue&&current.Value>0)using(var pen=new Pen(color,5)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,arc,140,Math.Min(260,260f*current.Value/max));}
                left=diam+17;
            }
            float split=w*.39f;float labelWidth=Math.Max(20,split-left-3);
            using(var main=new SolidBrush(NitroTheme.Text))using(var muted=new SolidBrush(NitroTheme.Muted)){
                string value=current.HasValue?current.Value.ToString("N0",CultureInfo.CurrentCulture)+(series<3?" °C":""):"—";
                using(var f=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                    g.DrawString(value,labelWidth<(series<3?115:84)||body<52?compactNumber:number,main,new RectangleF(left,top,labelWidth,Math.Max(18,body-15)),f);
                g.DrawString(current.HasValue?"0–"+max.ToString("0",CultureInfo.InvariantCulture)+" "+NitroTheme.Unit(series):"Indisponível",small,muted,new RectangleF(left,h-19,labelWidth+3,17));
                float graphH=h-top-18;
                if(graphH>=21)DrawChart(g,new RectangleF(split,top,w-split-9,graphH),seriesColor,max);
                if(h>=78)g.DrawString(lo.HasValue?"Mín "+lo.Value+(series<3?" °C":"")+"   Máx "+hi.Value+(series<3?" °C":""):"Sem amostras válidas",small,muted,new RectangleF(split+28,h-16,w-split-30,15));
            }
        }
        static void FinishChartSegment(Graphics g,GraphicsPath fillPath,Brush pointBrush,PointF prev,PointF first,float bottom,bool has,bool segment){
            if(segment){
                fillPath.AddLine(prev,new PointF(prev.X,bottom));
                fillPath.AddLine(new PointF(prev.X,bottom),new PointF(first.X,bottom));
                fillPath.CloseFigure();
            }
            else if(has)g.FillEllipse(pointBrush,prev.X-1.5f,prev.Y-1.5f,3,3);
        }
        void DrawChart(Graphics g,RectangleF r,Color color,float max){
            // Reuse the dial scale from this paint pass; both use the same history.
            // 0–125 for temperatures; labeled absolute RPM scale for fans.
            float plotLeft=r.Left+30;RectangleF plot=new RectangleF(plotLeft,r.Top+2,Math.Max(2,r.Width-30),Math.Max(2,r.Height-14));
            using(var grid=new Pen(NitroTheme.Edge,1))for(int j=0;j<3;j++){float y=plot.Top+j*plot.Height/2;g.DrawLine(grid,plot.Left,y,plot.Right,y);}
            using(var b=new SolidBrush(NitroTheme.Muted)){
                g.DrawString(max.ToString("0",CultureInfo.InvariantCulture),small,b,r.Left,r.Top-3);
                g.DrawString("0",small,b,r.Left,plot.Bottom-10);
                g.DrawString("-60 s",small,b,plot.Left,plot.Bottom+1);
                g.DrawString("0 s",small,b,new RectangleF(plot.Right-32,plot.Bottom,32,14),right);
            }
            if(history.Count==0)return;
            double start=history.End-SensorHistory.Window;
            GraphicsState saved=g.Save();g.SetClip(plot);
            using(var stroke=new Pen(color,1.5f))using(var fill=new LinearGradientBrush(plot,Color.FromArgb(42,color),Color.FromArgb(0,color),LinearGradientMode.Vertical))
            using(var linePath=new GraphicsPath())using(var fillPath=new GraphicsPath())using(var pointBrush=new SolidBrush(color)){
                PointF prev=PointF.Empty,first=PointF.Empty;bool has=false,segment=false;
                for(int j=0;j<history.Count;j++){
                    double t=history.Time(j);int? v=history.Get(j,series);
                    if(!v.HasValue||t<start|| (has&&!history.CanConnect(j))){
                        FinishChartSegment(g,fillPath,pointBrush,prev,first,plot.Bottom,has,segment);
                        has=false;segment=false;
                    }
                    if(!v.HasValue||t<start)continue;
                    PointF next=new PointF(plot.Left+(float)((t-start)/SensorHistory.Window)*plot.Width,plot.Bottom-Math.Min(max,Math.Max(0,v.Value))/max*plot.Height);
                    if(has){
                        if(!segment){linePath.StartFigure();fillPath.StartFigure();segment=true;}
                        linePath.AddLine(prev,next);fillPath.AddLine(prev,next);
                    }else first=next;
                    prev=next;has=true;
                }
                FinishChartSegment(g,fillPath,pointBrush,prev,first,plot.Bottom,has,segment);
                if(fillPath.PointCount>0)g.FillPath(fill,fillPath);
                if(linePath.PointCount>0)g.DrawPath(stroke,linePath);
            }g.Restore(saved);
        }
        protected override void Dispose(bool disposing){if(disposing){caption.Dispose();small.Dispose();number.Dispose();compactNumber.Dispose();right.Dispose();}base.Dispose(disposing);}
    }
}
