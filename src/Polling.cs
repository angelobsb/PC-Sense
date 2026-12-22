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
    sealed class BatteryBar : Control {
        readonly Font number=FluentFonts.Create("NumberStrong",13);
        int? value;
        public BatteryBar(){Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=NitroTheme.Surface;AccessibleName="Nível da bateria";SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
        public void SetValue(int? v){if(value!=v){value=v;AccessibleDescription=v.HasValue?v.Value+"%":"Indisponível";if(Visible)Invalidate();}}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.Clear(BackColor);float sc=e.Graphics.DpiX/96f;float w=Width/sc,h=Height/sc;if(w<4||h<4)return;
            e.Graphics.ScaleTransform(sc,sc);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
            MetricTile.HorizontalBar(e.Graphics,new RectangleF(0,0,w,h),value,NitroTheme.Fan,number);
        }
        protected override void Dispose(bool disposing){if(disposing)number.Dispose();base.Dispose(disposing);}
    }
    // Called only on the WinForms UI thread. Delays use the OS scheduler;
    // actual cadence is best effort, never a guarantee of hardware response time.
    sealed class AdaptiveCadence {
        double until=-1,next=-1,previous=-1;int lastTemp;
        public int Period {get;private set;}
        public AdaptiveCadence(){Period=1000;}
        public void Reset(){Period=1000;previous=-1;until=-1;}
        public void Observe(double tick,int? temp,bool eligible,double workMs){
            if(!eligible||!temp.HasValue||workMs<0||workMs>180||Double.IsNaN(workMs)||tick<=previous||previous>=0&&tick-previous>2){Reset();return;}
            double slope=previous<0?0:(temp.Value-lastTemp)/(tick-previous);
            previous=tick;lastTemp=temp.Value;
            int suggestion=ThermalRiskShadow.Cadence(temp.Value,slope);
            if(tick>=until){Period=1000;if(tick>=next&&suggestion<1000&&temp.Value<95){until=tick+3;next=tick+30;Period=suggestion;}return;}
            Period=temp.Value>=70&&temp.Value<95?Math.Min(Period,suggestion):1000;
        }
    }
    sealed class SensorPollScheduler : IDisposable {
        CancellationTokenSource active;
        int interval=2000;
        public Func<Task> Tick;
        public Func<int> Period;
        public Action<Exception> Failed;
        internal static int CompensatedDelay(int period,double elapsedMs){
            if(Double.IsNaN(elapsedMs)||Double.IsInfinity(elapsedMs)||elapsedMs<0)return period;
            return Math.Max(1,(int)Math.Ceiling(Math.Max(0,period-elapsedMs)));
        }
        internal static int SafeDelay(int target,double workMs){
            if(workMs>=target||Double.IsNaN(workMs)||Double.IsInfinity(workMs)||workMs<0)return target;
            return Math.Max(target/2,CompensatedDelay(target,workMs));
        }
        public int Interval {
            get { return interval; }
            set {
                if(value!=1000 && value!=2000 && value!=3000) throw new ArgumentOutOfRangeException("value");
                if(interval==value)return;
                interval=value;
                if(active!=null){Stop();Start();}
            }
        }
        public void Start(){if(active!=null)return;active=new CancellationTokenSource();Run(active);}
        public void Stop(){var previous=active;active=null;if(previous!=null)previous.Cancel();}
        public void Dispose(){Stop();}
        async void Run(CancellationTokenSource session){
            var token=session.Token;
            int delay=interval;
            long lastReport=0;
            try{
                while(!token.IsCancellationRequested){
                    long waitStart=System.Diagnostics.Stopwatch.GetTimestamp();
                    await Task.Delay(delay,token);
                    if(token.IsCancellationRequested || active!=session)break;
                    long started=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(Tick!=null)await Tick();
                    long ended=System.Diagnostics.Stopwatch.GetTimestamp();
                    double scale=1000.0/System.Diagnostics.Stopwatch.Frequency;
                    double waitMs=(started-waitStart)*scale,workMs=(ended-started)*scale;
                    int target=Period==null?interval:Period();
                    int nextDelay=SafeDelay(target,workMs);
                    if(lastReport==0||ended-lastReport>=60L*System.Diagnostics.Stopwatch.Frequency||waitMs-delay>=250||workMs>=250){
                        lastReport=ended;
                        DiagnosticLog.Write("POLL_CADENCE",String.Join(";",new[]{(double)delay,waitMs,workMs,(double)nextDelay,waitMs-delay}.Select(DiagnosticLog.CompactNumber).ToArray()));
                    }
                    // Compensate only bounded work; never run a catch-up burst after a slow read.
                    delay=nextDelay;
                }
            }catch(OperationCanceledException){if(!token.IsCancellationRequested && active==session && Failed!=null)Failed(new InvalidOperationException("Coleta interrompida inesperadamente."));}
            catch(Exception ex){if(active==session && Failed!=null)Failed(ex);}
            finally{if(active==session)active=null;session.Dispose();}
        }
    }
}
