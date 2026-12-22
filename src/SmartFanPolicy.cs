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
    // Pure gate: three distinct contiguous valid readings in the same native mode.
    sealed class SmartRecoveryGate {
        public bool Pending {get;private set;}
        public int Attempts {get;private set;}
        public int Samples {get;private set;}
        double last=-1;
        ulong mode;
        public bool Arm(ulong expected){
            if(Attempts>=3)return false;
            Attempts++;Pending=true;mode=expected;Samples=0;last=-1;return true;
        }
        public bool Observe(bool valid,ulong observed,double tick){
            if(!Pending)return false;
            if(!valid||observed!=mode||!(tick>0)||Double.IsInfinity(tick)){Samples=0;last=-1;return false;}
            if(tick<=last)return false;
            Samples=last<0||tick-last>3.5?1:Math.Min(3,Samples+1);last=tick;
            return Samples>=3;
        }
        public void Cancel(){Pending=false;Samples=0;last=-1;}
        public void Reset(){Cancel();Attempts=0;}
    }

    sealed class SmartFanPolicy {
        public const double FreshSeconds=5;
        public readonly ContinuousThermalShadow Shadow=new ContinuousThermalShadow();
        public readonly FanMotionObserver Motion=new FanMotionObserver();
        public bool ShadowDisabled;
        public int Cpu=100,Gpu=100;
        public double LastSample=-1,LastChange=-1,CoolSince=-1, CpuCoolSince=-1,GpuCoolSince=-1;
        public double AutoSince=-1,IdleSince=-1,WarmSince=-1,HotSince=-1,VeryHotSince=-1;
        public void ObserveHeat(int? cpu,double sample,bool reset) {
            if(reset)HotSince=VeryHotSince=-1;
            if(!cpu.HasValue||cpu.Value<85)HotSince=-1;else if(HotSince<0)HotSince=sample;
            if(!cpu.HasValue||cpu.Value<90)VeryHotSince=-1;else if(VeryHotSince<0)VeryHotSince=sample;
        }
        public string EmergencyReason(int? cpu,int? gpu,bool fresh,double sample,bool nativeAuto) {
            if(!fresh||!cpu.HasValue)return "sensor Intel indisponível/desatualizado";
            if(gpu.HasValue&&gpu.Value>=78)return "GPU >=78 C";
            if(cpu.Value>=95)return "Intel >=95 C";
            // In native Auto, let the OEM curve respond to brief ESIF bursts.
            if(!nativeAuto&&cpu.Value>=90&&VeryHotSince>=0&&sample-VeryHotSince>=1)return "Intel >=90 C sustentado 1 s";
            if(cpu.Value>=85&&HotSince>=0&&sample-HotSince>=3)return "Intel >=85 C sustentado 3 s";
            return "";
        }
        // Fast handoff to OEM Auto after a brief, noncritical CPU-only reinforcement.
        // Never applies to Max; uncertain data or a sustained episode disables this path.
        double briefStart=-1,briefLast=-1,briefCoolSince=-1;
        int briefPeak,briefPrevious,briefCoolSamples;
        public string BriefContext {get;private set;}
        public void ForgetBriefContext(){BriefContext=null;}
        public void BeginBriefRecovery(double sample,int? cpu,bool dormant,string context=null) {
            CancelBriefRecovery();
            if(!dormant||!cpu.HasValue||cpu.Value>=85)return;
            briefStart=briefLast=sample;briefPeak=briefPrevious=cpu.Value;BriefContext=context;
        }
        public void CancelBriefRecovery(){briefStart=briefLast=briefCoolSince=-1;briefCoolSamples=0;BriefContext=null;}
        public bool ObserveBriefRecovery(double sample,int? cpu,double? load,bool contiguous,bool dormant,bool confirmed,bool learned=false) {
            if(briefStart<0)return false;
            if(!contiguous||!dormant||!cpu.HasValue||cpu.Value>=85||sample-briefStart>15||
                sample-briefLast>3.5||sample<briefLast){CancelBriefRecovery();return false;}
            if(sample==briefLast)return false;
            int previous=briefPrevious;
            briefLast=sample;briefPrevious=cpu.Value;briefPeak=Math.Max(briefPeak,cpu.Value);
            bool cool=confirmed&&load.HasValue&&!Double.IsNaN(load.Value)&&load.Value>=0&&load.Value<=15&&
                briefPeak>=75&&cpu.Value<=68&&briefPeak-cpu.Value>=12&&cpu.Value<=previous+1;
            if(!cool){briefCoolSince=-1;briefCoolSamples=0;return false;}
            if(briefCoolSince<0)briefCoolSince=sample;
            briefCoolSamples++;
            return briefCoolSamples>=(learned?2:3)&&sample-briefCoolSince>=(learned?1:2);
        }
        public double PredictCpuSince=-1;
        public bool VerifyEntry, GpuHotLatched;
        public int CoolSamples;
        double? smoothCpu,smoothGpu,fastCpu;
        public int? HeatFilterCpu {get{return fastCpu.HasValue?(int?)Math.Ceiling(Math.Max(fastCpu.Value,smoothCpu??fastCpu.Value)):null;}}
        public int? FilterCpu { get { return smoothCpu.HasValue?(int?)Math.Ceiling(smoothCpu.Value):null; } }
        public int? FilterGpu { get { return smoothGpu.HasValue?(int?)Math.Ceiling(smoothGpu.Value):null; } }
        public void Filter(int? cpu,int? gpu,double dt,bool reset) {
            double alpha=1-Math.Exp(-Math.Max(0.1,dt)/6.0);
            smoothCpu=!cpu.HasValue?(double?)null:reset||!smoothCpu.HasValue?cpu.Value:smoothCpu.Value+alpha*(cpu.Value-smoothCpu.Value);
            if(!cpu.HasValue)fastCpu=null;
            else if(reset||!fastCpu.HasValue)fastCpu=cpu.Value;
            else {double change=cpu.Value-fastCpu.Value;double tau=change>=10?0.7:change>1?1.5:6;fastCpu+= (1-Math.Exp(-Math.Max(0.1,dt)/tau))*change;}
            smoothGpu=!gpu.HasValue?(double?)null:reset||!smoothGpu.HasValue?gpu.Value:smoothGpu.Value+alpha*(gpu.Value-smoothGpu.Value);
        }
        public void NativeAuto(double now) { NativeMax(now); AutoSince=now; IdleSince=WarmSince=-1; }
        public int BeforeCpuRpm,BeforeGpuRpm,BeforeCpu=100,BeforeGpu=100;
        public bool PendingResponse;
        public int CpuPlateau,GpuPlateau;
        public void Changed(double now,int cpu,int gpu,int cr,int gr) {
            BeforeCpu=Cpu;BeforeGpu=Gpu;BeforeCpuRpm=cr;BeforeGpuRpm=gr;
            PendingResponse=cpu<Cpu||gpu<Gpu;Cpu=cpu;Gpu=gpu;LastChange=now;CoolSince=CpuCoolSince=GpuCoolSince=-1;
        }
        public void NativeMax(double now){CancelBriefRecovery();VerifyEntry=false;CoolSamples=0;IdleSince=WarmSince=HotSince=VeryHotSince=-1;Cpu=Gpu=100;LastChange=now;CoolSince=CpuCoolSince=GpuCoolSince=-1;PendingResponse=false;CpuPlateau=GpuPlateau=0;}
    }

}
