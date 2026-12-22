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
    // Bounded context classifier: grouped process counts plus observed workload.
    // Separate from the legacy launch profiles so prior learning is preserved.
    sealed class UsageContextModel {
        const int Limit=128;
        readonly System.Collections.Generic.Dictionary<string,ThermalContextRecord> profiles=
            new System.Collections.Generic.Dictionary<string,ThermalContextRecord>(StringComparer.Ordinal);
        string active,previousKey;
        double last=-1,started,previousLoad,heatUntil=-1,heatTick=-1,coolSince=-1,hotSince=-1;
        int previousTemp,baseline,peak,samples,hotSamples,coolSamples;
        bool heated,quickCool;
        public bool Dirty {get;private set;}
        public int Count {get{return profiles.Count;}}
        static int Bits(int mask){int n=0;while(mask>0){n+=mask&1;mask>>=1;}return n;}
        static bool ValidHistory(int count,int history){return count>=0&&count<=8&&history>=0&&history<(1<<count);}
        static void Add(ref int count,ref int history,bool yes){count=Math.Min(8,count+1);history=((history<<1)|(yes?1:0))&255;}
        static bool Recent(ThermalContextRecord row){return PredictiveThermalModel.Recent(row.Updated,DateTime.UtcNow.Ticks);}
        public ThermalContextRecord[] Snapshot(){
            long now=DateTime.UtcNow.Ticks;
            return profiles.Values.Where(x=>PredictiveThermalModel.Recent(x.Updated,now)).Select(x=>new ThermalContextRecord{
                Key=x.Key,Count=x.Count,History=x.History,CoolCount=x.CoolCount,CoolHistory=x.CoolHistory,Updated=x.Updated}).ToArray();
        }
        public void Restore(ThermalContextRecord[] rows){
            if(rows==null||rows.Length>Limit)return;
            foreach(var row in rows){
                if(row==null||row.Key==null||row.Key.Length!=64||!Regex.IsMatch(row.Key,@"\A[0-9A-F]{64}\z")||
                    !ValidHistory(row.Count,row.History)||!ValidHistory(row.CoolCount,row.CoolHistory)||
                    row.CoolCount>row.Count&&row.Count<8||!Recent(row)||profiles.ContainsKey(row.Key))continue;
                profiles.Add(row.Key,row);
            }
        }
        public void Saved(){Dirty=false;}
        void End(){active=null;hotSince=coolSince=-1;samples=hotSamples=coolSamples=0;heated=quickCool=false;}
        public void Invalidate(){End();last=-1;previousKey=null;heatTick=heatUntil=-1;}
        public bool CanHeat(string key,double tick){return key!=null&&key==previousKey&&heatTick==tick&&heatUntil>=tick;}
        public bool CanCool(string key){
            ThermalContextRecord row;
            return key!=null&&profiles.TryGetValue(key,out row)&&Recent(row)&&PredictiveThermalModel.Confident(row.CoolCount,Bits(row.CoolHistory));
        }
        public string Sample(string key,double tick,int? temp,double? load,bool valid){
            if(!valid||key==null||!temp.HasValue||!load.HasValue||Double.IsNaN(load.Value)||load.Value<0||load.Value>100){Invalidate();return null;}
            if(tick<=last)return null;
            if(last>=0&&tick-last>3.5)Invalidate();
            bool changed=key!=previousKey;
            if(changed){End();heatUntil=-1;}
            int prior=previousTemp;double priorLoad=previousLoad;bool had=last>=0;
            previousKey=key;last=tick;previousTemp=temp.Value;previousLoad=load.Value;heatTick=tick;
            if(temp.Value<prior-2||load.Value<10)heatUntil=-1;
            // Detect workload changes even when all applications were already running.
            if(active==null&&had&&prior<=65&&temp.Value<85&&load.Value>=15&&
                (temp.Value-prior>=3||load.Value-priorLoad>=10)){
                active=key;started=tick;baseline=prior;peak=temp.Value;
            }
            if(active==null)return null;
            if(tick-started>15||temp.Value>=85){End();heatUntil=-1;return null;}
            samples++;peak=Math.Max(peak,temp.Value);
            if(temp.Value>=75){if(hotSince<0)hotSince=tick;hotSamples++;if(hotSamples>=3&&tick-hotSince>=2)heated=true;}
            else{hotSince=-1;hotSamples=0;}
            bool cool=peak>=75&&peak-temp.Value>=12&&temp.Value<=68&&load.Value<=15&&temp.Value<=prior+1;
            if(cool){if(coolSince<0)coolSince=tick;coolSamples++;if(coolSamples>=3&&tick-coolSince>=2)quickCool=true;}
            else{coolSince=-1;coolSamples=0;if(temp.Value>68||load.Value>15)quickCool=false;}
            ThermalContextRecord row;
            bool known=profiles.TryGetValue(key,out row)&&Recent(row);
            if(known&&PredictiveThermalModel.Confident(row.Count,Bits(row.History))&&samples>=2&&
                tick-started<=8&&temp.Value>=60&&temp.Value<75&&temp.Value>prior&&temp.Value-baseline>=4&&load.Value>=15)heatUntil=tick+6;
            if(tick-started<12||samples<6)return null;
            if(!known){
                if(profiles.ContainsKey(key))profiles.Remove(key);
                if(profiles.Count>=Limit)foreach(string expired in profiles.Where(x=>!Recent(x.Value)).Select(x=>x.Key).ToArray())profiles.Remove(expired);
                if(profiles.Count>=Limit){End();return null;}
                row=new ThermalContextRecord{Key=key};profiles.Add(key,row);
            }
            Add(ref row.Count,ref row.History,heated);
            if(peak>=75)Add(ref row.CoolCount,ref row.CoolHistory,quickCool);
            row.Updated=DateTime.UtcNow.Ticks;Dirty=true;
            string result="perfis="+profiles.Count+" calor="+Bits(row.History)+"/"+row.Count+
                " recuperacao="+Bits(row.CoolHistory)+"/"+row.CoolCount+" pico="+peak+" retorno_curto="+quickCool;
            End();return result;
        }
    }

    // Association model: only data and eligibility, never hardware calls or fan commands.
    sealed class PredictiveThermalModel {
        const int MaxProfiles=128;
        sealed class Profile {
            public int Id,Count,Hot,History;
            public long Updated;
            public void Add(bool hot) {
                if(Count==8)Hot-=(History>>7)&1;else Count++;
                History=((History<<1)|(hot?1:0))&255;
                if(hot)Hot++;Updated=DateTime.UtcNow.Ticks;
            }
        }
        readonly System.Collections.Generic.Dictionary<string,Profile> profiles=
            new System.Collections.Generic.Dictionary<string,Profile>(StringComparer.OrdinalIgnoreCase);
        string name;
        double launched,lastTick=-1,blockedUntil=-1,hotSince=-1,predictedAt=-1,trendAt=-1;
        int lastTemp,baseline,samples,hotSamples,completed,censored,tp,fp,fn,tn;
        int trendTp,trendFp,trendFn,trendTn,launchGroups,ignored;
        Profile profile;
        int nextId;
        double earlyUntil=-1;
        public readonly UsageContextModel Context=new UsageContextModel();
        public bool Dirty {get{return profileDirty||Context.Dirty;}}
        bool profileDirty;
        static string Key(string executable) {
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(executable.ToUpperInvariant()))).Replace("-","");
        }
        internal static bool Recent(long ticks,long now) {
            return ticks>0&&ticks<=now&&now-ticks<=TimeSpan.FromDays(30).Ticks;
        }
        internal static bool Confident(int count,int hot){return count>=5&&count<=8&&hot>=0&&hot<=count&&hot*5>=count*4;}
        public bool CanAnticipate(double tick){return lastTick==tick&&earlyUntil>=tick;}
        public void ConsumeAnticipation(){Invalidate();Context.Invalidate();}
        public ThermalProfileSnapshot Snapshot() {
            var rows=new System.Collections.Generic.List<ThermalProfileRecord>();
            long now=DateTime.UtcNow.Ticks;
            foreach(var entry in profiles)if(Recent(entry.Value.Updated,now))
                rows.Add(new ThermalProfileRecord{Key=entry.Key,Count=entry.Value.Count,History=entry.Value.History,Updated=entry.Value.Updated});
            return new ThermalProfileSnapshot{Rows=rows.ToArray(),Contexts=Context.Snapshot()};
        }
        public void Saved(){profileDirty=false;Context.Saved();}
        public void Restore(ThermalProfileSnapshot snapshot) {
            if(snapshot==null||snapshot.Schema!=1||snapshot.Rows==null||snapshot.Rows.Length>MaxProfiles)return;
            Context.Restore(snapshot.Contexts);
            long now=DateTime.UtcNow.Ticks;
            foreach(var row in snapshot.Rows){
                if(row==null||row.Key==null||row.Key.Length!=64||!Regex.IsMatch(row.Key,@"\A[0-9A-F]{64}\z")||
                    row.Count<1||row.Count>8||row.History<0||row.History>=(1<<row.Count)||
                    !Recent(row.Updated,now)||profiles.ContainsKey(row.Key)||profiles.Count>=MaxProfiles)continue;
                int hot=0;for(int i=0;i<row.Count;i++)hot+=(row.History>>i)&1;
                profiles.Add(row.Key,new Profile{Id=++nextId,Count=row.Count,History=row.History,Hot=hot,Updated=row.Updated});
            }
        }
        public string Summary {
            get{return "perfis="+profiles.Count+" contextos="+Context.Count+" grupos="+launchGroups+" ignorados="+ignored+" completos="+completed+" descartados="+censored+
                " VP="+tp+" FP="+fp+" FN="+fn+" VN="+tn+
                " tendencia_VP="+trendTp+" tendencia_FP="+trendFp+" tendencia_FN="+trendFn+" tendencia_VN="+trendTn;}
        }
        void EndWindow(){name=null;profile=null;hotSince=predictedAt=trendAt=-1;samples=hotSamples=0;}
        public void Invalidate() {
            if(name!=null){censored++;blockedUntil=Math.Max(blockedUntil,launched+12);}
            EndWindow();lastTick=-1;earlyUntil=-1;
        }
        public void Launch(ProcessLaunchObserver.Launch start,double now) {
            if(start==null)return;
            launchGroups++;
            if(start.Ambiguous||String.IsNullOrEmpty(start.Name)){
                ignored++;Invalidate();blockedUntil=Math.Max(blockedUntil,now+12);return;
            }
            string key=Key(start.Name);
            if(name!=null) {
                if(String.Equals(name,key,StringComparison.Ordinal)&&start.Time-launched>=0&&start.Time-launched<=2){ignored++;return;}
                ignored++;Invalidate();blockedUntil=Math.Max(blockedUntil,now+12);return;
            }
            earlyUntil=-1;
            if(start.Time<blockedUntil||lastTick<0||start.Time<lastTick||start.Time-lastTick>3.5||
                lastTemp>65||start.Time>now||now-start.Time>3.5){ignored++;return;}
            Profile prior;
            long nowUtc=DateTime.UtcNow.Ticks;
            if(profiles.TryGetValue(key,out prior)&&!Recent(prior.Updated,nowUtc)){profiles.Remove(key);prior=null;profileDirty=true;}
            if(prior==null) {
                if(profiles.Count>=MaxProfiles){
                    foreach(string expired in profiles.Where(x=>!Recent(x.Value.Updated,nowUtc)).Select(x=>x.Key).ToArray()){profiles.Remove(expired);profileDirty=true;}
                }
                if(profiles.Count>=MaxProfiles){ignored++;return;}
                prior=new Profile{Id=++nextId};
            }
            name=key;profile=prior;launched=start.Time;baseline=lastTemp;
        }
        public string Sample(double tick,int? temperature,double? usage,bool valid) {
            if(!valid||!temperature.HasValue||!usage.HasValue||Double.IsNaN(usage.Value)||usage.Value<0||usage.Value>100){
                Invalidate();return null;
            }
            if(tick<=lastTick)return null;
            if(lastTick>=0&&tick-lastTick>3.5)Invalidate();
            int previous=lastTemp;lastTick=tick;lastTemp=temperature.Value;
            if(lastTemp<previous-2||usage.Value<10)earlyUntil=-1;
            if(name==null||tick<launched)return null;
            if(tick-launched>15){Invalidate();return null;}
            samples++;
            if(lastTemp>=75){if(hotSince<0)hotSince=tick;hotSamples++;}
            else {hotSince=-1;hotSamples=0;}
            bool hot=hotSamples>=3&&tick-hotSince>=2;
            bool rising=!hot&&samples>=2&&tick-launched<=8&&lastTemp>=60&&lastTemp<75&&
                lastTemp>previous&&lastTemp-baseline>=4&&(usage.Value>=15||lastTemp-baseline>=8);
            if(rising){
                if(trendAt<0)trendAt=tick;
                if(predictedAt<0&&profile.Count>=3&&profile.Hot*3>=profile.Count*2)predictedAt=tick;
                if(usage.Value>=10&&Confident(profile.Count,profile.Hot)&&Recent(profile.Updated,DateTime.UtcNow.Ticks))earlyUntil=tick+6;
            }
            if(!hot&&(tick-launched<12||samples<6))return null;
            bool predicted=predictedAt>=0,trend=trendAt>=0;
            if(predicted){if(hot)tp++;else fp++;}else{if(hot)fn++;else tn++;}
            if(trend){if(hot)trendTp++;else trendFp++;}else{if(hot)trendFn++;else trendTn++;}
            int priorCount=profile.Count,priorHot=profile.Hot;
            if(!profiles.ContainsKey(name))profiles.Add(name,profile);
            profile.Add(hot);completed++;profileDirty=true;if(!hot)earlyUntil=-1;
            string result="perfil="+profile.Id+" historico="+priorHot+"/"+priorCount+
                " candidato="+predicted+" calor_sustentado="+hot+" base="+baseline+
                " ESIF="+lastTemp+" amostras="+samples+" antecedencia_s="+
                (predicted&&hot?(tick-predictedAt).ToString("0.00",CultureInfo.InvariantCulture):"-")+
                " tendencia="+trend+" tendencia_antecedencia_s="+
                (trend&&hot?(tick-trendAt).ToString("0.00",CultureInfo.InvariantCulture):"-")+" | "+Summary;
            blockedUntil=Math.Max(blockedUntil,launched+12);EndWindow();return result;
        }
    }

}
