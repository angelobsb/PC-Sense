using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NitroControleLite {
    [DataContract] sealed class Preferences {
        [DataMember(IsRequired=true)] public int schemaVersion=1;
        [DataMember(Name="interface")] public Ui ui=new Ui();
        [DataMember] public Monitor monitoring=new Monitor();
        [DataMember] public Fans fans=new Fans();
        [DataMember] public Battery battery=new Battery();
        [DataMember] public Keyboard keyboard=new Keyboard();
        [DataMember] public Startup system=new Startup();
        [DataContract] public class Ui {
            [DataMember] public string theme="Light";
            [DataMember] public bool startMinimized=true;
            [DataMember] public bool closeToTray=true;
            [DataMember] public bool rememberWindowPosition=true;
            [DataMember] public bool nitroKeyEnabled=true;
            [DataMember] public int? x,y;
            [OnDeserializing] void Init(StreamingContext c){theme="Light";closeToTray=startMinimized=rememberWindowPosition=nitroKeyEnabled=true;}
        }
        [DataContract] public class Monitor {
            [DataMember] public bool enabled=true;
            [DataMember] public int intervalSeconds=2;
            [DataMember(EmitDefaultValue=false)] public bool detailedLog;
            [DataMember(EmitDefaultValue=false)] public bool driveLogEnabled;
            [DataMember(EmitDefaultValue=false)] public string driveLogFolder;
            [OnDeserializing] void Init(StreamingContext c){enabled=true;}
        }
        [DataContract] public class Fans {
            [DataMember] public string preferredMode="Unchanged";
            [DataMember] public bool restoreOnStartup=true;
            [DataMember] public bool allowMaximum=false;
            [DataMember] public bool predictiveLearning=true;
            [DataMember] public bool predictiveControl=true;
            [DataMember(EmitDefaultValue=false)] public double motionCpuRate,motionGpuRate,motionCpuFloor,motionGpuFloor,motionResponse;
            [DataMember(EmitDefaultValue=false)] public bool motionCalibrated;
            [DataMember(EmitDefaultValue=false)] public double[] motionCpuBins,motionGpuBins;
            [DataMember(EmitDefaultValue=false)] public int[] motionBinCounts;
            [DataMember(EmitDefaultValue=false)] public double[] shadowEnsembleV20,shadowRiskV20;
            [OnDeserializing] void Init(StreamingContext c){restoreOnStartup=predictiveLearning=predictiveControl=true;}
        }
        [DataContract] public class Battery { [DataMember] public bool? chargeLimit80; }
        [DataContract] public class Keyboard { [DataMember] public bool? timeoutEnabled; }
        [DataContract] public class Startup { [DataMember] public bool startWithWindows; }
        public void Validate() {
            if(schemaVersion>1)throw new NotSupportedException("Preferências de uma versão mais recente. Gravação desativada.");
            if(schemaVersion!=1)throw new InvalidDataException();
            if(ui==null)ui=new Ui();
            if(ui.theme!="Automatic"&&ui.theme!="Light")ui.theme="Dark";
            if(monitoring==null)monitoring=new Monitor();
            if(monitoring.intervalSeconds<1||monitoring.intervalSeconds>3)monitoring.intervalSeconds=2;
            try{monitoring.driveLogFolder=DiagnosticLog.NormalizeDriveFolder(monitoring.driveLogFolder);}
            catch{monitoring.driveLogFolder=null;}
            if(monitoring.driveLogFolder==null)monitoring.driveLogEnabled=false;
            if(fans==null)fans=new Fans();
            if(fans.preferredMode!="Intelligent"&&fans.preferredMode!="Auto"&&fans.preferredMode!="Maximum")fans.preferredMode="Unchanged";
            if(battery==null)battery=new Battery();
            if(keyboard==null)keyboard=new Keyboard();
            if(system==null)system=new Startup();
        }
    }

    [DataContract] sealed class ThermalProfileRecord {
        [DataMember] public string Key;
        [DataMember] public int Count,History;
        [DataMember] public long Updated;
    }
    [DataContract] sealed class ThermalContextRecord {
        [DataMember] public string Key;
        [DataMember] public int Count,History,CoolCount,CoolHistory;
        [DataMember] public long Updated;
    }
    [DataContract] sealed class ThermalProfileSnapshot {
        [DataMember(IsRequired=true)] public int Schema=1;
        [DataMember(IsRequired=true)] public ThermalProfileRecord[] Rows=new ThermalProfileRecord[0];
        [DataMember(EmitDefaultValue=false)] public ThermalContextRecord[] Contexts;
    }
}
