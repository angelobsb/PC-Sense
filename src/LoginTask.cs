using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NitroControleLite {
    static class LoginTask {
        static string Sid {get{return WindowsIdentity.GetCurrent().User.Value;}}
        static string Name {get{return "NitroSense Lite - "+Sid;}}
        static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"NitroSenseLite-"+Sid);}}
        static dynamic Connect() {
            dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service",true));
            svc.Connect();return svc;
        }
        static dynamic Find(dynamic root) {
            try{return root.GetTask(Name);}
            catch(Exception ex){if(ex.HResult==unchecked((int)0x80070002))return null;throw;}
        }
        static void CopyVerified(string source,string target) {
            if(!File.Exists(source)||(File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Arquivo de instalação ausente ou inválido: "+Path.GetFileName(source));
            if(String.Equals(source,target,StringComparison.OrdinalIgnoreCase))return;
            if(File.Exists(target)) {
                if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0 ||
                   !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(source),File.ReadAllBytes(target)))
                    throw new IOException("Já existe uma cópia diferente: "+Path.GetFileName(target));
            } else File.Copy(source,target,false);
        }
        static string FileHash(string path) {
            using(var hash=System.Security.Cryptography.SHA256.Create())
            using(var stream=File.OpenRead(path))
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
        }
        static string PackageHash(string[] paths) {
            string identity="";
            foreach(string path in paths)identity+=FileHash(path);
            using(var hash=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(identity))).Replace("-","");
        }
        public static bool Enabled() {
            dynamic task=Find(Connect().GetFolder("\\"));
            return task!=null && (bool)task.Enabled;
        }
        public static void Set(bool enable) {
            dynamic svc=Connect(), root=svc.GetFolder("\\");
            if(!enable){if(Find(root)!=null)root.DeleteTask(Name,0);return;}
            // Never run an elevated logon task from a writable development or sync folder.
            string parent=Folder;
            Directory.CreateDirectory(parent);
            if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pasta de instalação inválida.");
            string source=Application.ExecutablePath;
            string[] names={"LibreHardwareMonitorLib.dll","HidSharp.dll"};
            string[] paths=new string[names.Length+1];paths[0]=source;
            for(int i=0;i<names.Length;i++) {
                paths[i+1]=Path.Combine(Path.GetDirectoryName(source),names[i]);
                if(!File.Exists(paths[i+1]))paths[i+1]=Path.Combine(Path.Combine(Path.GetDirectoryName(source),"lib"),names[i]);
            }
            string dir=Path.Combine(parent,Path.GetFileNameWithoutExtension(source)+"-"+PackageHash(paths));
            Directory.CreateDirectory(dir);
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pasta da versão inválida.");
            string target=Path.Combine(dir,Path.GetFileName(source));
            CopyVerified(source,target);
            for(int i=0;i<names.Length;i++)CopyVerified(paths[i+1],Path.Combine(dir,names[i]));
            dynamic def=svc.NewTask(0);
            def.RegistrationInfo.Description="PC Sense | sessão interativa, sem atraso";
            def.Principal.UserId=Sid;def.Principal.LogonType=3;def.Principal.RunLevel=1;
            def.Settings.Enabled=true;def.Settings.StartWhenAvailable=true;
            def.Settings.DisallowStartIfOnBatteries=false;def.Settings.StopIfGoingOnBatteries=false;
            def.Settings.ExecutionTimeLimit="PT0S";def.Settings.MultipleInstances=2;
            def.Settings.AllowHardTerminate=false;
            dynamic trigger=def.Triggers.Create(9);
            trigger.UserId=Sid;trigger.Delay="PT0S";trigger.Enabled=true;
            dynamic action=def.Actions.Create(0);
            action.Path=target;action.Arguments="--login";action.WorkingDirectory=dir;
            root.RegisterTaskDefinition(Name,def,6,Sid,null,3,null);
            dynamic check=root.GetTask(Name);
            var xml=new System.Xml.XmlDocument { XmlResolver=null };
            xml.LoadXml((string)check.Xml);
            var actions=xml.SelectNodes("/*[local-name()='Task']/*[local-name()='Actions']/*");
            var cmd=xml.SelectSingleNode("//*[local-name()='Exec']/*[local-name()='Command']");
            var args=xml.SelectSingleNode("//*[local-name()='Exec']/*[local-name()='Arguments']");
            if(!(bool)check.Enabled || actions.Count!=1 || cmd==null || args==null || args.InnerText!="--login" ||
               !String.Equals(cmd.InnerText,target,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Não foi possível confirmar a tarefa de login.");
        }
    }
}
