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
    sealed class AutomaticAcquisition {
        public const int Baseline=0,Reuse=1,Split=2;
        const int PerMode=12,Block=4,MaxAttempts=144;
        sealed class Measurement {public double Thermal,Total,Age;}
        readonly System.Collections.Generic.List<Measurement>[] rows={
            new System.Collections.Generic.List<Measurement>(),new System.Collections.Generic.List<Measurement>(),new System.Collections.Generic.List<Measurement>()};
        readonly bool[] rejected=new bool[3];
        int attempts,round,cursor,chosen;
        bool finished;
        public int Chosen {get{return chosen;}}
        public bool Finished {get{return finished;}}
        public static bool Eligible(int? cpu,int? gpu,double? cpuLoad,double? gpuLoad,double? watts,int power,bool independent,bool nativeAuto,bool fresh){
            return EligibilityReason(cpu,gpu,cpuLoad,gpuLoad,watts,power,independent,nativeAuto,fresh)==0;
        }
        // Mutually exclusive first blocking reason; 0=eligible.
        public static int EligibilityReason(int? cpu,int? gpu,double? cpuLoad,double? gpuLoad,double? watts,int power,bool independent,bool nativeAuto,bool fresh){
            if(!nativeAuto)return 1;
            if(power==3)return 2;
            if(power!=0)return 3;
            if(!independent)return 4;
            if(!fresh)return 5;
            if(!(cpu.HasValue&&cpu.Value>=1&&cpu.Value<75&&gpu.HasValue&&gpu.Value>=1&&gpu.Value<65))return 6;
            if(!(cpuLoad.HasValue&&cpuLoad.Value>=0&&cpuLoad.Value<60))return 7;
            if(!((gpuLoad.HasValue&&gpuLoad.Value>=30&&gpuLoad.Value<=100)||(watts.HasValue&&watts.Value>=25&&watts.Value<=200)))return 8;
            return 0;
        }
        public int Next(bool eligible){
            if(!eligible)return Baseline;
            if(finished)return chosen;
            if(attempts>=MaxAttempts){finished=true;chosen=Baseline;return chosen;}
            for(int i=0;i<3;i++){
                int mode=(round+cursor)%3;
                if(!rejected[mode]&&rows[mode].Count<Math.Min(PerMode,(round+1)*Block))return mode;
                cursor++;if(cursor==3){cursor=0;round++;}
            }
            return Baseline;
        }
        static double Percentile(System.Collections.Generic.List<Measurement> x,Func<Measurement,double> select,double p){
            var a=x.Select(select).OrderBy(v=>v).ToArray();return a.Length==0?Double.PositiveInfinity:a[Math.Max(0,(int)Math.Ceiling(p*a.Length)-1)];
        }
        static bool Number(double n){return n>=0&&!Double.IsInfinity(n);}
        public string Observe(int mode,bool eligible,bool newReading,bool healthy,double thermal,double total,double age){
            if(mode<0||mode>2||!newReading)return null;
            if(!finished&&++attempts>=MaxAttempts){finished=true;chosen=Baseline;return "fallback;budget";}
            if(!healthy||!Number(thermal)||!Number(total)||!Number(age)||total>=1500||age>=1.5){
                if(mode!=Baseline&&!rejected[mode]){
                    rejected[mode]=true;
                    if(finished&&chosen==mode)chosen=Baseline;
                    return "reject;"+mode+";quality";
                }
                if(mode==Baseline&&!finished){finished=true;chosen=Baseline;return "fallback;baseline_quality";}
                return null;
            }
            if(!eligible||finished)return null;
            if(rows[mode].Count<PerMode&&!rejected[mode])rows[mode].Add(new Measurement{Thermal=thermal,Total=total,Age=age});
            if(rows[0].Count<PerMode||Enumerable.Range(1,2).Any(i=>!rejected[i]&&rows[i].Count<PerMode))return null;
            finished=true;chosen=Baseline;
            double med=Percentile(rows[0],x=>x.Thermal,.5),p90=Percentile(rows[0],x=>x.Total,.9),age90=Percentile(rows[0],x=>x.Age,.9),best=med;
            for(int i=1;i<3;i++){
                if(rejected[i])continue;
                double m=Percentile(rows[i],x=>x.Thermal,.5);
                if(m<=med*.85&&med-m>=10&&m<best&&Percentile(rows[i],x=>x.Total,.9)<=p90+25&&Percentile(rows[i],x=>x.Age,.9)<=age90+.15){
                    chosen=i;best=m;
                }
            }
            return "select;"+chosen+";"+Summary;
        }
        public string Reject(int mode,string reason){
            if(mode<=0||mode>2||rejected[mode])return null;
            rejected[mode]=true;if(chosen==mode)chosen=Baseline;
            return "reject;"+mode+";"+reason;
        }
        public string Summary{
            get{return String.Join(";",Enumerable.Range(0,3).Select(i=>rows[i].Count+","+DiagnosticLog.CompactNumber(Percentile(rows[i],x=>x.Thermal,.5))+","+DiagnosticLog.CompactNumber(Percentile(rows[i],x=>x.Total,.9))+","+DiagnosticLog.CompactNumber(Percentile(rows[i],x=>x.Age,.9))+","+(rejected[i]?1:0)).ToArray());}
        }
    }

    sealed class SensorBatch {
        public readonly string[] Values = { "Não disponível", "Não disponível", "Não disponível", "Não disponível", "Não disponível" };
        public FanModeInfo ObservedMode;
        public long TemperatureTick,GpuTemperatureTick;
        public string CpuUsage="?";
        public readonly string[] RawSensors={"-","-","-","-","-"};
        public string Probe="Ainda não consultado";
        public string AcerError="";
        public int? CpuPercent,GpuPercent;
        public long PercentTick;
        public string GpuSource="";
        public bool GpuIndependent,GpuDormant,GenericGpuReading;
        public int GpuPower=-1;
        public double CpuReadMs,GpuReadMs,ThermalMs;
        public bool ThermalReadPerformed;
        public double AcerMs,LocateMs,ModeMs,RpmMs,AuxMs,AcerGpuMs,PwmMs;
        public double? GpuLoad,GpuWatts;
        public double? DashboardGpuLoad;
        public long DashboardGpuLoadTick;
    }
    static class Sensors {
        static long nextPercent,nextAcerGpu,lastPercentTick;
        static long acerGpuTick;
        static int? cachedCpuPercent,cachedGpuPercent;
        static string acerGpu="Não disponível";
        static string Sensor(ManagementObject o, uint selector, bool rpm, SensorBatch batch,int index) {
            try {
                using(var p = o.GetMethodParameters("GetGamingSysInfo")) {
                    if(p == null || p.Properties.Count != 1) throw new InvalidOperationException("Assinatura inesperada.");
                    var arg = p.Properties.Cast<PropertyData>().Single();
                    if(arg.IsArray || arg.Type != CimType.UInt32) throw new InvalidOperationException("Entrada não é UInt32.");
                    p[arg.Name] = selector;
                    using(var output = o.InvokeMethod("GetGamingSysInfo", p, new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) })) {
                        if(output == null || !(output["gmOutput"] is ulong)) throw new InvalidOperationException("Retorno não é UInt64.");
                        ulong raw = (ulong)output["gmOutput"];
                        batch.RawSensors[index]=DiagnosticLog.Raw(raw);
                        if((raw & 255UL) != 0) throw new InvalidOperationException("Firmware recusou a leitura.");
                        int n = (int)((raw >> 8) & (rpm ? 65535UL : 255UL));
                        if(rpm ? (n > 15000) : (n < 1 || n > 125)) throw new InvalidOperationException("Valor fora da faixa esperada.");
                        return n.ToString(CultureInfo.InvariantCulture) + (rpm ? " RPM" : " °C");
                    }
                }
            } catch(Exception ex) { batch.RawSensors[index]+=" erro="+ex.Message;return "Não disponível"; }
        }
        static double Elapsed(long tick){return (System.Diagnostics.Stopwatch.GetTimestamp()-tick)*1000.0/System.Diagnostics.Stopwatch.Frequency;}
        public static SensorBatch Read(Reading identity,bool allowNvml,bool reuseNvml=false,bool splitCpu=false,int thermalPeriod=1000,bool compareGpu=false) {
        if (identity == null || identity.Model == "PC Genérico" || !FanControlUniversal.HasAcerWmi()) return ReadUniversal(identity);

            var batch = new SensorBatch();
            string[] values = batch.Values;
            if(identity == null || identity.Model != "Nitro ANV15-52" || identity.Bios != "V1.60") throw new InvalidOperationException("Consulte primeiro a bateria no hardware validado.");
            long acerStart=System.Diagnostics.Stopwatch.GetTimestamp(),stage=acerStart;
            try {
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AcerGamingFunction"))
            using(var items = search.Get()) {
                if(items.Count != 1) throw new InvalidOperationException("Interface de sensores ausente ou ambígua.");
                foreach(ManagementObject o in items) using(o) {
                    string instance = Convert.ToString(o["InstanceName"]);
                    if(!String.Equals(instance, identity.Instance, StringComparison.OrdinalIgnoreCase) || !(o["Active"] is bool) || !(bool)o["Active"]) throw new InvalidOperationException("Instância de sensores não coincide com a interface ativa validada.");
                    batch.LocateMs=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
                    // Follow the successful read-only PowerShell sequence first.
                    // A failed mode query must not discard any independent RPM reading.
                    try { batch.ObservedMode = FanControl.ReadModeForTelemetry(o); }
                    catch(Exception ex) { batch.ObservedMode = null;batch.AcerError="Modo: "+ex.Message; }
                    batch.ModeMs=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
                    values[3] = Sensor(o, 0x0201, true,batch,3);
                    values[4] = Sensor(o, 0x0601, true,batch,4);
                    batch.RpmMs=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
                    values[2] = Sensor(o, 0x0301, false,batch,2);
                    batch.AuxMs=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
                    long readTick=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(readTick>=nextAcerGpu) {
                        acerGpu=Sensor(o,0x0A01,false,batch,1);
                        acerGpuTick=System.Diagnostics.Stopwatch.GetTimestamp();
                        nextAcerGpu=acerGpuTick+System.Diagnostics.Stopwatch.Frequency;
                    }
                    batch.AcerGpuMs=Elapsed(stage);stage=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(batch.ObservedMode!=null&&batch.ObservedMode.IsMode(3)) {
                        if(readTick>=nextPercent) {
                            cachedCpuPercent=cachedGpuPercent=null;
                            try {cachedCpuPercent=FanControl.ReadPercent(o,1);cachedGpuPercent=FanControl.ReadPercent(o,4);}
                            catch(Exception ex){batch.AcerError+=" PWM: "+ex.Message;}
                            lastPercentTick=System.Diagnostics.Stopwatch.GetTimestamp();
                            nextPercent=lastPercentTick+System.Diagnostics.Stopwatch.Frequency;
                        }
                        batch.CpuPercent=cachedCpuPercent;batch.GpuPercent=cachedGpuPercent;batch.PercentTick=lastPercentTick;
                    } else {nextPercent=0;lastPercentTick=0;cachedCpuPercent=cachedGpuPercent=null;}
                    batch.PwmMs=Elapsed(stage);
                    // No periodic PWM capability probe. The write path validates schema and readback.
                    batch.Probe="Sondagem redundante desativada";
                }
            }
            } catch(Exception ex) { batch.AcerError=ex.Message; /* independent temperature sources remain available */ }
            batch.AcerMs=Elapsed(acerStart);
            long thermalStart=System.Diagnostics.Stopwatch.GetTimestamp(),previousThermal=IndependentTemperatures.SampleTick;
            // Never use an alternative in a different native mode, even if the prior sample qualified.
            bool testAllowed=allowNvml&&batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)&&String.IsNullOrEmpty(batch.AcerError);
            IndependentTemperatures.ReadInto(values,allowNvml,testAllowed&&reuseNvml,testAllowed&&splitCpu,thermalPeriod,compareGpu&&batch.ObservedMode!=null&&batch.ObservedMode.IsMode(1)&&String.IsNullOrEmpty(batch.AcerError));
            double thermalMs=(System.Diagnostics.Stopwatch.GetTimestamp()-thermalStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            if(thermalMs>=250)DiagnosticLog.Write("SLOW_READ","Intel/GPU ms="+thermalMs.ToString("0",CultureInfo.InvariantCulture));
            batch.ThermalMs=thermalMs;batch.ThermalReadPerformed=previousThermal!=IndependentTemperatures.SampleTick;
            batch.TemperatureTick=IndependentTemperatures.SampleTick;
            batch.GpuTemperatureTick=IndependentTemperatures.GpuTick;
            batch.CpuUsage=CpuActivity.Read();
            batch.GpuIndependent=values[1]!="Não disponível";
            batch.GpuDormant=IndependentTemperatures.GpuDormant;
            batch.GpuSource=IndependentTemperatures.GpuStatus;
            batch.GpuPower=IndependentTemperatures.GpuPower;batch.CpuReadMs=IndependentTemperatures.CpuReadMs;batch.GpuReadMs=IndependentTemperatures.GpuReadMs;
            NvidiaTemperature.GetRecentLoad(batch.GpuPower,batch.GpuIndependent&&batch.GpuSource!=null&&batch.GpuSource.StartsWith("NVIDIA NVML",StringComparison.Ordinal),out batch.GpuLoad,out batch.GpuWatts);
            batch.DashboardGpuLoad=NvidiaTemperature.RecentDashboardLoad(batch.GpuPower,batch.GpuIndependent&&batch.GpuSource!=null&&batch.GpuSource.StartsWith("NVIDIA NVML",StringComparison.Ordinal),allowNvml,out batch.DashboardGpuLoadTick);
            if(!batch.GpuIndependent && batch.ObservedMode!=null && acerGpu!="Não disponível" && System.Diagnostics.Stopwatch.GetTimestamp()<nextAcerGpu+System.Diagnostics.Stopwatch.Frequency) {
                values[1]=acerGpu;batch.GpuTemperatureTick=acerGpuTick;batch.GpuSource="Acer WMI — alternativa, não autoriza redução da GPU; "+batch.GpuSource;
                // Any conflicting warm measurement vetoes the dormant policy.
                int t;if(!Int32.TryParse(acerGpu.Split(' ')[0],out t)||t>=60)batch.GpuDormant=false;
            }
            // Drop any retained session if this batch is no longer eligible, on the acquisition worker.
            if(reuseNvml){int c,g;double load;bool cpuOk=Int32.TryParse(values[0].Split(' ')[0],out c),gpuOk=Int32.TryParse(values[1].Split(' ')[0],out g);
                bool loadOk=Double.TryParse((batch.CpuUsage??"").TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out load);
                long current=System.Diagnostics.Stopwatch.GetTimestamp();double age=(current-Math.Min(batch.TemperatureTick,batch.GpuTemperatureTick))/(double)System.Diagnostics.Stopwatch.Frequency;
                if(!AutomaticAcquisition.Eligible(cpuOk?(int?)c:null,gpuOk?(int?)g:null,loadOk?(double?)load:null,batch.GpuLoad,batch.GpuWatts,batch.GpuPower,batch.GpuIndependent&&batch.GpuSource.StartsWith("NVIDIA NVML",StringComparison.Ordinal),testAllowed,batch.TemperatureTick>0&&batch.GpuTemperatureTick>0&&age>=0&&age<1.5))NvidiaTemperature.CloseSession();
            }
            return batch;
        }
    
        public static SensorBatch ReadUniversal(Reading identity)
    {
        SensorBatch batch = new SensorBatch();
        try
        {
            NitroSenseLite.Hardware.Providers.LhmProvider lhm = NitroSenseLite.Hardware.Providers.LhmProvider.Instance;
            NitroSenseLite.Hardware.Interfaces.IGpuTelemetry gpu = (NitroSenseLite.Hardware.Interfaces.IGpuTelemetry)lhm;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            lhm.UpdateAll();

            float? cpuTemp = null, cpuLoad = null;
            float? gpuTemp = null, gpuLoad = null;
            float? cpuFan = null, gpuFan = null, auxTemp = null;

            try { cpuTemp = lhm.GetTemperatureC(); } catch { }
            try { cpuLoad = lhm.GetLoadPercent(); } catch { }
            try { gpuTemp = gpu.GetTemperatureC(); } catch { }
            try { gpuLoad = gpu.GetLoadPercent(); } catch { }
            try { cpuFan = FanControlUniversal.GetCpuFanRpm(); } catch { }
            try { gpuFan = FanControlUniversal.GetGpuFanRpm(); } catch { }
            // The first non-CPU temperature is not necessarily the auxiliary sensor displayed here.

            batch.Values[0] = cpuTemp.HasValue ? Math.Round(cpuTemp.Value).ToString(CultureInfo.InvariantCulture) + " °C" : "Não disponível";
            batch.Values[1] = gpuTemp.HasValue ? Math.Round(gpuTemp.Value).ToString(CultureInfo.InvariantCulture) + " °C" : "Não disponível";
            batch.Values[2] = auxTemp.HasValue ? Math.Round(auxTemp.Value).ToString(CultureInfo.InvariantCulture) + " °C" : "Não disponível";
            batch.Values[3] = cpuFan.HasValue ? Math.Round(cpuFan.Value).ToString(CultureInfo.InvariantCulture) + " RPM" : "Não disponível";
            batch.Values[4] = gpuFan.HasValue ? Math.Round(gpuFan.Value).ToString(CultureInfo.InvariantCulture) + " RPM" : "Não disponível";

            batch.CpuUsage = cpuLoad.HasValue ? cpuLoad.Value.ToString("0.0", CultureInfo.InvariantCulture) : "?";
            batch.GpuLoad = gpuLoad.HasValue ? (double?)gpuLoad.Value : null;
            batch.DashboardGpuLoad = batch.GpuLoad;
            batch.DashboardGpuLoadTick = gpuLoad.HasValue ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            batch.GpuWatts = null;
            batch.GpuPower = -1;
            batch.GpuIndependent = gpuTemp.HasValue;
            batch.GenericGpuReading = gpuTemp.HasValue;
            batch.GpuDormant = false;
            batch.GpuSource = gpuTemp.HasValue ? "LibreHardwareMonitor / " + gpu.AdapterName + " / " + lhm.GpuTemperatureSource : "LibreHardwareMonitor: indisponível ou GPU ambígua";
            batch.Probe = cpuTemp.HasValue ? "LibreHardwareMonitor / " + lhm.CpuTemperatureSource : "CPU indisponível ou ambígua";
            batch.AcerError = "";
            batch.ObservedMode = null;
            long measured = System.Diagnostics.Stopwatch.GetTimestamp();
            batch.TemperatureTick = cpuTemp.HasValue ? measured : 0;
            batch.GpuTemperatureTick = gpuTemp.HasValue ? measured : 0;
            batch.ThermalReadPerformed = true;
            batch.ThermalMs = (measured-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        }
        catch { batch.AcerError = ""; batch.GpuSource = "LHM_ERR"; }
        return batch;
    }
}

}
