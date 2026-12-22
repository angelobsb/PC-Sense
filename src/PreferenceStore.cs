using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NitroControleLite {
    sealed class PreferenceStore {
        readonly string folder, file, backup;
        readonly object gate=new object();
        Task pending=Task.FromResult(0);
        byte[] queued, saved;
        bool writing, broken, readOnly;
        public volatile string Warning;
        public PreferenceStore(string dir) {
            folder=dir;file=Path.Combine(dir,"settings.json");backup=Path.Combine(dir,"settings.bak");
        }
        static byte[] Encode(Preferences p) {
            using(var ms=new MemoryStream()) {
                new DataContractJsonSerializer(typeof(Preferences)).WriteObject(ms,p);
                return ms.ToArray();
            }
        }
        static Preferences Decode(string path) {
            if(new FileInfo(path).Length>65536)throw new InvalidDataException();
            using(var f=File.OpenRead(path)) {
                var p=(Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(f);
                if(p==null)throw new InvalidDataException();
                p.Validate();return p;
            }
        }
        public Preferences Read() {
            foreach(string path in new[]{file,backup}) {
                if(!File.Exists(path))continue;
                try {
                    var p=Decode(path);
                    if(path==file)saved=File.ReadAllBytes(path);
                    else Warning="Preferências recuperadas do backup.";
                    return p;
                } catch(NotSupportedException ex){readOnly=true;Warning=ex.Message;break;}
                catch(Exception ex){broken=true;Warning="Preferências inválidas. "+ex.Message;}
            }
            var initial=new Preferences();
            initial.ui.theme=ThemeSettings.Load().ToString();
            return initial;
        }
        public void Save(Preferences p) {
            if(readOnly)return;
            byte[] data=Encode(p);
            lock(gate) {
                if(!writing&&saved!=null&&System.Linq.Enumerable.SequenceEqual(saved,data))return;
                queued=data;
                if(writing)return;
                writing=true;
                pending=Task.Run((Action)Drain);
            }
        }
        void Drain() {
            for(;;) {
                byte[] data;
                lock(gate) {
                    data=queued;queued=null;
                    if(data==null){writing=false;return;}
                }
                string tmp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                try {
                    Directory.CreateDirectory(folder);
                    if(saved!=null&&System.Linq.Enumerable.SequenceEqual(saved,data))continue;
                    File.WriteAllBytes(tmp,data);
                    if(File.Exists(file))File.Replace(tmp,file,broken?null:backup);
                    else File.Move(tmp,file);
                    broken=false;
                    if(!File.Exists(backup))File.Copy(file,backup);
                    saved=data;
                } catch(Exception ex) {
                    Warning="Falha ao salvar preferências: "+ex.Message;
                    DiagnosticLog.Write("SETTINGS_ERROR",Warning);
                } finally { try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){} }
            }
        }
        public void Flush(){pending.Wait();}
    }
}
