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
    // Optional read-only event subscription; no polling or process handles.
    // Session inventory: initial snapshot, then bounded PID/count updates per event.
    // No process handles, command lines, recurring enumeration or additional timer.
    sealed class ProcessInventory {
        readonly System.Collections.Generic.Dictionary<uint,string> pids=new System.Collections.Generic.Dictionary<uint,string>();
        readonly System.Collections.Generic.SortedDictionary<string,int> counts=new System.Collections.Generic.SortedDictionary<string,int>(StringComparer.Ordinal);
        string signature;
        bool dirty=true;
        internal static bool ValidName(string name){return !String.IsNullOrEmpty(name)&&name.Length<=128;}
        internal static int Bucket(int count){return count<=2?count:count<=4?3:count<=8?4:count<=16?5:6;}
        void Adjust(string name,int delta){
            int count;counts.TryGetValue(name,out count);int next=count+delta;
            if(Bucket(count)!=Bucket(next))dirty=true;
            if(next==0)counts.Remove(name);else counts[name]=next;
        }
        public bool Start(uint pid,string name){
            if(pid==0||!ValidName(name))return false;
            name=name.ToUpperInvariant();
            string previous;
            if(pids.TryGetValue(pid,out previous)){
                if(previous==name)return true;
                Adjust(previous,-1);
            }else if(pids.Count>=2048)return false;
            pids[pid]=name;Adjust(name,1);return true;
        }
        public bool Stop(uint pid,string name,bool seeding){
            if(pid==0||!ValidName(name))return false;
            string previous;
            if(!pids.TryGetValue(pid,out previous))return seeding;
            if(!String.Equals(previous,name,StringComparison.OrdinalIgnoreCase))return false;
            pids.Remove(pid);Adjust(previous,-1);return true;
        }
        public string Signature(){
            if(!dirty)return signature;
            var key=new StringBuilder("context-v1;");
            foreach(var item in counts){key.Append(item.Key.Length).Append(':').Append(item.Key).Append('=').Append(Bucket(item.Value)).Append(';');}
            using(var sha=System.Security.Cryptography.SHA256.Create())
                signature=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key.ToString()))).Replace("-","");
            dirty=false;return signature;
        }
    }

    sealed class ProcessLaunchObserver {
        internal sealed class Launch {
            public string Name;
            public double Time;
            public bool Ambiguous;
        }
        sealed class Change { public uint Pid;public string Name;public bool Start;public long Stamp; }
        readonly object gate=new object();
        bool desired,working,ready,seeding,contextValid,contextFailureReported;
        int generation,retryCount;
        double retryAfter=-1,contextQuietUntil=-1;
        string contextFailure="";string lastContextDiagnostic="";double contextDiagnosticStart=-1;
        uint ownPid;
        long seedStamp,seedMono;
        string timeFailure="";
        bool fallbackBusy;double nextFallback=-1;string fallbackSignature;
        double suspendedAt=-1,suspendedTotal;int suspensions;
        ManagementEventWatcher watcher,stopWatcher;
        ProcessInventory inventory;
        readonly System.Collections.Generic.List<Change> seedEvents=new System.Collections.Generic.List<Change>();
        readonly System.Collections.Generic.Dictionary<uint,long> eventStamps=new System.Collections.Generic.Dictionary<uint,long>();
        Launch pending;
        public void SetEnabled(bool enabled) {
            lock(gate) {
                if(desired==enabled)return;
                if(!enabled)ContextAvailability((double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency,true);
                desired=enabled;generation++;ready=false;seeding=false;contextValid=false;inventory=null;seedEvents.Clear();eventStamps.Clear();pending=null;retryCount=0;retryAfter=contextQuietUntil=-1;contextFailure="";fallbackSignature=null;nextFallback=-1;
                if(!working){working=true;Task.Run((Action)Reconcile);}
            }
        }
        void FailContext(string reason) {if(contextValid||String.IsNullOrEmpty(contextFailure))contextFailure=reason;contextValid=false;pending=null;}
        void ContextAvailability(double now,bool available){
            if(!available&&suspendedAt<0){suspendedAt=now;suspensions++;}
            else if(available&&suspendedAt>=0){double elapsed=now-suspendedAt;suspendedTotal+=elapsed;suspendedAt=-1;DiagnosticLog.Write("CONTEXT_AVAIL",DiagnosticLog.CompactNumber(elapsed)+";"+DiagnosticLog.CompactNumber(suspendedTotal)+";"+suspensions);}
        }
        static void Close(ManagementEventWatcher item) {
            if(item==null)return;
            try{item.Stop();}catch(Exception){}
            try{item.Dispose();}catch(Exception){}
        }
        static ManagementEventWatcher Watch(string eventClass,int session){
            return new ManagementEventWatcher(new ManagementScope(@"root\CIMV2"),
                new WqlEventQuery("SELECT * FROM "+eventClass+" WHERE SessionID="+session.ToString(CultureInfo.InvariantCulture)));
        }
        static ProcessInventory Seed(int session,uint selfPid){
            var result=new ProcessInventory();
            using(var search=new ManagementObjectSearcher(@"root\CIMV2","SELECT ProcessId, Name FROM Win32_Process WHERE SessionId="+session.ToString(CultureInfo.InvariantCulture))){
                search.Options.Timeout=TimeSpan.FromSeconds(3);
                using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
                    uint pid=Convert.ToUInt32(row["ProcessId"],CultureInfo.InvariantCulture);
                    if(pid!=selfPid&&!result.Start(pid,row["Name"] as string))
                        throw new InvalidDataException("Inventário incompleto");
                }
            }
            return result;
        }
        static bool Apply(ProcessInventory target,Change change,bool boot){
            return change.Start?target.Start(change.Pid,change.Name):target.Stop(change.Pid,change.Name,boot);
        }
        void Reconcile() {
            for(;;) {
                bool want;int epoch;ManagementEventWatcher previous,previousStop;
                lock(gate){want=desired;epoch=generation;previous=watcher;previousStop=stopWatcher;watcher=stopWatcher=null;ready=false;pending=null;
                    seeding=false;contextValid=want;contextFailureReported=false;contextFailure="";retryAfter=contextQuietUntil=-1;inventory=null;seedEvents.Clear();eventStamps.Clear();}
                Close(previous);Close(previousStop);
                if(want) {
                    ManagementEventWatcher candidate=null,stop=null;
                    try {
                        int session;uint selfPid;
                        using(var self=System.Diagnostics.Process.GetCurrentProcess()){session=self.SessionId;selfPid=(uint)self.Id;}
                        lock(gate){if(generation==epoch)ownPid=selfPid;}
                        candidate=Watch("Win32_ProcessStartTrace",session);stop=Watch("Win32_ProcessStopTrace",session);
                        bool stopped=false;
                        candidate.EventArrived+=delegate(object sender,EventArrivedEventArgs e){Receive(epoch,e,true);};
                        stop.EventArrived+=delegate(object sender,EventArrivedEventArgs e){Receive(epoch,e,false);};
                        StoppedEventHandler onStop=delegate{
                            lock(gate){stopped=true;if(generation==epoch){ready=false;FailContext("watcher_parou");pending=null;}}
                        };
                        candidate.Stopped+=onStop;stop.Stopped+=onStop;
                        candidate.Start();stop.Start();
                        lock(gate){
                            if(generation==epoch){seedStamp=DateTime.UtcNow.ToFileTimeUtc();seedMono=System.Diagnostics.Stopwatch.GetTimestamp();timeFailure="";seeding=true;seedEvents.Clear();}
                        }
                        ProcessInventory seeded=Seed(session,selfPid);
                        lock(gate){
                            if(generation==epoch&&desired&&!stopped){
                                foreach(var change in seedEvents.OrderBy(x=>x.Stamp)){
                                    if(!Apply(seeded,change,true)){FailContext("conciliacao_inicial");break;}
                                    eventStamps[change.Pid]=change.Stamp;
                                }
                                inventory=seeded;seedEvents.Clear();seeding=false;
                                watcher=candidate;stopWatcher=stop;candidate=stop=null;ready=true;
                            }
                        }
                        if(candidate==null)DiagnosticLog.Write("PREDICT_SOURCE","Eventos início/fim e inventário inicial da sessão");
                    }catch(Exception ex){lock(gate){if(generation==epoch)FailContext("fonte_"+ex.GetType().Name);}DiagnosticLog.Write("PREDICT_SOURCE_ERROR",ex.GetType().Name);}
                    finally{Close(candidate);Close(stop);}
                }
                lock(gate){if(generation==epoch){seeding=false;seedEvents.Clear();working=false;return;}}
            }
        }
        internal static bool InventoryAge(double age){return age>=-0.25&&age<=10;}
        internal static bool PredictiveAge(double age){return age>=0&&age<=2;}
        void Receive(int epoch,EventArrivedEventArgs e,bool start) {
            try {
                string name;long stamp;uint pid;
                using(var data=e.NewEvent) {
                    name=data["ProcessName"] as string;
                    stamp=Convert.ToInt64(data["TIME_CREATED"],CultureInfo.InvariantCulture);
                    pid=Convert.ToUInt32(data["ProcessID"],CultureInfo.InvariantCulture);
                }
                long wall=DateTime.UtcNow.ToFileTimeUtc(),mono=System.Diagnostics.Stopwatch.GetTimestamp();
                double now=(double)mono/System.Diagnostics.Stopwatch.Frequency;
                lock(gate) {
                    if(!desired||generation!=epoch||(!ready&&!seeding)||pid==ownPid)return;
                    double wallAge=(wall-stamp)/10000000.0;
                    double age=(seedStamp-stamp)/10000000.0+(double)(mono-seedMono)/System.Diagnostics.Stopwatch.Frequency;
                    double skew=wallAge-age;
                    bool clockOk=Math.Abs(skew)<=2;
                    if(clockOk&&stamp>0&&stamp<seedStamp)return;
                    bool valid=clockOk&&stamp>0&&ProcessInventory.ValidName(name)&&pid!=0&&InventoryAge(age);
                    bool timely=valid&&PredictiveAge(age);
                    if(!valid&&String.IsNullOrEmpty(timeFailure))timeFailure="age="+age.ToString("0.0000000",CultureInfo.InvariantCulture)+" wall="+wallAge.ToString("0.0000000",CultureInfo.InvariantCulture)+" skew="+skew.ToString("0.0000000",CultureInfo.InvariantCulture);
                    if(valid&&!timely){contextQuietUntil=Math.Max(contextQuietUntil,now+10);pending=null;}
                    if(!valid)FailContext(!clockOk?"relogio_alterado":!ProcessInventory.ValidName(name)?"nome_invalido":pid==0?"pid_invalido":"evento_fora_da_janela");
                    else if(seeding){
                        if(seedEvents.Count<2048)seedEvents.Add(new Change{Pid=pid,Name=name,Start=start,Stamp=stamp});
                        else FailContext("fila_inicial_cheia");
                    }else if(contextValid){
                        long lastStamp;
                        if(eventStamps.TryGetValue(pid,out lastStamp)&&stamp<lastStamp)FailContext("ordem_evento_pid");
                        else{
                            if(eventStamps.Count>=4096&&!eventStamps.ContainsKey(pid)){
                                long cutoff=stamp-TimeSpan.FromSeconds(10).Ticks;
                                foreach(uint expired in eventStamps.Where(x=>x.Value<cutoff).Select(x=>x.Key).ToArray())eventStamps.Remove(expired);
                            }
                            if(eventStamps.Count>=4096&&!eventStamps.ContainsKey(pid))FailContext("limite_eventos");
                            else {
                                eventStamps[pid]=stamp;
                                if(!(start?inventory.Start(pid,name):inventory.Stop(pid,name,true)))FailContext(start?"inventario_start":"inventario_stop");
                            }
                        }
                    }
                    if(!start||!ready)return;
                    if(!timely){pending=new Launch{Time=now,Ambiguous=true};return;}
                    if(pending==null)pending=new Launch{Name=name,Time=now-age,Ambiguous=false};
                    else if(!String.Equals(pending.Name,name,StringComparison.OrdinalIgnoreCase)||Math.Abs(now-age-pending.Time)>2)pending.Ambiguous=true;
                }
            }catch(Exception){
                lock(gate){if(desired&&generation==epoch){FailContext("leitura_evento");if(ready&&start){if(pending==null)pending=new Launch();pending.Ambiguous=true;}}}
            }
        }
        public Launch Take(out bool available) {
            lock(gate){double now=(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;available=desired&&ready&&contextValid&&now>=contextQuietUntil;var result=available?pending:null;pending=null;return result;}
        }
        void SnapshotFallback(int epoch){
            try{
                int session,selfId;using(var self=System.Diagnostics.Process.GetCurrentProcess()){session=self.SessionId;selfId=self.Id;}
                var snapshot=new ProcessInventory();int count=0,failed=0;
                var processes=System.Diagnostics.Process.GetProcesses();
                try{foreach(var process in processes){try{if(process.Id!=selfId&&process.SessionId==session){if(snapshot.Start((uint)process.Id,process.ProcessName.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?process.ProcessName:process.ProcessName+".exe"))count++;else failed++;}}catch{failed++;}}}
                finally{foreach(var process in processes)process.Dispose();}
                string signature=failed==0?snapshot.Signature():null;bool same=false,report=false,match=false;
                lock(gate){if(desired&&generation==epoch){same=signature!=null&&signature==fallbackSignature;fallbackSignature=signature;report=true;match=signature!=null&&inventory!=null&&inventory.Signature()==signature;
                    if(same&&!working&&!contextValid){
                        // The usual bounded WMI reconciliation is still required before authorizing context.
                        if(retryCount<3)retryAfter=Math.Min(retryAfter<0?Double.MaxValue:retryAfter,(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency);
                    }
                }}
                if(report)DiagnosticLog.Write("CONTEXT_SNAPSHOT",count+";"+failed+";"+(same?1:0)+";"+(match?1:0));
            }catch(Exception ex){DiagnosticLog.Write("CONTEXT_SNAPSHOT_ERROR",ex.GetType().Name);}
            finally{lock(gate)fallbackBusy=false;}
        }
        public string Context(){
            bool report=false,retry=false;string result=null,reason="";int attempt=0;
            double now=(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;
            lock(gate){
                if(desired&&ready&&contextValid&&inventory!=null){if(now>=contextQuietUntil)result=inventory.Signature();
                    if(!fallbackBusy&&now>=nextFallback){fallbackBusy=true;nextFallback=now+60;int epoch=generation;Task.Run(()=>SnapshotFallback(epoch));}
                }
                else if(desired&&!working){
                    reason=contextFailure+" "+timeFailure;attempt=retryCount;
                    if(!fallbackBusy&&now>=nextFallback){fallbackBusy=true;nextFallback=now+60;int epoch=generation;Task.Run(()=>SnapshotFallback(epoch));}
                    if(!contextFailureReported){contextFailureReported=true;report=true;}
                    if(retryCount<3){
                        if(retryAfter<0)retryAfter=now+30*Math.Pow(2,retryCount);
                        if(now>=retryAfter){
                            retryCount++;attempt=retryCount;retry=true;generation++;ready=false;seeding=false;
                            inventory=null;pending=null;working=true;Task.Run((Action)Reconcile);
                        }
                    }
                }
            }
            lock(gate){
                if(desired){
                    ContextAvailability(now,result!=null);
                    string kind=result!=null?"available":working?"rebuilding":now<contextQuietUntil?"delayed_event_quarantine":String.IsNullOrEmpty(contextFailure)?"not_ready":contextFailure;
                    if(kind!=lastContextDiagnostic){
                        DiagnosticLog.Write("CONTEXT_STATE",kind+";"+(contextDiagnosticStart<0?"?":DiagnosticLog.CompactNumber(now-contextDiagnosticStart))+";"+retryCount);
                        lastContextDiagnostic=kind;contextDiagnosticStart=now;
                    }
                }else{lastContextDiagnostic="";contextDiagnosticStart=-1;}
            }
            if(report)DiagnosticLog.Write("PREDICT_CONTEXT_ERROR","Contexto suspenso: "+reason+" | tentativas="+attempt+"/3");
            if(retry)DiagnosticLog.Write("PREDICT_CONTEXT_RETRY","Reconstrução em segundo plano "+attempt+"/3");
            return result;
        }
    }

}
