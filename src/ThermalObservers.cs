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
    // Continuous experimental APTC observer. No hardware access, timers or fan commands.
    // Forecasts are evaluated only against uninterrupted native Auto observations.
    // Pure diagnostic classifier, evaluated at every eligible native Auto sample.
    sealed class ThermalRiskShadow {
        sealed class Window {public double Start,End,Last,FirstHot,Latency;public bool Fast,Hybrid,Hot;public int I;}
        sealed class Counts {
            public int TP,FP,FN,TN,EnoughLead;
            public double LeadSum;
            public void Add(bool alarm,bool hot,double lead,double latency){if(hot){if(alarm){TP++;LeadSum+=lead;if(lead>=latency)EnoughLead++;}else FN++;}else{if(alarm)FP++;else TN++;}}
            public string Compact {get{return TP+","+FP+","+FN+","+TN;}}
        }
        readonly System.Collections.Generic.List<Window> windows=new System.Collections.Generic.List<Window>(32);
        readonly Counts[] fast={new Counts(),new Counts()},hybrid={new Counts(),new Counts()};
        readonly int[] censored=new int[2];
        readonly int[] cadenceCounts=new int[3];
        double last=-1,previous;
        public bool Fast {get;private set;}
        public bool Hybrid {get;private set;}
        public double InstantSlope {get;private set;}
        public int SuggestedMs {get;private set;}
        public static int Cadence(double temp,double slope){return temp>=78&&slope>=5?250:temp>=70&&slope>=2?500:1000;}
        public int Completed(int i){var a=fast[i];return a.TP+a.FP+a.FN+a.TN;}
        string Format(int i){var a=fast[i];var b=hybrid[i];return a.Compact+","+b.Compact+","+censored[i]+","+a.EnoughLead+","+b.EnoughLead+","+(a.TP==0?"-":DiagnosticLog.CompactNumber(a.LeadSum/a.TP))+","+(b.TP==0?"-":DiagnosticLog.CompactNumber(b.LeadSum/b.TP));}
        public string Summary {get{return Format(0)+";"+Format(1)+";"+String.Join(",",cadenceCounts.Select(x=>x.ToString()).ToArray());}}
        public static bool Detect(double temp,double slope){return temp>=78&&temp<85&&slope>=5;}
        void Cancel(){foreach(var w in windows)censored[w.I]++;windows.Clear();}
        public void Reset(){Cancel();last=-1;Fast=Hybrid=false;InstantSlope=0;SuggestedMs=1000;}
        public void Observe(double tick,double temp,bool nativeAuto,bool uninterrupted,double p5,double? ridge10,double latency=4){
            if(!nativeAuto||Double.IsNaN(tick)||Double.IsInfinity(tick)||temp<1||temp>125){Reset();return;}
            if(last==tick)return;
            if(last>=0&&(tick<last||tick-last>3.5))Reset();
            double dt=last<0?0:tick-last;
            InstantSlope=dt>0?(temp-previous)/dt:0;
            SuggestedMs=dt>0?Cadence(temp,InstantSlope):1000;
            Fast=dt>0&&Detect(temp,InstantSlope);
            Hybrid=temp<85&&(Fast||(temp>=70&&p5>=80&&ridge10.HasValue&&ridge10.Value>=80&&InstantSlope>0));
            for(int i=windows.Count-1;i>=0;i--){
                var w=windows[i];
                if(tick>w.Start&&tick<=w.End){w.Last=tick;if(!w.Hot&&temp>=85){w.Hot=true;w.FirstHot=tick;}}
                if(tick>=w.End){
                    if(w.Last<=w.Start||w.End-w.Last>1.5)censored[w.I]++;
                    else{double lead=w.Hot?w.FirstHot-w.Start:0;fast[w.I].Add(w.Fast,w.Hot,lead,w.Latency);hybrid[w.I].Add(w.Hybrid,w.Hot,lead,w.Latency);}
                    windows.RemoveAt(i);
                }
            }
            if(!uninterrupted){
                foreach(var w in windows)if(w.Hot){double lead=w.FirstHot-w.Start;fast[w.I].Add(w.Fast,true,lead,w.Latency);hybrid[w.I].Add(w.Hybrid,true,lead,w.Latency);}else censored[w.I]++;
                windows.Clear();Fast=Hybrid=false;
            }
            else if(dt>0&&temp<85){
                cadenceCounts[SuggestedMs==250?2:SuggestedMs==500?1:0]++;
                for(int i=0;i<2;i++)windows.Add(new Window{Start=tick,End=tick+(i==0?3:5),Last=tick,Fast=Fast,Hybrid=Hybrid,I=i,Latency=latency});
            }
            last=tick;previous=temp;
        }
    }

    // Four regimes (stable, warming, graphics load, recovery), per-horizon causal EWMA.
    sealed class AdaptivePeakShadow {
        readonly double[,,] errors=new double[4,3,3],gpuBias=new double[4,3,3];
        readonly double[] sum=new double[3];
        readonly int[] count=new int[3];
        readonly int[,] trained=new int[4,3];
        public AdaptivePeakShadow(){for(int r=0;r<4;r++)for(int h=0;h<3;h++)for(int i=0;i<3;i++)errors[r,h,i]=5;}
        static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
        public static int Regime(double slope,double? gpuLoad,double? watts){return slope<=-2?3:slope>=2?1:(gpuLoad??0)>=30||(watts??0)>=25?2:0;}
        public double Predict(int h,double baseline,double aptc,double ridge,double gpuLoad,double gpuWatts,int r=0){
            if(trained[r,h]<20)return Clamp((baseline+aptc+ridge)/3,1,125);
            double w0=1/Math.Pow(Math.Max(.5,errors[r,h,0]),h==0?2:1),w1=1/Math.Pow(Math.Max(.5,errors[r,h,1]),h==0?2:1),w2=1/Math.Pow(Math.Max(.5,errors[r,h,2]),h==0?2:1);
            double correction=gpuBias[r,h,0]+gpuBias[r,h,1]*gpuLoad+gpuBias[r,h,2]*gpuWatts;
            return Clamp((baseline*w0+aptc*w1+ridge*w2)/(w0+w1+w2)+Clamp(correction,-5,5),1,125);
        }
        public void Learn(int h,double actual,double baseline,double aptc,double ridge,double prediction,double gpuLoad,double gpuWatts,int r=0){
            double[] forecasts={baseline,aptc,ridge};
            for(int i=0;i<3;i++)errors[r,h,i]=.95*errors[r,h,i]+.05*Math.Abs(actual-forecasts[i]);
            count[h]++;sum[h]+=Math.Abs(actual-prediction);trained[r,h]=Math.Min(100000,trained[r,h]+1);
            double e=Clamp(actual-prediction,-15,15)*.015;
            gpuBias[r,h,0]=Clamp(gpuBias[r,h,0]+e,-3,3);
            gpuBias[r,h,1]=Clamp(gpuBias[r,h,1]+e*gpuLoad,-3,3);gpuBias[r,h,2]=Clamp(gpuBias[r,h,2]+e*gpuWatts,-3,3);
        }
        public double[] Export(){
            var state=new double[84];int i=0;
            for(int r=0;r<4;r++)for(int h=0;h<3;h++){state[i++]=trained[r,h];for(int j=0;j<3;j++)state[i++]=errors[r,h,j];for(int j=0;j<3;j++)state[i++]=gpuBias[r,h,j];}
            return state;
        }
        public void Restore(double[] state){
            if(state==null||state.Length!=84)return;int i=0;
            for(int r=0;r<4;r++)for(int h=0;h<3;h++){
                double n=state[i++];int start=i;i+=6;
                if(!(n>=20&&n<=100000)||n!=Math.Floor(n))continue;
                if(state.Skip(start).Take(3).Any(x=>!(x>=0&&x<=125))||state.Skip(start+3).Take(3).Any(x=>!(x>=-3&&x<=3)))continue;
                trained[r,h]=(int)n;for(int j=0;j<3;j++){errors[r,h,j]=state[start+j];gpuBias[r,h,j]=state[start+3+j];}
            }
        }
        public string Summary{get{return String.Join(";",Enumerable.Range(0,3).Select(h=>count[h]+","+(count[h]==0?"-":DiagnosticLog.CompactNumber(sum[h]/count[h]))+","+String.Join(",",Enumerable.Range(0,3).Select(j=>DiagnosticLog.CompactNumber(errors[0,h,j])).ToArray())).ToArray());}}
    }
    // Common future-only evaluation; all five scores share exactly the same windows and labels.
    sealed class MultiRiskShadow {
        sealed class P {public double T,V,S;}
        sealed class W {public double Start,Last,P,Reference,Latency;public double[] X;public bool[] Alarm;public bool Hot;}
        readonly System.Collections.Generic.List<P> history=new System.Collections.Generic.List<P>(32);
        readonly System.Collections.Generic.List<W> pending=new System.Collections.Generic.List<W>(16);
        readonly double[] weights=new double[20];
        readonly int[,] confusion=new int[6,4];
        readonly double[] leadSum=new double[6];
        readonly int[] sufficient=new int[6];
        double previousLoad,last=-1,positiveRate=.08,brier,referenceBrier;
        bool previousLoadValid;
        int n,censored,learned;
        readonly long[] scorePos=new long[100],scoreNeg=new long[100];
        readonly double[] scoreSum=new double[100];
        public string Quality {
            get {
                long totalPos=scorePos.Sum(),totalNeg=scoreNeg.Sum(),tp=0,fp=0;
                double ap=0,ece=0;
                for(int i=99;i>=0;i--){
                    tp+=scorePos[i];fp+=scoreNeg[i];
                    if(totalPos>0&&tp+fp>0)ap+=(double)scorePos[i]/totalPos*tp/(tp+fp);
                    long c=scorePos[i]+scoreNeg[i];if(c>0)ece+=Math.Abs(scoreSum[i]-scorePos[i]);
                }
                return (totalPos+totalNeg)+";"+totalPos+";"+(totalPos==0?"?":ap.ToString("0.000000000",CultureInfo.InvariantCulture))+";"+(totalPos+totalNeg==0?"?":(ece/(totalPos+totalNeg)).ToString("0.000000000",CultureInfo.InvariantCulture))+";"+
                    String.Join(";",Enumerable.Range(0,5).Select(i=>{
                        double a=confusion[i,0],b=confusion[i,1],c=confusion[i,2];
                        return DiagnosticLog.CompactNumber(a+b==0?Double.NaN:a/(a+b))+","+DiagnosticLog.CompactNumber(a+c==0?Double.NaN:a/(a+c))+","+DiagnosticLog.CompactNumber(2*a+b+c==0?Double.NaN:2*a/(2*a+b+c));
                    }).ToArray());
            }
        }
        public MultiRiskShadow(){weights[0]=-2.442347;}
        public double Probability {get;private set;}
        internal static double SelectThreshold(int tp15,int fp15,int fn15,int tp25,int fp25,int fn25){
            if(tp15+fn15<30||tp25+fn25<30)return .25;
            double f15=2.0*tp15/Math.Max(1,2*tp15+fp15+fn15),f25=2.0*tp25/Math.Max(1,2*tp25+fp25+fn25);
            return f15>f25+.02?.15:.25;
        }
        public string AdaptiveSummary {get{return String.Join(",",Enumerable.Range(0,4).Select(k=>confusion[5,k].ToString()).ToArray())+","+sufficient[5]+","+DiagnosticLog.CompactNumber(confusion[5,0]==0?Double.NaN:leadSum[5]/confusion[5,0]);}}
        public bool MemoryAlarm {get;private set;}
        public double RecentPeak {get;private set;}
        public static double Logistic(double z){return 1/(1+Math.Exp(-Math.Max(-20,Math.Min(20,z))));}
        static double Bound(double x){return Math.Max(-3,Math.Min(3,x));}
        public void Reset(){censored+=pending.Count;pending.Clear();history.Clear();last=-1;previousLoadValid=false;Probability=0;MemoryAlarm=false;RecentPeak=0;}
        public double[] Export(){return new[]{(double)learned,positiveRate}.Concat(weights).ToArray();}
        public void Restore(double[] state){if(state==null||state.Length!=22||!(state[0]>=50&&state[0]<=100000)||state[0]!=Math.Floor(state[0])||!(state[1]>=.005&&state[1]<=.5)||state.Skip(2).Any(x=>!(x>=-5&&x<=5)))return;learned=(int)state[0];positiveRate=state[1];Array.Copy(state,2,weights,0,20);}
        void Finish(W w,double tick,double latency){
            double target=w.Hot?1:0;n++;
            for(int j=0;j<6;j++){
                bool alarm=w.Alarm[j];int k=w.Hot?(alarm?0:2):(alarm?1:3);confusion[j,k]++;
                if(w.Hot&&alarm){double lead=tick-w.Start;leadSum[j]+=lead;if(lead>=latency)sufficient[j]++;}
            }
            int bin=Math.Min(99,Math.Max(0,(int)(100*w.P)));
            if(w.Hot)scorePos[bin]++;else scoreNeg[bin]++;
            scoreSum[bin]+=w.P;
            brier+=(w.P-target)*(w.P-target);referenceBrier+=(w.Reference-target)*(w.Reference-target);
            // Unweighted log loss with mild L2 shrinkage; calibrated baseline evaluated causally.
            double rate=.015*(target-w.P);
            for(int j=0;j<weights.Length;j++)weights[j]=Math.Max(-5,Math.Min(5,weights[j]*(j==0?1:.9995)+rate*w.X[j]));
            positiveRate=Math.Max(.005,Math.Min(.5,.98*positiveRate+.02*target));learned=Math.Min(100000,learned+1);
        }
        double Peak(double tick,double seconds){return history.Where(p=>tick-p.T<=seconds).Max(p=>p.V);}
        public void Observe(double tick,double temp,double slope,double? load,int? aux,int? gpu,double? gpuLoad,double? watts,bool auto,bool uninterrupted,bool fast=false,bool hybrid=false,double latency=4){
            if(!auto||last>=0&&(tick<=last||tick-last>3.5)){Reset();if(!auto)return;}
            for(int i=pending.Count-1;i>=0;i--){
                var w=pending[i];if(tick>w.Start&&tick-w.Start<=5){w.Last=tick;w.Hot|=temp>=85;}
                if(w.Hot||tick-w.Start>=5||!uninterrupted){
                    if(w.Hot||tick-w.Start>=5&&w.Last>w.Start&&w.Start+5-w.Last<=1.5)Finish(w,tick,w.Latency);else censored++;
                    pending.RemoveAt(i);
                }
            }
            history.Add(new P{T=tick,V=temp,S=slope});while(history.Count>64||tick-history[0].T>20)history.RemoveAt(0);
            double p3=Peak(tick,3),p5=Peak(tick,5),p10=Peak(tick,10),p20=Peak(tick,20);
            double mean=history.Average(p=>p.V),variance=history.Average(p=>(p.V-mean)*(p.V-mean));
            int peaks=history.Count(p=>p.V>=85);double since=peaks==0?20:tick-history.Last(p=>p.V>=85).T;
            RecentPeak=p5;MemoryAlarm=temp<85&&p5>=80;
            bool validLoad=load.HasValue&&load.Value>=0&&load.Value<=100;
            double u=validLoad?load.Value:0,du=last>=0&&validLoad&&previousLoadValid?u-previousLoad:0;
            double[] x={1,Bound((temp-70)/10),Bound(slope/10),Bound(u/40),Bound(du/25),Bound(((aux??50)-50)/15),Bound(((gpu??50)-50)/20),Bound((gpuLoad??0)/100),Bound((watts??0)/70),gpuLoad.HasValue&&watts.HasValue?1:0,Bound((p3-70)/10),Bound((p5-70)/10),Bound((p10-70)/10),Bound((p20-70)/10),Bound(Math.Sqrt(variance)/10),Bound(peaks/4.0),Bound(history.Max(p=>p.S)/10),Bound(history.Min(p=>p.S)/10),Bound(since/10),validLoad?1:0};
            double z=0;for(int j=0;j<x.Length;j++)z+=x[j]*weights[j];Probability=Logistic(z);
            if(uninterrupted&&temp<85&&last>=0&&validLoad&&pending.Count<16){
                pending.Add(new W{Start=tick,Last=tick,P=Probability,Reference=positiveRate,Latency=latency,X=x,Alarm=new[]{fast,hybrid,MemoryAlarm,Probability>=.15,Probability>=.25,Probability>=SelectThreshold(confusion[3,0],confusion[3,1],confusion[3,2],confusion[4,0],confusion[4,1],confusion[4,2])}});
            }
            last=tick;previousLoad=u;previousLoadValid=validLoad;
        }
        public string Summary{get{return n+","+censored+","+(n==0?"-":(brier/n).ToString("0.000000000",CultureInfo.InvariantCulture))+","+(n==0?"-":(referenceBrier/n).ToString("0.000000000",CultureInfo.InvariantCulture))+";"+String.Join(";",Enumerable.Range(0,5).Select(i=>String.Join(",",Enumerable.Range(0,4).Select(j=>confusion[i,j].ToString()).ToArray())+","+sufficient[i]+","+(confusion[i,0]==0?"-":DiagnosticLog.CompactNumber(leadSum[i]/confusion[i,0]))).ToArray());}}
    }

    sealed class ContinuousThermalShadow {
        sealed class Point { public double T,V,U; public bool LoadValid; }
        sealed class Window {
            public double Start,End,Peak,Last,Prediction,Baseline,Ridge,RidgeNoAux,Ensemble,GpuLoad,GpuWatts;
            public bool HasFuture,HasRidge,Eligible;
            public int Index,Regime;
        }
        sealed class Metric {
            public int N,TP,FP,FN,TN,Censored,RidgeN,RidgeTP,RidgeFP,RidgeFN,RidgeTN;
            public double Error,BaseError,RidgeError,RidgeBaseError,RidgeAptcError;
            public string Compact(){return String.Join(",",new[]{N.ToString(),N==0?"-":F(Error/N),N==0?"-":F(BaseError/N),TP.ToString(),FP.ToString(),FN.ToString(),TN.ToString(),Censored.ToString(),RidgeN.ToString(),RidgeN==0?"-":F(RidgeError/RidgeN),RidgeN==0?"-":F(RidgeBaseError/RidgeN),RidgeN==0?"-":F(RidgeAptcError/RidgeN),RidgeTP.ToString(),RidgeFP.ToString(),RidgeFN.ToString(),RidgeTN.ToString()});}
            public string Format() {
                return "n="+N+" MAE="+(N==0?"-":F(Error/N))+" baseMAE="+(N==0?"-":F(BaseError/N))+
                    " VP="+TP+" FP="+FP+" FN="+FN+" VN="+TN+" cens="+Censored+
                    " ridge_n="+RidgeN+" ridgeMAE="+(RidgeN==0?"-":F(RidgeError/RidgeN))+" ridgeBaseMAE="+(RidgeN==0?"-":F(RidgeBaseError/RidgeN))+" ridgeAptcMAE="+(RidgeN==0?"-":F(RidgeAptcError/RidgeN))+" ridgeVP="+RidgeTP+" ridgeFP="+RidgeFP+" ridgeFN="+RidgeFN+" ridgeVN="+RidgeTN;
            }
        }
        static readonly int[] Horizons={2,5,10};
        // Fit exclusively on v3.7.5, fixed feature scales, Ridge alpha=25.
        static readonly double[,] RidgeWeights={
            {59.03164437,7.02242231,10.20668579,-1.25866129,1.59066109,0.87306219,1.74898385,0.80071489,1.22840010},
            {64.41556821,7.41575481,11.30845295,-0.69225604,0.49156483,1.05026558,3.24917567,1.17644296,1.47794873},
            {68.10756166,6.61320936,11.61534407,1.08186182,-0.70503287,1.89282108,2.65012677,1.71581175,1.94634146}
        };
        readonly double[] bias=new double[3],ridgeFullError=new double[3],ridgeNoAuxError=new double[3];
        readonly int[] ridgeAblationN=new int[3];
        readonly int[] updates=new int[3];
        public static double EstimateRidge(int index,double[] features) {
            double value=RidgeWeights[index,0];for(int i=0;i<8;i++)value+=RidgeWeights[index,i+1]*features[i];
            return Math.Max(1,Math.Min(125,value));
        }
        static double Bound(double n,double lo,double hi){return Math.Max(lo,Math.Min(hi,n));}
        internal static double FanEta(int rpm,int target,double rate){return rpm<0?Double.NaN:Math.Max(0,rpm-target)/rate;}
        readonly System.Collections.Generic.List<Point> history=new System.Collections.Generic.List<Point>(12);
        readonly System.Collections.Generic.List<Window> pending=new System.Collections.Generic.List<Window>(18);
        readonly Metric[] metrics={new Metric(),new Metric(),new Metric()};
        double last=-1,nextWindow=-1,lastReport=-1;
        int lastMode,previousState=-1,coolSamples;
        double coolSince=-1;
        public double Filtered {get;private set;}
        public double Slope {get;private set;}
        public double Peak2 {get;private set;}
        public double Peak5 {get;private set;}
        public double Peak10 {get;private set;}
        public readonly ThermalRiskShadow Risk=new ThermalRiskShadow();
        AdaptivePeakShadow ensemble=new AdaptivePeakShadow();
        MultiRiskShadow multi=new MultiRiskShadow();
        MultiRiskShadow withAux=new MultiRiskShadow(),withoutAux=new MultiRiskShadow();
        public string AblationSummary {get{return withAux.Summary.Split(';')[0]+";"+withoutAux.Summary.Split(';')[0]+";adaptive="+multi.AdaptiveSummary+";ridge="+String.Join(";",Enumerable.Range(0,3).Select(i=>ridgeAblationN[i]+","+F(ridgeAblationN[i]==0?Double.NaN:ridgeFullError[i]/ridgeAblationN[i])+","+F(ridgeAblationN[i]==0?Double.NaN:ridgeNoAuxError[i]/ridgeAblationN[i])).ToArray());}}
        public void ClearLearned(){Reset();ensemble=new AdaptivePeakShadow();multi=new MultiRiskShadow();withAux=new MultiRiskShadow();withoutAux=new MultiRiskShadow();}
        public double[] ExportEnsemble(){return ensemble.Export();}
        public double[] ExportRisk(){return multi.Export();}
        public void RestoreLearned(double[] e,double[] m){ensemble.Restore(e);multi.Restore(m);}
        public bool HeatCandidate {get;private set;}
        public bool ReturnCandidate {get;private set;}
        public int Evaluated(int index){return metrics[index].N;}
        public int Censored(int index){return metrics[index].Censored;}
        static string F(double n){return n.ToString("0.00",CultureInfo.InvariantCulture);}
        static bool Finite(double n){return !Double.IsNaN(n)&&!Double.IsInfinity(n);}
        public string Summary {get{return "h2 "+metrics[0].Format()+" | h5 "+metrics[1].Format()+" | h10 "+metrics[2].Format();}}
        public string RiskQuality {get{return multi.Quality;}}
        public string CompactSummary {get{return metrics[0].Compact()+";"+metrics[1].Compact()+";"+metrics[2].Compact()+";"+Risk.Summary+";"+ensemble.Summary+";"+multi.Summary;}}
        public void Reset() {
            foreach(var w in pending)metrics[w.Index].Censored++;
            pending.Clear();history.Clear();last=nextWindow=coolSince=-1;lastMode=0;coolSamples=0;
            HeatCandidate=ReturnCandidate=false;Slope=0;previousState=-1;Risk.Reset();multi.Reset();withAux.Reset();withoutAux.Reset();
        }
        double Forecast(double current,int seconds) {
            // Damped extrapolation of a bounded 5 s least-squares slope, NOT a fitted RC model.
            double trend=Math.Max(0,Math.Min(3,Slope))*3*(1-Math.Exp(-seconds/3.0));
            return Math.Min(125,Math.Max(current,Filtered+trend));
        }
        public string Observe(double tick,int? temp,double? load,int cpuRpm,int gpuRpm,bool gpuQualifiedCool,int mode,bool uninterruptedAuto,int? aux=null,double cpuRate=267,double gpuRate=255,double cpuFloor=2500,double gpuFloor=2500,double response=4,int? gpuTemp=null,double? gpuLoad=null,double? gpuWatts=null) {
            if(!Finite(tick)||tick<=0||!temp.HasValue||temp.Value<1||temp.Value>125||mode<1||mode>3){Reset();return null;}
            if(tick==last&&mode==lastMode)return null;
            if(last>=0&&(tick<last||tick-last>3.5||mode!=lastMode))Reset();
            // Current observation precedes a possible write; finish elapsed windows, censor remainder.
            double current=temp.Value,dt=last<0?0:tick-last,previous=history.Count==0?current:history[history.Count-1].V;
            if(last<0)Filtered=current;
            else {
                double change=current-Filtered;
                double tau=change>=10?0.7:change>1?1.5:change<-1?4:6;
                Filtered+= (1-Math.Exp(-dt/tau))*change;
            }
            last=tick;lastMode=mode;
            bool loadValid=load.HasValue&&Finite(load.Value)&&load.Value>=0&&load.Value<=100;
            history.Add(new Point{T=tick,V=current,U=loadValid?load.Value:0,LoadValid=loadValid});
            while(history.Count>12||(history.Count>1&&tick-history[0].T>5))history.RemoveAt(0);
            double sx=0,sy=0,sxx=0,sxy=0;
            foreach(var pt in history){double x=pt.T-tick;sx+=x;sy+=pt.V;sxx+=x*x;sxy+=x*pt.V;}
            int n=history.Count;double denominator=n*sxx-sx*sx;
            Slope=n>=3&&denominator>0.000001?(n*sxy-sx*sy)/denominator:0;
            Peak2=Forecast(current,2);Peak5=Forecast(current,5);Peak10=Forecast(current,10);
            bool ready=n>=3&&tick-history[0].T>=2;
            bool tach=cpuRpm>=1800&&gpuRpm>=1800;
            HeatCandidate=ready&&mode==1&&uninterruptedAuto&&gpuQualifiedCool&&tach&&cpuRpm<3500&&
                loadValid&&load.Value>=15&&current>=65&&current<85&&current>=previous+2&&Slope>=1&&Peak2>=80;
            bool cool=ready&&mode!=1&&gpuQualifiedCool&&tach&&loadValid&&load.Value<=15&&
                current<=65&&current<=previous+1&&Slope<=0&&Peak10+8<=75;
            if(cool){if(coolSince<0)coolSince=tick;coolSamples++;}
            else {coolSince=-1;coolSamples=0;}
            ReturnCandidate=cool&&coolSamples>=3&&tick-coolSince>=2;
            double[] ridge=null,ridgeNoAux=null;
            if(ready&&loadValid&&cpuRpm>=0&&aux.HasValue&&history.All(x=>x.LoadValid)){
                double[] features={(current-60)/20,(history.Average(x=>x.V)-60)/20,(history.Max(x=>x.V)-60)/20,
                    Bound(Slope/10,-3,3),(load.Value-20)/30,(history.Average(x=>x.U)-20)/30,(cpuRpm-3000)/2000.0,(aux.Value-45)/10.0};
                ridge=new double[3];ridgeNoAux=new double[3];
                for(int i=0;i<3;i++)ridge[i]=Bound(EstimateRidge(i,features)+bias[i],1,125);
                features[7]=0;for(int i=0;i<3;i++)ridgeNoAux[i]=Bound(EstimateRidge(i,features)+bias[i],1,125);
            }
            if(mode==1) {
                for(int i=pending.Count-1;i>=0;i--){
                    var w=pending[i];
                    if(tick>w.Start&&tick<=w.End){w.Peak=w.HasFuture?Math.Max(w.Peak,current):current;w.Last=tick;w.HasFuture=true;}
                    if(tick>=w.End){
                        var m=metrics[w.Index];
                        if(!w.HasFuture||w.Last-w.Start<Math.Max(0.5,Horizons[w.Index]-1.5))m.Censored++;
                        else {
                            m.N++;m.Error+=Math.Abs(w.Peak-w.Prediction);m.BaseError+=Math.Abs(w.Peak-w.Baseline);
                            bool actual=w.Peak>=85,alarm=w.Prediction>=80;
                            if(w.Eligible){if(actual){if(alarm)m.TP++;else m.FN++;}else{if(alarm)m.FP++;else m.TN++;}}
                            if(w.HasRidge){
                                ridgeAblationN[w.Index]++;ridgeFullError[w.Index]+=Math.Abs(w.Peak-w.Ridge);ridgeNoAuxError[w.Index]+=Math.Abs(w.Peak-w.RidgeNoAux);
                                ensemble.Learn(w.Index,w.Peak,w.Baseline,w.Prediction,w.Ridge,w.Ensemble,w.GpuLoad,w.GpuWatts,w.Regime);
                                m.RidgeN++;m.RidgeError+=Math.Abs(w.Peak-w.Ridge);m.RidgeBaseError+=Math.Abs(w.Peak-w.Baseline);m.RidgeAptcError+=Math.Abs(w.Peak-w.Prediction);
                                if(w.Eligible){bool ra=w.Ridge>=80;if(actual){if(ra)m.RidgeTP++;else m.RidgeFN++;}else{if(ra)m.RidgeFP++;else m.RidgeTN++;}}
                                updates[w.Index]++;
                                double rate=updates[w.Index]<=20?0.03:0.01;
                                bias[w.Index]=Bound(bias[w.Index]+rate*Bound(w.Peak-w.Ridge,-15,15),-8,8);
                            }
                        }
                        pending.RemoveAt(i);
                    }
                }
                if(!uninterruptedAuto){foreach(var w in pending)metrics[w.Index].Censored++;pending.Clear();nextWindow=-1;}
                else if(ready&&tick>=nextWindow){
                    double[] estimates={Peak2,Peak5,Peak10};int regime=AdaptivePeakShadow.Regime(Slope,gpuLoad,gpuWatts);
                    for(int i=0;i<Horizons.Length;i++)
                        pending.Add(new Window{Start=tick,End=tick+Horizons[i],Last=tick,Prediction=estimates[i],Baseline=current,
                            Ridge=ridge==null?0:ridge[i],RidgeNoAux=ridgeNoAux==null?0:ridgeNoAux[i],HasRidge=ridge!=null,Eligible=current<85,Index=i,
                            Regime=regime,Ensemble=ridge==null?0:ensemble.Predict(i,current,estimates[i],ridge[i],(gpuLoad??0)/100,(gpuWatts??0)/70,regime),GpuLoad=(gpuLoad??0)/100,GpuWatts=(gpuWatts??0)/70});
                    nextWindow=tick+2;
                }
            }
            Risk.Observe(tick,current,mode==1,uninterruptedAuto,Peak5,ridge==null?(double?)null:ridge[2],response);
            multi.Observe(tick,current,Risk.InstantSlope,load,aux,gpuTemp,gpuLoad,gpuWatts,mode==1,uninterruptedAuto,Risk.Fast,Risk.Hybrid,response);
            withAux.Observe(tick,current,Risk.InstantSlope,load,aux,gpuTemp,gpuLoad,gpuWatts,mode==1,uninterruptedAuto,Risk.Fast,Risk.Hybrid,response);
            withoutAux.Observe(tick,current,Risk.InstantSlope,load,null,gpuTemp,gpuLoad,gpuWatts,mode==1,uninterruptedAuto,Risk.Fast,Risk.Hybrid,response);
            int state=(HeatCandidate?1:0)|(ReturnCandidate?2:0)|(Risk.Fast?4:0)|(Risk.Hybrid?8:0)|(multi.Probability>=.25?16:0)|(multi.MemoryAlarm?32:0);
            if(state==previousState&&lastReport>=0&&tick-lastReport<60)return null;
            previousState=state;lastReport=tick;
            return String.Join(",",new[]{mode.ToString(),temp.Value.ToString(),F(Filtered),F(Slope),F(Risk.InstantSlope),F(Peak2),F(Peak5),F(Peak10),state.ToString(),
                ridge==null?"-,-,-":F(ridge[0])+","+F(ridge[1])+","+F(ridge[2]),F(FanEta(cpuRpm,(int)cpuFloor,cpuRate)),F(FanEta(gpuRpm,(int)gpuFloor,gpuRate)),F(response),Risk.SuggestedMs.ToString(),F(multi.Probability),F(multi.RecentPeak)});
        }
    }

    // Observation of command-to-response and physical deceleration; no I/O or control.
    sealed class FanMotionObserver {
        sealed class Point {public double T;public int C,G;}
        readonly System.Collections.Generic.List<Point> points=new System.Collections.Generic.List<Point>(64);
        int mode,initialCpu,initialGpu,stable;
        double start=-1,cpuRise=-1,gpuRise=-1,cpu5000=-1,gpu5000=-1,cpuNear=-1,gpuNear=-1,belowThreshold=0;
        public double CpuRate {get;private set;}
        public double GpuRate {get;private set;}
        public double CpuFloor {get;private set;}
        public double GpuFloor {get;private set;}
        public double Response {get;private set;}
        public bool Changed {get;private set;}
        readonly double[] cpuBins=new double[12],gpuBins=new double[12];
        readonly int[] binCount=new int[12];
        static int Bin(int? temp,double? load,int power){if(!temp.HasValue||!load.HasValue||(power!=0&&power!=3))return -1;return (temp.Value<=60?0:temp.Value<=75?1:2)*4+(load.Value>=25?2:0)+(power==0?1:0);}
        public double[] ExportCpuBins(){return (double[])cpuBins.Clone();}
        public double[] ExportGpuBins(){return (double[])gpuBins.Clone();}
        public int[] ExportBinCounts(){return (int[])binCount.Clone();}
        public void RestoreBins(double[] c,double[] g,int[] n){
            if(c==null||g==null||n==null||c.Length!=12||g.Length!=12||n.Length!=12)return;
            for(int i=0;i<12;i++)if(n[i]>0&&Valid(c[i],0,5000)&&Valid(g[i],0,5000)){cpuBins[i]=c[i];gpuBins[i]=g[i];binCount[i]=Math.Min(100000,n[i]);}
        }
        public double ContextFloor(bool cpu,int? temp,double? load,int power){int b=Bin(temp,load,power);return b>=0&&binCount[b]>0?(cpu?cpuBins[b]:gpuBins[b]):(cpu?CpuFloor:GpuFloor);}
        public FanMotionObserver(){Restore(267,255,2500,2500,4);}
        internal static bool Valid(double x,double lo,double hi){return x>=lo&&x<=hi;}
        public void Restore(double cr,double gr,double cf,double gf,double response){
            CpuRate=Valid(cr,100,500)?cr:267;GpuRate=Valid(gr,100,500)?gr:255;
            CpuFloor=Valid(cf,0,5000)?cf:2500;GpuFloor=Valid(gf,0,5000)?gf:2500;
            Response=Valid(response,0.5,15)?response:4;Changed=false;
        }
        public void Begin(int target,double tick,int cpu,int gpu) {
            mode=target;start=tick;initialCpu=cpu;initialGpu=gpu;stable=0;belowThreshold=0;points.Clear();Changed=false;cpuRise=gpuRise=cpu5000=gpu5000=cpuNear=gpuNear=-1;
            if(target==1&&(cpu<5000||gpu<5000))mode=0;
        }
        static string F(double n){return DiagnosticLog.CompactNumber(n);}
        static double Rate(Point[] ramp,bool cpu){
            if(ramp.Length<4)return 0;
            double mx=ramp.Average(x=>x.T),my=ramp.Average(x=>cpu?x.C:x.G);
            double xx=0,xy=0,yy=0;
            foreach(var pt in ramp){double x=pt.T-mx,y=(cpu?pt.C:pt.G)-my;xx+=x*x;xy+=x*y;yy+=y*y;}
            if(xx<=0||yy<=0||xy>=0||xy*xy/(xx*yy)<0.9)return 0;
            return -xy/xx;
        }
        public string Observe(int observed,double tick,int cpu,int gpu,int? temp=null,double? load=null,int power=-1) {
            Changed=false;
            if(mode==0)return null;
            if(tick<start||tick-start>60||cpu<0||gpu<0||observed!=mode){mode=0;return null;}
            if(mode==2){
                if(cpu<5000||gpu<5000)belowThreshold=tick-start;
                if(initialCpu>=0&&cpuRise<0&&cpu>=initialCpu+300)cpuRise=tick-start;
                if(initialGpu>=0&&gpuRise<0&&gpu>=initialGpu+300)gpuRise=tick-start;
                if(cpu5000<0&&cpu>=5000)cpu5000=tick-start;if(gpu5000<0&&gpu>=5000)gpu5000=tick-start;
                if(cpuNear<0&&cpu>=7000)cpuNear=tick-start;if(gpuNear<0&&gpu>=6700)gpuNear=tick-start;
                if(cpu>=5000&&gpu>=5000&&points.Count==0){
                    points.Add(new Point{T=tick,C=cpu,G=gpu});
                    double latency=tick-start;
                    if(initialCpu>=0&&initialGpu>=0&&initialCpu<5000&&initialGpu<5000&&Valid(latency,0.5,15)){Response=.8*Response+.2*latency;Changed=true;}
                    string result="MAX;"+F(latency)+";"+cpu+"/"+gpu+";"+initialCpu+"/"+initialGpu+";"+F(Response);
                    if(cpuNear>=0&&gpuNear>=0){mode=0;result+=";RAMP;"+F(cpuRise)+"/"+F(gpuRise)+";"+F(cpu5000)+"/"+F(gpu5000)+";"+F(cpuNear)+"/"+F(gpuNear);}
                    return result+";bound="+F(belowThreshold)+"/"+F(latency);
                }
                if(cpuNear>=0&&gpuNear>=0){mode=0;return "RAMP;"+F(cpuRise)+"/"+F(gpuRise)+";"+F(cpu5000)+"/"+F(gpu5000)+";"+F(cpuNear)+"/"+F(gpuNear)+";"+F(cpuRise>=0&&cpu5000>cpuRise?(5000-initialCpu-300)/(cpu5000-cpuRise):Double.NaN)+"/"+F(gpuRise>=0&&gpu5000>gpuRise?(5000-initialGpu-300)/(gpu5000-gpuRise):Double.NaN);}
                return null;
            }
            if(points.Count>0){
                var prior=points[points.Count-1];double dt=tick-prior.T;
                if(dt<=0)return null;
                if(dt>4||cpu>prior.C+350||gpu>prior.G+350){mode=0;return "AUTO;cens";}
                stable=Math.Abs(cpu-prior.C)/dt<=150&&Math.Abs(gpu-prior.G)/dt<=150?stable+1:0;
            }
            points.Add(new Point{T=tick,C=cpu,G=gpu});
            if(points.Count>=64){mode=0;return "AUTO;cens";}
            if(stable<3||points.Count<7)return null;
            mode=0;
            var tail=points.Skip(points.Count-3).ToArray();
            double cf=tail.Average(x=>x.C),gf=tail.Average(x=>x.G);
            var ramp=points.Take(points.Count-3).ToArray();
            double rc=Rate(ramp,true),rg=Rate(ramp,false);
            if(initialCpu-cf<1000||initialGpu-gf<1000||!Valid(cf,0,5000)||!Valid(gf,0,5000)||!Valid(rc,100,500)||!Valid(rg,100,500))
                return "AUTO;cens";
            CpuRate=.8*CpuRate+.2*rc;GpuRate=.8*GpuRate+.2*rg;CpuFloor=cf;GpuFloor=gf;Changed=true;
            int bin=Bin(temp,load,power);if(bin>=0){double a=binCount[bin]==0?1:.25;cpuBins[bin]+=a*(cf-cpuBins[bin]);gpuBins[bin]+=a*(gf-gpuBins[bin]);binCount[bin]=Math.Min(100000,binCount[bin]+1);}
            return "AUTO;"+F(tick-start)+";"+F(rc)+"/"+F(rg)+";"+F(cf)+"/"+F(gf)+";"+F(CpuRate)+"/"+F(GpuRate)+";"+bin;
        }
    }

}
