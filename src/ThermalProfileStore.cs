using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NitroControleLite {
    // Separate bounded file; serialization and disk IO never run on the UI thread.
    sealed class ThermalProfileStore {
        readonly string folder,file;
        readonly object gate=new object(),ioGate=new object();
        Task pending=Task.FromResult(0);
        ThermalProfileSnapshot queued;
        bool writing;
        volatile bool readOnly;
        public ThermalProfileStore(string dir){folder=dir;file=Path.Combine(dir,"thermal_profiles.json");}
        public Task Pending {get{lock(gate)return pending;}}
        public ThermalProfileSnapshot Read(){
            lock(ioGate){
                try{
                    if(!File.Exists(file))return new ThermalProfileSnapshot();
                    using(var f=File.OpenRead(file)){
                        if(f.Length>65536)throw new InvalidDataException();
                        var data=(ThermalProfileSnapshot)new DataContractJsonSerializer(typeof(ThermalProfileSnapshot)).ReadObject(f);
                        if(data==null)throw new InvalidDataException();
                        if(data.Schema!=1){readOnly=true;throw new NotSupportedException();}
                        if(data.Rows==null||data.Rows.Length>128||(data.Contexts!=null&&data.Contexts.Length>128))throw new InvalidDataException();
                        return data;
                    }
                }catch(Exception ex){DiagnosticLog.Write("PREDICT_STORE_ERROR","Leitura: "+ex.GetType().Name);return new ThermalProfileSnapshot();}
            }
        }
        public void Queue(ThermalProfileSnapshot data){
            lock(gate){
                if(readOnly)return;
                queued=data;
                if(writing)return;
                writing=true;pending=Task.Run((Action)Drain);
            }
        }
        void Drain(){
            for(;;){
                ThermalProfileSnapshot data;
                lock(gate){data=queued;queued=null;if(data==null){writing=false;return;}}
                lock(ioGate){
                    if(readOnly)continue;
                    string tmp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".thermal.tmp");
                    try{
                        Directory.CreateDirectory(folder);
                        using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            new DataContractJsonSerializer(typeof(ThermalProfileSnapshot)).WriteObject(f,data);
                            f.Flush(true);
                        }
                        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                        DiagnosticLog.Write("PREDICT_SAVED","perfis="+data.Rows.Length);
                    }catch(Exception ex){DiagnosticLog.Write("PREDICT_STORE_ERROR","Gravação: "+ex.GetType().Name);}
                    finally{try{File.Delete(tmp);}catch(Exception){}}
                }
            }
        }
    }
}
