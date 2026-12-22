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
    // Own process only: CPU time, committed private memory and resident working set.
    // CPU seconds are also the exact input to a calibrated energy estimate (J = core-s * W/core).
    // No Windows public API provides trustworthy whole-process joules on every machine.
    sealed class ProcessResourceLog : IDisposable {
        readonly object gate=new object();
        readonly System.Diagnostics.Process process=System.Diagnostics.Process.GetCurrentProcess();
        readonly System.Threading.Timer timer;
        readonly long origin=System.Diagnostics.Stopwatch.GetTimestamp();
        long previous; double previousCpu; ulong? previousCycles;
        bool disposed;
        readonly double calibration=ReadCalibration();
        static double ReadCalibration(){double w;return Double.TryParse(Environment.GetEnvironmentVariable("NITRO_CPU_W_PER_CORE"),NumberStyles.Float,CultureInfo.InvariantCulture,out w)&&w>0&&w<=1000?w:Double.NaN;}
        [DllImport("kernel32.dll")] static extern bool QueryProcessCycleTime(IntPtr processHandle,out ulong cycles);
        internal static double CpuPercent(double cpuSeconds,double wallSeconds,int processors) {
            return cpuSeconds>=0&&wallSeconds>0&&processors>0?100*cpuSeconds/wallSeconds/processors:Double.NaN;
        }
        internal static double EstimateJoules(double cpuSeconds,double calibratedWatts) {
            return cpuSeconds>=0&&calibratedWatts>0&&!Double.IsInfinity(calibratedWatts)?cpuSeconds*calibratedWatts:Double.NaN;
        }
        static string F(double x){return Double.IsNaN(x)||Double.IsInfinity(x)?"?":x.ToString("0.000000",CultureInfo.InvariantCulture);}
        public ProcessResourceLog(){Sample();timer=new System.Threading.Timer(delegate(object unused){Sample();},null,60000,60000);}
        void Sample(){lock(gate){if(disposed)return;try{
            process.Refresh();long tick=System.Diagnostics.Stopwatch.GetTimestamp();
            double elapsed=(tick-origin)/(double)System.Diagnostics.Stopwatch.Frequency;
            double cpu=process.TotalProcessorTime.TotalSeconds, user=process.UserProcessorTime.TotalSeconds,kernel=process.PrivilegedProcessorTime.TotalSeconds;
            double dt=previous>0?(tick-previous)/(double)System.Diagnostics.Stopwatch.Frequency:Double.NaN,delta=previous>0?cpu-previousCpu:Double.NaN;
            int cores=Environment.ProcessorCount;ulong cycles;ulong? current=QueryProcessCycleTime(process.Handle,out cycles)?(ulong?)cycles:null;
            string dc=current.HasValue&&previousCycles.HasValue&&current.Value>=previousCycles.Value?(current.Value-previousCycles.Value).ToString(CultureInfo.InvariantCulture):"?";
            DiagnosticLog.Write("APP_RESOURCE",String.Join(";",new[]{F(elapsed),F(dt),F(cpu),F(user),F(kernel),F(delta),F(CpuPercent(delta,dt,cores)),F(CpuPercent(delta,dt,1)),cores.ToString(CultureInfo.InvariantCulture),process.WorkingSet64.ToString(CultureInfo.InvariantCulture),process.PrivateMemorySize64.ToString(CultureInfo.InvariantCulture),process.PeakWorkingSet64.ToString(CultureInfo.InvariantCulture),GC.GetTotalMemory(false).ToString(CultureInfo.InvariantCulture),current.HasValue?current.Value.ToString(CultureInfo.InvariantCulture):"?",dc,"?"}));
            if(previous>0&&!Double.IsNaN(calibration)&&delta>=0&&dt>0)DiagnosticLog.Write("APP_ENERGY_ESTIMATE",F(calibration)+";"+F(EstimateJoules(delta,calibration))+";"+F(EstimateJoules(delta,calibration)/dt)+";cpu_only");
            previous=tick;previousCpu=cpu;previousCycles=current;
        }catch(Exception ex){DiagnosticLog.Write("APP_RESOURCE_ERROR",ex.GetType().Name);}}}
        public void Dispose(){timer.Dispose();lock(gate){if(disposed)return;Sample();disposed=true;process.Dispose();}}
    }

    // Diagnostic session requested by the user. No network, no machine identifiers beyond model/BIOS.
    static class DiagnosticLog {
        static readonly object Gate=new object();
        static StreamWriter writer;
        static string path;
        static long bytes;
        static string basePath;
        static int part;
        static long segmentEpoch;
        static string[] previousFields;
        static int deltaCount;
        static long lastFlush;
        const long Limit=2L*1024*1024;
        const int KeepParts=5;
        static string driveFolder;
        static bool driveBusy,driveAgain;
        static long nextDrive;
        static Task driveTask=Task.FromResult(0);
        static string driveStatus="Desativado";
        public static string DriveStatus {get{lock(Gate)return driveStatus;}}
        public static bool DriveEnabled {get{lock(Gate)return !String.IsNullOrEmpty(driveFolder);}}
        static readonly System.Collections.Generic.List<string> Parts=new System.Collections.Generic.List<string>();
        internal const string SampleSchema="v5;offset_ms;AC;bat_pct;limit_pct;charge_W;dt_ms;read_ms;ESIF_C;GPU_C;Aux_C;CPU_RPM;GPU_RPM;mode_hex;smart;ESIF_age_s;GPU_age_s;CPU_pct;GPU_power;GPU_independent;GPU_D3_qualified;curve_CPU;curve_GPU;target_CPU_GPU;read_PWM;ESIF_tick_s;CPU_read_ms;GPU_read_ms;GPU_source;err_mask";
        internal static string AppVersion {get{return typeof(DiagnosticLog).Assembly.GetName().Version.ToString(3);}}
        public static string PathName { get { lock(Gate) return path; } }
        public static string Error { get; private set; }
        public static void Start() {
            lock(Gate) {
                try {
#if DEV_TEST
                    path=Path.Combine(DevSession.LogFolder,DevSession.Build+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff",CultureInfo.InvariantCulture)+".txt");
#else
                    string desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NitroSenseLite","Logs");Directory.CreateDirectory(desktop);
                    if(String.IsNullOrEmpty(desktop)||!Directory.Exists(desktop))throw new IOException("Pasta de logs indisponível.");
                    path=Path.Combine(desktop,"NitroSense_Lite_v"+AppVersion+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff",CultureInfo.InvariantCulture)+".txt");
#endif
                    basePath=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),System.IO.Path.GetFileNameWithoutExtension(path));
                    Parts.Clear();part=0;OpenPart();
#if DEV_TEST
                    Write("START",DevSession.Build+" | teste local");
#else
                    Write("START","v"+AppVersion+" | log v5 | 2MiB x5");
#endif
                } catch(Exception ex) { Error=ex.Message; path=null; Close(); }
            }
        }
        static void OpenPart() {
            path=basePath+"_compact_p"+part.ToString("D4",CultureInfo.InvariantCulture)+".txt";
            writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
            writer.AutoFlush=false;writer.NewLine="\n";bytes=0;previousFields=null;deltaCount=0;segmentEpoch=UnixMs(DateTimeOffset.Now);lastFlush=System.Diagnostics.Stopwatch.GetTimestamp();Parts.Add(path);
            string header=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture)+" | LOG_SCHEMA | "+SampleSchema;
            writer.WriteLine(header);bytes=Encoding.UTF8.GetByteCount(header)+1;
            string origin="LOG_ORIGIN | "+segmentEpoch.ToString(CultureInfo.InvariantCulture);writer.WriteLine(origin);bytes+=Encoding.UTF8.GetByteCount(origin)+1;
            string codes="LOG_CODES | D=amostra completa;E=offset_ms;mask_hex;campos alterados (bit 0=AC);offset_ms=Unix UTC ms - LOG_ORIGIN;GPU_source=N:NVML,K:D3DKMT,A:Acer WMI;GPU_power=-1:?,0:D0,3:D3;err_mask=bits 0:ESIF,1:GPU,2:Aux,3:CPU RPM,4:GPU RPM,5:Acer;?=ausente;SMART_RECOVERY=CPU,GPU,latched,n,return,hot,reason;GPU_LOAD=util,mem,W;GPU_TEMP_COMPARE=NVML_C;WDDM_deciC;delta_C;pair_ms (ou invalid;pair_ms;power_before;power_after);POLL_STAGE=total,Acer,locate,mode,RPM,aux,AcerGPU,PWM,ESIF,GPU ms;SMART_AVAIL=active_s,outage_s,stops,recovered;NVML_STAGE=stage,ms;NVML_SUMMARY=stage,count,total_ms,max_ms;CONTEXT_AVAIL=outage_s,total_s,count;CONTEXT_SNAPSHOT=count,failed,stable,match;SAMPLE_AGE=ESIF_s,GPU_s;ACQ_SAMPLE=mode,thermal_ms,total_ms,age_s (semicolon);ACQ_AUTO=select/reject/end,mode;mode 0:serial,1:reuse,2:split;summary per mode n,median_thermal,p90_total,p90_age,rejected";
            writer.WriteLine(codes);bytes+=Encoding.UTF8.GetByteCount(codes)+2;
            string aptc="APTC_SCHEMA | state:mode,T,filter,slope,instant,p2,p5,p10,flags,r2,r5,r10,etaC,etaG,latency,cadence_ms,multi_score,peak5; flags=1:heat,2:return,4:fast,8:hybrid,16:multi,32:memory; APTC_SHADOW=state only; APTC_SUMMARY= h2/h5/h10:n,mae,base,tp,fp,fn,tn,cens,rn,rmae,rbase,raptc,rtp,rfp,rfn,rtn; risk3/risk5:fastTP,FP,FN,TN,hybridTP,FP,FN,TN,cens,fastEnough,hybridEnough,fastLeadMean,hybridLeadMean; cadence:n1000,n500,n250; ensemble2/5/10:n,mae,stableEwmaBase,stableEwmaAPTC,stableEwmaRidge; common5:n,cens,brier,causalBaseBrier; fast/hybrid/memory/logistic15/logistic25:tp,fp,fn,tn,leadEnough,leadMean";
            writer.WriteLine(aptc);bytes+=Encoding.UTF8.GetByteCount(aptc)+2;
            string resources="APP_RESOURCE_SCHEMA | elapsed_s;window_s;cpu_total_s;user_s;kernel_s;delta_cpu_s;cpu_pct_machine;cpu_pct_one_core;logical_processors;working_set_B;private_B;peak_working_set_B;managed_heap_B;cycles_total;cycles_delta;energy_measured_J (unavailable=?); APP_ENERGY_ESTIMATE=calibrated_W_per_core;estimated_delta_J;estimated_mean_W;cpu_only; excludes WMI provider/driver/other processes";
            writer.WriteLine(resources);bytes+=Encoding.UTF8.GetByteCount(resources)+1;
            PruneParts();
        }
        static void PruneParts() {
            // Only this application's new compact segments; legacy logs and exports are untouched.
            try {
                var rows=new DirectoryInfo(System.IO.Path.GetDirectoryName(path)).GetFiles("*_compact_p*.txt")
                    .Where(x=>Regex.IsMatch(x.Name,@"^NitroSense(?:Lite|_Lite)_v[0-9.]+(?:_[a-f0-9]{12}_[a-f0-9]{8})?_\d{8}_\d{6}_\d{3}_compact_p\d{4,}\.txt$"))
                    .OrderByDescending(x=>x.CreationTimeUtc).ThenByDescending(x=>x.Name,StringComparer.Ordinal).ToArray();
                int keep=1;
                foreach(var row in rows){
                    if(String.Equals(row.FullName,path,StringComparison.OrdinalIgnoreCase))continue;
                    if(keep<KeepParts){keep++;continue;}
                    try{
                        // Skip locked/active segments; a failed deletion is never a reason to stop logging.
                        using(var check=new FileStream(row.FullName,FileMode.Open,FileAccess.Read,FileShare.None)){}
                        row.Delete();Parts.RemoveAll(x=>String.Equals(x,row.FullName,StringComparison.OrdinalIgnoreCase));
                    }catch(Exception ex){Error="Rotação: "+ex.GetType().Name;}
                }
            }catch(Exception ex){Error="Rotação: "+ex.GetType().Name;}
        }
        internal static string Field(string value) {
            return String.IsNullOrEmpty(value)?"?":value.Replace(";",",").Replace("\r"," ").Replace("\n"," ");
        }
        internal static bool RotateNeeded(long current,long incoming){return current+incoming>Limit-256;}
        // Local log remains authoritative. No cloud IO while the thermal/logger gate is held.
        internal static string NormalizeDriveFolder(string folder) {
            if(String.IsNullOrWhiteSpace(folder)||!Path.IsPathRooted(folder))return null;
            string full=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            // Migrate the old 3.7.11 preference without moving or deleting its files.
            if(String.Equals(Path.GetFileName(full),"Automaticos",StringComparison.OrdinalIgnoreCase)){
                string parent=Path.GetDirectoryName(full);
                if(!String.IsNullOrEmpty(parent)&&String.Equals(Path.GetFileName(parent),"logs",StringComparison.OrdinalIgnoreCase))
                    full=parent;
            }
            // Allow selecting the actual project root as a convenience, never create a new folder.
            string name=Path.GetFileName(full);
            if(String.Equals(name,"02-NitroSenseLite",StringComparison.OrdinalIgnoreCase)||
                String.Equals(name,"NitroSenseLite",StringComparison.OrdinalIgnoreCase))
                full=Path.Combine(full,"logs");
            if(full.Length<4||!String.Equals(Path.GetFileName(full),"logs",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Selecione a pasta logs existente do projeto NitroSense Lite.");
            return full;
        }
        public static void ConfigureDrive(string folder) {
            lock(Gate){
                driveFolder=NormalizeDriveFolder(folder);driveAgain=false;nextDrive=0;
                driveStatus=driveFolder==null?"Desativado":"Aguardando cópia local para sincronização";
                if(driveFolder!=null)QueueDriveLocked(true);
            }
        }
        public static Task RequestDriveCopy() {
            lock(Gate){QueueDriveLocked(true);return driveTask;}
        }
        static void QueueDriveLocked(bool force) {
            if(String.IsNullOrEmpty(driveFolder)||Parts.Count==0)return;
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            if(driveBusy){if(force)driveAgain=true;return;}
            if(!force&&now<nextDrive)return;
            nextDrive=now+300L*System.Diagnostics.Stopwatch.Frequency;
            driveBusy=true;
            string target=driveFolder;
            driveTask=Task.Run(()=>DriveWorker(target));
        }
        static void DriveWorker(string folder) {
            for(;;){
                string status;
                try{
                    string[] sources;long[] lengths;
                    lock(Gate){
                        if(driveFolder!=folder){driveBusy=false;driveAgain=false;QueueDriveLocked(true);return;}
                        if(writer!=null)writer.Flush();
                        sources=Parts.Where(File.Exists).ToArray();
                        lengths=sources.Select(x=>new FileInfo(x).Length).ToArray();
                    }
                    if(sources.Length==0)throw new IOException("Nenhum segmento local");
                    using(var snapshot=new MemoryStream()){
                        byte[] buffer=new byte[32768];
                        for(int i=0;i<sources.Length;i++){
                            using(var input=new FileStream(sources[i],FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                                long remaining=lengths[i];
                                if(remaining<0||remaining>Limit+65536||snapshot.Length+remaining>12L*1024*1024)throw new IOException("Limite da cópia");
                                while(remaining>0){
                                    int count=input.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));
                                    if(count<=0)throw new EndOfStreamException();
                                    snapshot.Write(buffer,0,count);remaining-=count;
                                }
                            }
                        }
                        byte[] end=Encoding.UTF8.GetBytes(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture)+" | CLOUD_SNAPSHOT_END | segmentos="+sources.Length+"\r\n");
                        snapshot.Write(end,0,end.Length);
                        lock(Gate){if(driveFolder!=folder)throw new OperationCanceledException();}
                        snapshot.Position=0;PublishDriveSnapshot(folder,snapshot);
                    }
                    status="Cópia entregue ao Google Drive local às "+DateTime.Now.ToString("HH:mm:ss");
                }catch(Exception ex){status="Cópia indisponível ("+ex.GetType().Name+"); log local preservado";}
                lock(Gate){
                    if(driveFolder==folder)driveStatus=status;
                    if(driveFolder==folder&&driveAgain){driveAgain=false;continue;}
                    driveBusy=false;driveAgain=false;
                    if(driveFolder!=null&&driveFolder!=folder)QueueDriveLocked(true);
                    return;
                }
            }
        }
        // Two alternating complete snapshots; preserve the newest copy if a rename fails.
        // No arbitrary names or historical file deletion. Never create a folder if Drive is absent.
        internal static void PublishDriveSnapshot(string folder,Stream content) {
            folder=NormalizeDriveFolder(folder);
            if(folder==null||!Directory.Exists(folder))throw new DirectoryNotFoundException();
            string prefix="NitroSenseLite_v"+AppVersion+"_ultimo_";
            string a=Path.Combine(folder,prefix+"A.txt"),b=Path.Combine(folder,prefix+"B.txt");
            foreach(string slot in new[]{a,b}){
                if(File.Exists(slot)&&(File.GetAttributes(slot)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Arquivo de destino inválido");
            }
            string target=!File.Exists(a)?a:!File.Exists(b)?b:File.GetLastWriteTimeUtc(a)<=File.GetLastWriteTimeUtc(b)?a:b;
            string temp=Path.Combine(folder,"NitroSenseLite_snapshot_"+Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try{
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;content.CopyTo(output);output.Flush();
                }
                if(File.Exists(target)){
                    if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Arquivo de destino inválido");
                    File.Delete(target);
                }
                File.Move(temp,target);created=false;
                PruneDriveSnapshots(folder,target);
            }finally{if(created)try{File.Delete(temp);}catch{}}
        }
        // Keep two managed versioned snapshots globally, only AFTER the new copy is published.
        // Never touch legacy/unversioned logs, exports, or arbitrary files.
        static void PruneDriveSnapshots(string folder,string current){
            try{
                var managed=new DirectoryInfo(folder).GetFiles("NitroSenseLite_v*_ultimo_*.txt")
                    .Where(x=>Regex.IsMatch(x.Name,@"^NitroSenseLite_v\d+\.\d+\.\d+_ultimo_[AB]\.txt$"))
                    .Where(x=>(x.Attributes&FileAttributes.ReparsePoint)==0)
                    .OrderByDescending(x=>x.LastWriteTimeUtc).ThenByDescending(x=>x.Name,StringComparer.Ordinal).ToArray();
                int kept=1;
                foreach(var file in managed){
                    if(String.Equals(file.FullName,current,StringComparison.OrdinalIgnoreCase))continue;
                    if(kept<2){kept++;continue;}
                    try{using(var check=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.None)){}file.Delete();}catch{}
                }
            }catch{} // Retention failure cannot invalidate a published copy.
        }
        internal static string CompactNumber(double n){return Double.IsNaN(n)||Double.IsInfinity(n)?"?":n.ToString("0.###",CultureInfo.InvariantCulture);}
        internal static int SensorErrorMask(string acer,string[] raw){
            int mask=String.IsNullOrEmpty(acer)?0:32;
            for(int i=0;i<Math.Min(5,raw.Length);i++)if(raw[i]!=null&&raw[i].Contains(" erro="))mask|=1<<i;
            return mask;
        }
        internal static string SensorErrorSignature(string acer,string[] raw){
            var items=new System.Collections.Generic.List<string>();
            if(!String.IsNullOrEmpty(acer))items.Add("Acer="+acer);
            for(int i=0;i<Math.Min(5,raw.Length);i++)if(raw[i]!=null&&raw[i].Contains(" erro="))
                items.Add(i.ToString(CultureInfo.InvariantCulture)+":"+raw[i]);
            return String.Join("/",items);
        }
        internal static long UnixMs(DateTimeOffset now){return (now.UtcDateTime.Ticks-621355968000000000L)/TimeSpan.TicksPerMillisecond;}
        internal static string CompactSampleLine(DateTimeOffset now,string fields){return "S;"+UnixMs(now).ToString(CultureInfo.InvariantCulture)+";"+fields;}
        internal static string OffsetSampleLine(DateTimeOffset now,long origin,string fields){return "D;"+(UnixMs(now)-origin).ToString(CultureInfo.InvariantCulture)+";"+fields;}
        internal static string DeltaSampleLine(DateTimeOffset now,long origin,string fields,string[] previous,bool anchor){
            string full=OffsetSampleLine(now,origin,fields);
            string[] current=fields.Split(';');
            if(anchor||previous==null||previous.Length!=28||current.Length!=28)return full;
            uint mask=0;var changed=new System.Collections.Generic.List<string>();
            for(int i=0;i<current.Length;i++)if(!String.Equals(current[i],previous[i],StringComparison.Ordinal)){mask|=1u<<i;changed.Add(current[i]);}
            string delta="E;"+(UnixMs(now)-origin).ToString(CultureInfo.InvariantCulture)+";"+mask.ToString("X",CultureInfo.InvariantCulture)+(changed.Count==0?"":";"+String.Join(";",changed.ToArray()));
            return delta.Length<full.Length?delta:full;
        }
        public static void Write(string category,string message) {
            lock(Gate) {
                if(writer==null)return;
                try {
                    string safe=(message??"").Replace("\r"," ").Replace("\n"," ");
                    DateTimeOffset stamp=DateTimeOffset.Now;
                    string line=category=="SAMPLE"?DeltaSampleLine(stamp,segmentEpoch,safe,previousFields,deltaCount>=59):stamp.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture)+" | "+category+" | "+safe;
                    long size=Encoding.UTF8.GetByteCount(line)+1;
                    if(RotateNeeded(bytes,size)){writer.WriteLine("ROTATE | continua no próximo segmento");writer.Dispose();writer=null;part++;OpenPart();if(category=="SAMPLE"){line=OffsetSampleLine(stamp,segmentEpoch,safe);size=Encoding.UTF8.GetByteCount(line)+1;}}
                    if(RotateNeeded(bytes,size)){line=line.Substring(0,Math.Min(line.Length,32768))+" [truncado]";size=Encoding.UTF8.GetByteCount(line)+1;}
                    writer.WriteLine(line);bytes+=size;
                    if(category=="SAMPLE"){previousFields=safe.Split(';');deltaCount=line.StartsWith("D;",StringComparison.Ordinal)?0:deltaCount+1;}
                    long tick=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(category=="DEV_READY"||category=="START_ERROR"||category=="START"||category=="END"||category=="FATAL"||tick-lastFlush>=2*System.Diagnostics.Stopwatch.Frequency){writer.Flush();lastFlush=tick;}
                    QueueDriveLocked(category=="END"||category=="FATAL");
                } catch(Exception ex){Error=ex.Message;Close();}
            }
        }
#if DEV_TEST
        internal static string ExportTestLog() {
            lock (Gate) {
                if (String.IsNullOrEmpty(path)) throw new IOException("Log da sessão indisponível.");
                if (writer != null) writer.Flush();
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (String.IsNullOrEmpty(desktop) || !Directory.Exists(desktop))
                    throw new IOException("Área de Trabalho indisponível.");
                string destination = Path.Combine(desktop, Path.GetFileNameWithoutExtension(path) +
                    "_teste_" + DateTime.Now.ToString("HHmmss_fff", CultureInfo.InvariantCulture) +
                    "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    foreach(string segment in Parts)if(File.Exists(segment))using(var input=new FileStream(segment,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))input.CopyTo(output);
                }
                return destination;
            }
        }
#endif
        public static void Close() { lock(Gate){if(writer!=null){try{writer.Dispose();}catch{}writer=null;}} }
        public static string Raw(ulong raw){return "0x"+raw.ToString("X",CultureInfo.InvariantCulture);}
    }

}
