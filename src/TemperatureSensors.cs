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
    static class IndependentTemperatures {
        const string Missing = "Não disponível";
        const string IntelInstance = @"PCI\VEN_8086&DEV_A71D&SUBSYS_171E1025&REV_00\3&11583659&0&20_5";
        static long lastThermalStart;
        public static double CpuReadMs {get;private set;}
        public static double GpuReadMs {get;private set;}
        static bool lastNvmlAllowed;
        static long passiveD0Since=-1,nextPassiveGpu,passiveGpuTick;
        static long nextComparison;
        static bool comparisonSlow;
        public static string GpuComparison {get;private set;}
        internal static bool CanCompare(bool allowed,int power,int? cpu,int? gpu,double ageMs){
            return allowed&&power==0&&cpu.HasValue&&cpu.Value>0&&cpu.Value<70&&gpu.HasValue&&gpu.Value>0&&gpu.Value<65&&ageMs>=0&&ageMs<=100;
        }
        internal static bool ValidComparison(int before,int after,int? nvml,int? deci,double ms){
            return before==0&&after==0&&nvml.HasValue&&nvml.Value>=1&&nvml.Value<=125&&deci.HasValue&&deci.Value>=10&&deci.Value<=1250&&ms>=0&&ms<=250;
        }
        static int? NumericTemperature(string value){int n;return value!=null&&Int32.TryParse(value.Split(' ')[0],out n)?(int?)n:null;}
        static void CompareWindows(bool allowed){
            long start=Now;
            if(comparisonSlow||start<nextComparison||GpuTick<=0||!CanCompare(allowed,GpuPower,NumericTemperature(cpuValue),NumericTemperature(gpuValue),(start-GpuTick)*1000.0/System.Diagnostics.Stopwatch.Frequency))return;
            nextComparison=start+Seconds(60);
            int before=GpuPowerState.Read();if(before!=0)return;
            int? wddm=null;int after=-1;
            try{wddm=WindowsGpuTemperature.Read();after=GpuPowerState.Read();}catch(Exception ex){DiagnosticLog.Write("GPU_TEMP_COMPARE_ERROR",ex.GetType().Name);}
            double queryMs=(Now-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            double pairMs=(Now-GpuTick)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            if(queryMs>250)comparisonSlow=true;
            int? nvml=NumericTemperature(gpuValue);
            if(!ValidComparison(before,after,nvml,wddm,pairMs)){
                GpuComparison="Comparação Windows indisponível ou não simultânea";
                DiagnosticLog.Write("GPU_TEMP_COMPARE","invalid;"+DiagnosticLog.CompactNumber(pairMs)+";"+before+";"+after);
                return;
            }
            double windows=wddm.Value/10.0,delta=nvml.Value-windows;
            GpuComparison="NVML "+nvml.Value+" °C / Windows "+windows.ToString("0.0",CultureInfo.CurrentCulture)+" °C (última comparação "+DateTime.Now.ToString("HH:mm:ss")+")";
            DiagnosticLog.Write("GPU_TEMP_COMPARE",nvml.Value+";"+wddm.Value+";"+DiagnosticLog.CompactNumber(delta)+";"+DiagnosticLog.CompactNumber(pairMs));
        }
        public static long GpuTick {get;private set;}
        static string passiveGpuValue=Missing,passiveGpuStatus="";
        internal static string PassiveStatus(string source,string value,long tick) {
            return source+(value!=Missing && tick>0 ? "; leitura passiva recente" : "; sem amostra passiva válida");
        }
        static long dormantSince=-1,lastPowerTick=-1,lastDirectGpuTick=-1;
        static int lastDirectGpu=-1;
        public static bool GpuDormant {get;private set;}
        public static int GpuPower {get;private set;}
        public static long SampleTick { get; private set; }
        static string cpuValue=Missing, gpuValue=Missing;
        public static string CpuStatus { get; private set; }
        public static string GpuStatus { get; private set; }
        static long Now { get { return System.Diagnostics.Stopwatch.GetTimestamp(); } }
        static long Seconds(int n) { return n*System.Diagnostics.Stopwatch.Frequency; }
        static string Format(double n) {
            return Double.IsNaN(n)||Double.IsInfinity(n)||n<1||n>125 ? Missing : ((int)Math.Round(n,MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture)+" °C";
        }
        internal static string ReadCpu(int timeoutMs=3000) {
            try {
                int matches=0;
                string value=Missing;
                // Same class used by Get-CimInstance in the successful PowerShell test.
                using(var search=new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM EsifDeviceInformation")) {
                    search.Options.Timeout=TimeSpan.FromMilliseconds(timeoutMs);
                    using(var items=search.Get()) {
                        foreach(ManagementObject item in items) using(item) {
                            if(!String.Equals(item["InstanceName"] as string,IntelInstance,StringComparison.OrdinalIgnoreCase))continue;
                            matches++;
                            if(!(item["Active"] is bool)||!(bool)item["Active"])continue;
                            object raw=item["Temperature"];
                            // Accept numeric WMI types only; no guessed values or unit conversion.
                            if(raw is byte || raw is sbyte || raw is short || raw is ushort || raw is int || raw is uint || raw is long || raw is ulong || raw is float || raw is double)
                                value=Format(Convert.ToDouble(raw,CultureInfo.InvariantCulture));
                        }
                    }
                }
                if(matches==1 && value!=Missing) {
                    CpuStatus="Intel ESIF — sensor 5 (provável CPU; CPU Package não confirmado).";
                    return value;
                }
                CpuStatus="Intel ESIF: sensor 5 indisponível, inativo ou ambíguo.";
            } catch(Exception ex) {
                CpuStatus="Intel ESIF: "+ex.GetBaseException().Message;
            }
            return Missing;
        }
        public static void Close() { NvidiaTemperature.CloseSession();cpuValue=gpuValue=Missing;lastThermalStart=0;SampleTick=0;CpuStatus=GpuStatus=null;GpuDormant=false;GpuPower=-1;dormantSince=lastPowerTick=lastDirectGpuTick=-1;lastDirectGpu=-1;passiveD0Since=-1;nextPassiveGpu=0;passiveGpuValue=Missing;passiveGpuStatus="";GpuTick=passiveGpuTick=0;nextComparison=0;comparisonSlow=false;GpuComparison=null;GpuPowerState.Reset(); }
        public static void ReadInto(string[] values,bool allowNvml,bool reuseNvml=false,bool splitCpu=false,int thermalPeriod=1000,bool compareGpu=false) {
            long now=Now;
            if(!allowNvml||!reuseNvml)NvidiaTemperature.CloseSession();
            long requested=lastThermalStart+(long)(Math.Max(250,thermalPeriod)*System.Diagnostics.Stopwatch.Frequency/1000.0);
            if(allowNvml||lastThermalStart==0||now>=requested || allowNvml!=lastNvmlAllowed) {
                lastThermalStart=now;
                bool changed=allowNvml!=lastNvmlAllowed;
                lastNvmlAllowed=allowNvml;
                if(changed){passiveD0Since=-1;nextPassiveGpu=0;passiveGpuValue=Missing;passiveGpuStatus="";GpuTick=passiveGpuTick=0;}
                // Thermal providers are sampled at most once per second.
                // Independent CPU provider may run separately only for a qualified automatic trial.
                // Full batch is still joined before any safety decision or firmware write.
                Task cpuTask=null;
                Action readCpu=delegate{long cpuStart=Now;cpuValue=ReadCpu();SampleTick=Now;CpuReadMs=(SampleTick-cpuStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;};
                long gpuStart=Now,powerTick=0;
                if(splitCpu&&allowNvml){
                    GpuPower=GpuPowerState.Read();powerTick=Now;
                    if(GpuPower==0)cpuTask=Task.Run(readCpu);
                    else{readCpu();gpuStart=Now;GpuPower=GpuPowerState.Read();powerTick=Now;}
                }else{readCpu();gpuStart=Now;GpuPower=GpuPowerState.Read();powerTick=Now;}
                try{
                if(GpuPower!=0)NvidiaTemperature.CloseSession();
                // Do not classify missing temperatures or 0% utilization as a sleeping GPU.
                if(lastPowerTick<0||powerTick-lastPowerTick>Seconds(4)) {
                    dormantSince=-1;lastDirectGpuTick=-1;lastDirectGpu=-1;
                }
                if(GpuPower!=3)dormantSince=-1;
                if(GpuPower==3&&dormantSince<0)dormantSince=powerTick;
                lastPowerTick=powerTick;
                bool recentDirect=lastDirectGpuTick>=0&&powerTick>=lastDirectGpuTick&&powerTick-lastDirectGpuTick<=Seconds(30);
                bool recentCool=recentDirect&&lastDirectGpu<=50&&powerTick-lastDirectGpuTick<=Seconds(20);
                bool recentWarm=recentDirect&&lastDirectGpu>55;
                bool sustained=GpuPower==3&&dormantSince>=0&&powerTick-dormantSince>=Seconds(15);
                // During D0->D3, a recent independent cool reading bridges the verification window.
                // No cached temperature is shown as current; any unknown/D0 without a real reading remains conservative.
                GpuDormant=GpuPower==3&&!recentWarm&&(sustained||recentCool);
                gpuValue=Missing;GpuTick=0;
                bool directRead=false;
                if(GpuPower!=0){GpuComparison=null;passiveD0Since=-1;nextPassiveGpu=0;passiveGpuValue=Missing;passiveGpuStatus="";passiveGpuTick=0;}
                if(GpuPower==3) {
                    GpuStatus=GpuDormant?(sustained?"Windows PnP: D3 sustentado; sem leitura térmica":"Windows PnP: D3 + leitura independente recente <=50 C; sem leitura atual"):"Windows PnP: D3 em verificação";
                } else if(GpuPower==0) {
                    if(passiveD0Since<0)passiveD0Since=powerTick;
                    // Do not enumerate graphics adapters immediately at startup in passive mode.
                    if(!allowNvml&&powerTick-passiveD0Since<Seconds(2)) {
                        GpuStatus="D0 em verificação (consulta gráfica adiada)";
                    } else if(!allowNvml&&powerTick<nextPassiveGpu) {
                        gpuValue=passiveGpuValue;GpuTick=passiveGpuTick;
                        GpuStatus=PassiveStatus(passiveGpuStatus,gpuValue,GpuTick);
                    } else {
                        directRead=true;
                        // Compare modes with the same NVIDIA sensor when on AC and D0 is established.
                        // Passive readings remain throttled (5 s); never query NVML for D3/unknown.
                        GpuStatus="GPU sem leitura";
                        bool passiveNvml=!allowNvml&&powerTick-passiveD0Since>=Seconds(2)&&SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online;
                        if(allowNvml||passiveNvml) {
                            try {
                                int? t=NvidiaTemperature.Read(allowNvml&&reuseNvml);
                                gpuValue=t.HasValue?Format(t.Value):Missing;
                                if(gpuValue!=Missing)GpuTick=NvidiaTemperature.TemperatureTick;
                                GpuStatus=gpuValue!=Missing?"NVIDIA NVML / RTX 4060":"NVML: "+NvidiaTemperature.LastStatus;
                            } catch(Exception ex){GpuStatus="NVML: "+ex.GetBaseException().Message;}
                        }
                        if(gpuValue==Missing&&GpuPowerState.Read()==0) {
                            try {
                                int? temp=WindowsGpuTemperature.Read();long measured=Now;
                                gpuValue=temp.HasValue?Format(temp.Value/10.0):Missing;
                                if(gpuValue!=Missing)GpuTick=measured;
                                GpuStatus=gpuValue==Missing?GpuStatus+"; D3DKMT: "+WindowsGpuTemperature.LastStatus:"D3DKMT / NVIDIA";
                            } catch(Exception ex){GpuStatus+="; D3DKMT: "+ex.GetBaseException().Message;}
                        }
                        if(gpuValue==Missing)GpuTick=0;
                        // A paired WDDM reading is diagnostic only: no change to the NVML value,
                        // no new NVML session, no query in D3/unknown, no comparison during acquisition trials.
                        if(!splitCpu&&GpuStatus.StartsWith("NVIDIA NVML",StringComparison.Ordinal))CompareWindows(compareGpu);
                        if(!allowNvml){passiveGpuValue=gpuValue;passiveGpuStatus=GpuStatus;passiveGpuTick=GpuTick;nextPassiveGpu=Now+Seconds(5);}
                    }
                } else {GpuStatus="Estado de energia desconhecido; consulta gráfica evitada";}
                if(GpuPower==0) {
                    int direct;
                    if(directRead){
                        if(gpuValue!=Missing&&Int32.TryParse(gpuValue.Split(' ')[0],out direct)) {lastDirectGpu=direct;lastDirectGpuTick=GpuTick;}
                        else {lastDirectGpu=-1;lastDirectGpuTick=-1;}
                    }
                } else if(GpuPower!=3) {lastDirectGpu=-1;lastDirectGpuTick=-1;}
                GpuReadMs=(Now-gpuStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                // Source state is recorded once per transition by LogBatch; temperature remains in every SAMPLE.
                }finally{if(cpuTask!=null)cpuTask.GetAwaiter().GetResult();}
            }
            values[0]=cpuValue;values[1]=gpuValue;
        }
    }
    // Microsoft WDDM / D3DKMT. No NVIDIA SDK, rendering device or fan writes.
    static class WindowsGpuTemperature {
        public static string LastStatus {get;private set;}
        [StructLayout(LayoutKind.Sequential)] struct AdapterInfo {public uint Handle, LuidLow;public int LuidHigh;public uint Sources, MoveRegions;}
        [StructLayout(LayoutKind.Sequential)] struct EnumAdapters {public uint Count;public IntPtr Adapters;}
        [StructLayout(LayoutKind.Sequential)] struct QueryInfo {public uint Handle, Type;public IntPtr Data;public uint Size;}
        [StructLayout(LayoutKind.Sequential)] struct CloseInfo {public uint Handle;}
        [StructLayout(LayoutKind.Sequential)] struct PhysicalCount {public uint Count;}
        [StructLayout(LayoutKind.Sequential)] struct DeviceIds {public uint Index, Vendor, Device, SubVendor, SubSystem, Revision, Bus;}
        [StructLayout(LayoutKind.Sequential,Pack=8)] struct PerfData {
            public uint Index;
            public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOC, MemoryBandwidth, PCIEBandwidth;
            public uint FanRPM, Power, Temperature;
            public byte PowerStateOverride;
        }
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref EnumAdapters info);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QueryInfo info);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref CloseInfo info);
        static bool Query<T>(uint handle,uint type,ref T value) where T:struct {
            int size=Marshal.SizeOf(typeof(T));IntPtr p=Marshal.AllocHGlobal(size);
            try {
                Marshal.StructureToPtr(value,p,false);
                var q=new QueryInfo{Handle=handle,Type=type,Data=p,Size=(uint)size};
                int rc=D3DKMTQueryAdapterInfo(ref q);
                if(rc!=0){LastStatus="query "+type+" NTSTATUS=0x"+unchecked((uint)rc).ToString("X8");return false;}
                value=(T)Marshal.PtrToStructure(p,typeof(T));return true;
            }finally{Marshal.FreeHGlobal(p);}
        }
        // Adapter identity only; no rendering device or GPU performance query.
        internal static string IntelEnginePrefix() {
            if(Marshal.SizeOf(typeof(AdapterInfo))!=20)return null;
            var e=new EnumAdapters();int rc=D3DKMTEnumAdapters2(ref e);
            if((rc!=0&&unchecked((uint)rc)!=0xC0000023u)||e.Count==0||e.Count>64)return null;
            uint capacity=e.Count,opened=0;int stride=Marshal.SizeOf(typeof(AdapterInfo));
            IntPtr p=Marshal.AllocHGlobal(checked((int)capacity*stride));
            try {
                e.Adapters=p;if(D3DKMTEnumAdapters2(ref e)!=0)return null;
                opened=Math.Min(e.Count,capacity);string prefix=null;int found=0;
                for(int i=0;i<opened;i++){
                    var a=(AdapterInfo)Marshal.PtrToStructure(IntPtr.Add(p,i*stride),typeof(AdapterInfo));
                    var count=new PhysicalCount();
                    if(a.Handle==0||!Query(a.Handle,30,ref count)||count.Count==0||count.Count>16)continue;
                    for(uint j=0;j<count.Count;j++){
                        var ids=new DeviceIds{Index=j};
                        if(!Query(a.Handle,31,ref ids)||ids.Vendor!=0x8086)continue;
                        found++;prefix=String.Format(CultureInfo.InvariantCulture,"luid_0x{0:x8}_0x{1:x8}_phys_{2}_eng_",unchecked((uint)a.LuidHigh),a.LuidLow,j);
                    }
                }
                return found==1?prefix:null;
            }finally{
                for(int i=0;i<opened;i++){
                    var a=(AdapterInfo)Marshal.PtrToStructure(IntPtr.Add(p,i*stride),typeof(AdapterInfo));
                    if(a.Handle!=0){var close=new CloseInfo{Handle=a.Handle};D3DKMTCloseAdapter(ref close);}
                }
                Marshal.FreeHGlobal(p);
            }
        }
        public static int? Read() {
            // Refuse mismatched ABI, rather than pass an incorrect buffer to the driver.
            LastStatus="sem adaptador NVIDIA válido";
            if(Marshal.SizeOf(typeof(PerfData))!=64 || Marshal.OffsetOf(typeof(PerfData),"Temperature").ToInt32()!=56 || Marshal.SizeOf(typeof(AdapterInfo))!=20){LastStatus="ABI incompatível";return null;}
            var e=new EnumAdapters();
            int rc=D3DKMTEnumAdapters2(ref e);
            if((rc!=0 && unchecked((uint)rc)!=0xC0000023u) || e.Count==0 || e.Count>64){LastStatus="enum inicial NTSTATUS=0x"+unchecked((uint)rc).ToString("X8")+" count="+e.Count;return null;}
            uint capacity=e.Count;int stride=Marshal.SizeOf(typeof(AdapterInfo));
            IntPtr p=Marshal.AllocHGlobal(checked((int)capacity*stride));
            uint opened=0;
            try {
                e.Adapters=p;
                rc=D3DKMTEnumAdapters2(ref e);
                if(rc!=0){LastStatus="enum final NTSTATUS=0x"+unchecked((uint)rc).ToString("X8");return null;}
                opened=Math.Min(e.Count,capacity);
                int found=0;int? temperature=null;
                for(int i=0;i<opened;i++) {
                    var a=(AdapterInfo)Marshal.PtrToStructure(IntPtr.Add(p,i*stride),typeof(AdapterInfo));
                    if(a.Handle==0)continue;
                    var count=new PhysicalCount();
                    if(!Query(a.Handle,30,ref count)||count.Count==0||count.Count>16)continue;
                    for(uint j=0;j<count.Count;j++) {
                        var ids=new DeviceIds{Index=j};
                        if(!Query(a.Handle,31,ref ids)||ids.Vendor!=0x10DE)continue;
                        found++;
                        var perf=new PerfData{Index=j};
                        if(Query(a.Handle,62,ref perf)) {
                            LastStatus="NVIDIA tempDeciC="+perf.Temperature+" powerOverride="+perf.PowerStateOverride;
                            if(perf.PowerStateOverride==1&&perf.Temperature>=10&&perf.Temperature<=1250)temperature=(int)perf.Temperature;
                        }
                    }
                }
                // Never substitute the Intel iGPU or choose an ambiguous NVIDIA adapter.
                if(found!=1)LastStatus="adaptadores NVIDIA identificados="+found+"; "+LastStatus;
                return found==1?temperature:null;
            }finally {
                for(int i=0;i<opened;i++) {
                    var a=(AdapterInfo)Marshal.PtrToStructure(IntPtr.Add(p,i*stride),typeof(AdapterInfo));
                    if(a.Handle!=0){var close=new CloseInfo{Handle=a.Handle};D3DKMTCloseAdapter(ref close);}
                }
                Marshal.FreeHGlobal(p);
            }
        }
    }

    // NVIDIA Management Library already supplied by the installed display driver.
    // Read-only, no downloads, no changes to GPU clocks or power settings.
    static class NvidiaTemperature {
        public static string LastStatus {get;private set;}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr LoadLibraryEx(string name,IntPtr file,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr module,string name);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Simple();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Count(out uint count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Handle(uint index,out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Ansi)] delegate int Name(IntPtr device,StringBuilder name,uint length);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Temperature(IntPtr device,uint sensor,out uint temp);
        [StructLayout(LayoutKind.Sequential)] struct Utilization { public uint Gpu,Memory; }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int UtilizationQuery(IntPtr device,out Utilization rates);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int PowerQuery(IntPtr device,out uint milliwatts);
        static readonly object sessionGate=new object();
        static IntPtr sessionModule,sessionDevice;
        static Simple sessionShutdown;
        static Temperature sessionTemperature;
        static long sessionStarted,lastSessionUse;
        static bool sessionInitialized;
        static readonly System.Threading.Timer idleClose=new System.Threading.Timer(delegate(object unused){
            lock(sessionGate){
                if(sessionModule==IntPtr.Zero)return;
                double remaining=Math.Min(2500-Elapsed(lastSessionUse),5000-Elapsed(sessionStarted));
                if(remaining<=0)CloseSessionLocked();
                else idleClose.Change(Math.Max(1,(int)Math.Ceiling(remaining)),Timeout.Infinite);
            }
        },null,Timeout.Infinite,Timeout.Infinite);
        public static long TemperatureTick {get;private set;}
        static double Elapsed(long start){return (System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;}
        static long Now(){return System.Diagnostics.Stopwatch.GetTimestamp();}
        static readonly System.Collections.Generic.Dictionary<string,double[]> stageStats=new System.Collections.Generic.Dictionary<string,double[]>();
        static long nextStageSummary;
        static void Stage(string name,long start){double ms=Elapsed(start);double[] a;if(!stageStats.TryGetValue(name,out a)){a=new double[3];stageStats[name]=a;}a[0]++;a[1]+=ms;a[2]=Math.Max(a[2],ms);if(ms>=50)DiagnosticLog.Write("NVML_STAGE",name+";"+DiagnosticLog.CompactNumber(ms));
            if(Now()>=nextStageSummary){nextStageSummary=Now()+60L*System.Diagnostics.Stopwatch.Frequency;DiagnosticLog.Write("NVML_SUMMARY",String.Join(";",stageStats.OrderBy(x=>x.Key).Select(x=>x.Key+","+x.Value[0]+","+DiagnosticLog.CompactNumber(x.Value[1])+","+DiagnosticLog.CompactNumber(x.Value[2])).ToArray()));stageStats.Clear();}
        }
        static long nextLoadLog,loadTick,nextInitRetry,dashboardLoadTick;
        static double? dashboardLoad;
        internal static double? RecentDashboardLoad(int power,bool independent,bool smart,out long tick){
            long now=Now();
            if(power!=0||!independent){dashboardLoadTick=0;dashboardLoad=null;}
            double age=(now-dashboardLoadTick)/(double)System.Diagnostics.Stopwatch.Frequency;
            bool valid=dashboardLoadTick>0&&DashboardLoadFresh(age,smart)&&dashboardLoad.HasValue;
            tick=valid?dashboardLoadTick:0;return valid?dashboardLoad:null;
        }
        internal static bool DashboardLoadFresh(double age,bool smart){return age>=0&&age<=(smart?2.5:6.5);}
        static double? cachedLoad,cachedWatts;
        internal static void GetRecentLoad(int power,bool independent,out double? load,out double? watts){
            long age=System.Diagnostics.Stopwatch.GetTimestamp()-loadTick;
            bool valid=power==0&&independent&&loadTick>0&&age>=0&&age<=12L*System.Diagnostics.Stopwatch.Frequency;
            load=valid?cachedLoad:null;watts=valid?cachedWatts:null;
            if(power!=0||!independent){loadTick=0;cachedLoad=cachedWatts=null;}
        }
        static void LogLoad(IntPtr module,IntPtr device) {
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            bool log=now>=nextLoadLog;
            if(!log&&dashboardLoadTick>0&&now-dashboardLoadTick<System.Diagnostics.Stopwatch.Frequency)return;
            if(log)nextLoadLog=now+10*System.Diagnostics.Stopwatch.Frequency;
            string load="?",memory="?",power="?";
            long step=Now();
            try {
                Utilization rates;
                if(Function<UtilizationQuery>(module,"nvmlDeviceGetUtilizationRates")(device,out rates)==0&&rates.Gpu<=100&&rates.Memory<=100) {
                    load=rates.Gpu.ToString(CultureInfo.InvariantCulture);memory=rates.Memory.ToString(CultureInfo.InvariantCulture);
                }
            }catch(Exception){}finally{Stage("util",step);}
            double dashboardValue;dashboardLoad=Double.TryParse(load,NumberStyles.Float,CultureInfo.InvariantCulture,out dashboardValue)?(double?)dashboardValue:null;
            dashboardLoadTick=now;
            // The extra utilisation sample is presentation-only. Preserve previous
            // 10-second load/power cache and log cadence for thermal policy.
            if(!log)return;
            step=Now();
            try {
                uint mw;
                if(Function<PowerQuery>(module,"nvmlDeviceGetPowerUsage")(device,out mw)==0&&mw<=300000)power=(mw/1000.0).ToString("0.0",CultureInfo.InvariantCulture);
            }catch(Exception){}finally{Stage("power",step);}
            double value;cachedLoad=Double.TryParse(load,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?(double?)value:null;
            cachedWatts=Double.TryParse(power,NumberStyles.Float,CultureInfo.InvariantCulture,out value)?(double?)value:null;loadTick=now;
            DiagnosticLog.Write("GPU_LOAD",load+","+memory+","+power);
        }
        static T Function<T>(IntPtr module,string name) where T:class {
            IntPtr p=GetProcAddress(module,name);
            if(p==IntPtr.Zero)throw new EntryPointNotFoundException(name);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
        }
        static bool Ok(int code,string operation) {
            if(code==0)return true;
            LastStatus=operation+" retorno="+code;return false;
        }
        static void CloseSessionLocked(){
            idleClose.Change(Timeout.Infinite,Timeout.Infinite);
            IntPtr module=sessionModule;Simple shutdown=sessionShutdown;bool initialized=sessionInitialized;
            sessionModule=sessionDevice=IntPtr.Zero;sessionShutdown=null;sessionTemperature=null;sessionInitialized=false;
            if(module==IntPtr.Zero)return;
            long step=Now();
            try{if(initialized&&shutdown!=null)shutdown();}catch(Exception ex){DiagnosticLog.Write("NVML_CLOSE_ERROR",ex.GetType().Name);}
            finally{Stage("shutdown",step);step=Now();FreeLibrary(module);Stage("free",step);}
        }
        public static void CloseSession(){lock(sessionGate)CloseSessionLocked();}
        static bool OpenSession(){
            LastStatus="nvml.dll não encontrada nos diretórios oficiais";
            string[] paths={Path.Combine(Environment.SystemDirectory,"nvml.dll"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvml.dll")};
            long step=Now();
            foreach(string path in paths){
                if(!File.Exists(path))continue;
                sessionModule=LoadLibraryEx(path,IntPtr.Zero,0x900u);
                if(sessionModule!=IntPtr.Zero)break;
                LastStatus="LoadLibraryEx erro="+Marshal.GetLastWin32Error();
            }
            Stage("load",step);
            if(sessionModule==IntPtr.Zero)return false;
            var init=Function<Simple>(sessionModule,"nvmlInit_v2");
            sessionShutdown=Function<Simple>(sessionModule,"nvmlShutdown");
            step=Now();int rc=init();Stage("init",step);
            if(!Ok(rc,"nvmlInit_v2"))return false;sessionInitialized=true;
            step=Now();
            var count=Function<Count>(sessionModule,"nvmlDeviceGetCount_v2");
            var handle=Function<Handle>(sessionModule,"nvmlDeviceGetHandleByIndex_v2");
            var name=Function<Name>(sessionModule,"nvmlDeviceGetName");
            try{
                uint n;if(!Ok(count(out n),"nvmlDeviceGetCount_v2"))return false;
                if(n!=1){LastStatus="número de GPUs NVIDIA diferente de 1: "+n;return false;}
                if(!Ok(handle(0,out sessionDevice),"nvmlDeviceGetHandleByIndex_v2")||sessionDevice==IntPtr.Zero)return false;
                var label=new StringBuilder(128);
                if(!Ok(name(sessionDevice,label,(uint)label.Capacity),"nvmlDeviceGetName"))return false;
                if(label.ToString().IndexOf("RTX 4060",StringComparison.OrdinalIgnoreCase)<0){LastStatus="GPU não corresponde à RTX 4060 esperada";return false;}
                sessionTemperature=Function<Temperature>(sessionModule,"nvmlDeviceGetTemperature");
                sessionStarted=Now();return true;
            }finally{Stage("identify",step);}
        }
        public static int? Read(bool reuse=false){
            lock(sessionGate){
                TemperatureTick=0;bool keep=false;
                try{
                    if(!reuse||(sessionModule!=IntPtr.Zero&&Elapsed(sessionStarted)>=5000))CloseSessionLocked();
                    // Reconfirm D0 before reusing or opening a library session.
                    long powerStart=Now();int beforePower=GpuPowerState.Read();Stage("pnp_before",powerStart);
                    if(beforePower!=0){LastStatus="D0 não confirmado";return null;}
                    if(sessionModule==IntPtr.Zero){
                        if(Now()<nextInitRetry){LastStatus="NVML em espera após falha; D3DKMT disponível como alternativa";return null;}
                        if(!OpenSession()){nextInitRetry=Now()+5L*System.Diagnostics.Stopwatch.Frequency;return null;}
                        nextInitRetry=0;
                    }
                    long step=Now();uint t;int rc=sessionTemperature(sessionDevice,0,out t);long measured=Now();Stage("temp",step);
                    if(!Ok(rc,"nvmlDeviceGetTemperature")||t<1||t>125){if(rc==0)LastStatus="temperatura inválida="+t;return null;}
                    TemperatureTick=measured;LogLoad(sessionModule,sessionDevice);
                    powerStart=Now();int afterPower=GpuPowerState.Read();Stage("pnp_after",powerStart);
                    if(afterPower!=0){TemperatureTick=0;LastStatus="D0 perdido durante leitura";return null;}
                    LastStatus="RTX 4060 "+t+" °C";keep=reuse;
                    return (int)t;
                }catch(Exception){if(sessionModule==IntPtr.Zero||sessionDevice==IntPtr.Zero)nextInitRetry=Now()+5L*System.Diagnostics.Stopwatch.Frequency;throw;}
                finally{
                    if(!keep)CloseSessionLocked();
                    else{lastSessionUse=Now();double remaining=Math.Min(2500,5000-Elapsed(sessionStarted));if(remaining<=0)CloseSessionLocked();else idleClose.Change(Math.Max(1,(int)Math.Ceiling(remaining)),Timeout.Infinite);}
                }
            }
        }
    }

}
