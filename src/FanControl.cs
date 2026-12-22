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
    // Experimental fan protocol, separate from the established battery/keyboard/sensor paths.
    // Reference: Linux acer-wmi and independent Acer WMI investigations. No raw EC writes.
    // Standard Acer WMI methods only; no raw EC writes. Custom path is opt-in and verified.
    sealed class FanModeInfo {
        public ulong Raw;
        public int Cpu, Gpu;
        public bool IsMode(int mode) { return Cpu == mode && Gpu == mode; }
        static string Name(int mode) { return mode == 1 ? "Auto" : mode == 2 ? "Máximo" : "Personalizado"; }
        public string Caption { get { return Cpu == Gpu ? Name(Cpu) : "CPU: " + Name(Cpu) + " | GPU: " + Name(Gpu); } }
    }
    static class FanControl {
        const string GetName = "GetGamingFanBehavior", SetName = "SetGamingFanBehavior";
        const ulong AutoPayload = 0x410009UL, MaxPayload = 0x820009UL;
        public static bool Compatible(Reading r)
    {
        if (r == null) return false;
        if (r.Model != null && r.Model != "PC Genérico" && r.Model.IndexOf("Acer", StringComparison.OrdinalIgnoreCase) < 0 && r.Model != "Nitro ANV15-52") return false;
        if (_acerSupport.HasValue) return _acerSupport.Value;
        try
        {
            using (ManagementObjectSearcher _s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AcerGamingFunction"))
            {
                ManagementObjectCollection _col = _s.Get();
                _acerSupport = _col.Count > 0;
            }
        }
        catch { _acerSupport = false; }
        return _acerSupport.Value;
    }
    private static bool? _acerSupport;
        static ManagementObject Locate(Reading r) {
            if(!Compatible(r)) throw new InvalidOperationException("Modelo ou BIOS não validado para ventoinhas.");
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AcerGamingFunction"))
            using(var items = search.Get()) {
                if(items.Count != 1) throw new InvalidOperationException("Interface de ventoinhas ausente ou ambígua.");
                foreach(ManagementObject item in items) using(item) {
                    if(!String.Equals(Convert.ToString(item["InstanceName"]), r.Instance, StringComparison.OrdinalIgnoreCase) ||
                       !(item["Active"] is bool) || !(bool)item["Active"]) throw new InvalidOperationException("Instância de ventoinhas não validada.");
                    var clone = new ManagementObject(item.Path.Path);
                    try { clone.Get(); return clone; } catch { clone.Dispose(); throw; }
                }
            }
            throw new InvalidOperationException("Instância de ventoinhas não encontrada.");
        }
        static ManagementBaseObject Input(ManagementObject o, string method, CimType type) {
            var p = o.GetMethodParameters(method);
            try {
                if(p == null || p.Properties.Count != 1) throw new InvalidOperationException("Assinatura WMI de ventoinhas inesperada.");
                var arg = p.Properties.Cast<PropertyData>().Single();
                if(arg.Name != "gmInput" || arg.IsArray || arg.Type != type) throw new InvalidOperationException("Parâmetro WMI de ventoinhas inesperado.");
                return p;
            } catch { if(p != null) p.Dispose(); throw; }
        }
        internal static FanModeInfo Decode(ulong raw) {
            // Status byte zero, only known CPU/GPU mode bits. Reject unknown fields.
            if((raw & ~0xC300UL) != 0) throw new InvalidOperationException("Retorno do modo de ventoinhas desconhecido.");
            int cpu = (int)((raw >> 8) & 3UL), gpu = (int)((raw >> 14) & 3UL);
            if(cpu == 0 || gpu == 0) throw new InvalidOperationException("Modo das duas ventoinhas não confirmado.");
            return new FanModeInfo { Raw = raw, Cpu = cpu, Gpu = gpu };
        }
        static FanModeInfo Read(ManagementObject o) {
            using(var p = Input(o, GetName, CimType.UInt32)) {
                p["gmInput"] = (uint)9;
                using(var result = o.InvokeMethod(GetName, p, new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) })) {
                    if(result == null || !(result["gmOutput"] is ulong)) throw new InvalidOperationException("Resposta de ventoinhas não é UInt64.");
                    return Decode((ulong)result["gmOutput"]);
                }
            }
        }
        internal static FanModeInfo ReadModeForTelemetry(ManagementObject o) { return Read(o); }
        internal static string ProbeSpeed(ManagementObject o) {
            const string getter="GetGamingFanSpeed",setter="SetGamingFanSpeed";
            string schema;
            try {using(var p=Input(o,setter,CimType.UInt64)){}schema="Set UInt64 presente (sondagem sem escrita)";}
            catch(Exception ex){schema="Set não validado: "+ex.Message;}
            return schema+" | CPU id=1 "+ProbeOne(o,getter,1)+" | GPU id=4 "+ProbeOne(o,getter,4);
        }
        static string ProbeOne(ManagementObject o,string getter,uint id) {
            try {
                using(var p=Input(o,getter,CimType.UInt32)) {
                    p["gmInput"]=id;
                    using(var r=o.InvokeMethod(getter,p,new InvokeMethodOptions {Timeout=TimeSpan.FromSeconds(3)})) {
                        if(r==null||!(r["gmOutput"] is ulong))return "retorno não UInt64";
                        ulong raw=(ulong)r["gmOutput"];
                        int value=(int)((raw>>8)&255UL);
                        return "raw="+DiagnosticLog.Raw(raw)+" status="+(raw&255UL)+(((raw&~0xFFFFUL)==0&&(raw&255UL)==0&&value<=100)?" percentual informado="+value:" leitura não validada");
                    }
                }
            }catch(Exception ex){return "erro="+ex.Message;}
        }
        public static FanModeInfo Read(Reading r) {
            using(var o = Locate(r)) {
                // Inspect setter signature without invoking it, before enabling any controls.
                using(var schema = Input(o, SetName, CimType.UInt64)) { }
                return Read(o);
            }
        }
        // Protocol cross-checked against acer-wmi patch v4 and nitrosense-linux.
        // Custom mode is not evidence of actual fan speed; caller must check tachometers.
        internal static int ReadPercent(ManagementObject o,uint id) {
            if(id!=1&&id!=4)throw new ArgumentOutOfRangeException("id");
            using(var p=Input(o,"GetGamingFanSpeed",CimType.UInt32)) {
                p["gmInput"]=id;
                using(var result=o.InvokeMethod("GetGamingFanSpeed",p,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(3)})) {
                    if(result==null||!(result["gmOutput"] is ulong))throw new InvalidOperationException("PWM: retorno inválido.");
                    ulong raw=(ulong)result["gmOutput"];
                    int value=(int)((raw>>8)&255UL);
                    DiagnosticLog.Write("PWM_RAW","id="+id+" retorno="+DiagnosticLog.Raw(raw));
                    if((raw&~0xFFFFUL)!=0||(raw&255UL)!=0||value>100)throw new InvalidOperationException("PWM: leitura recusada "+DiagnosticLog.Raw(raw));
                    return value;
                }
            }
        }
        static void CheckedCustomWrite(ManagementObject o,string method,ulong payload,Func<bool> permitted) {
            if(!permitted()||SystemInformation.PowerStatus.PowerLineStatus!=PowerLineStatus.Online)throw new InvalidOperationException("Comando percentual cancelado ou alimentação indisponível.");
            using(var p=Input(o,method,CimType.UInt64)) {
                p["gmInput"]=payload;
                if(!permitted()||SystemInformation.PowerStatus.PowerLineStatus!=PowerLineStatus.Online)throw new InvalidOperationException("Amostra expirada ou supervisão encerrada.");
                using(var output=o.InvokeMethod(method,p,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(3)})) {
                    object code=output==null?null:output["gmOutput"];
                    DiagnosticLog.Write("PWM_WRITE",method+" payload="+DiagnosticLog.Raw(payload)+" retorno="+Convert.ToString(code,CultureInfo.InvariantCulture));
                    if(!Hardware.WriteSucceeded(code)&&!(code is ulong&&(ulong)code==0))throw new InvalidOperationException("Firmware recusou "+method);
                }
            }
        }
        static void SetPercent(ManagementObject o,uint id,int percent,Func<bool> permitted) {
            if((id!=1&&id!=4)||percent<ProgressiveFanCurve.Minimum||percent>100)throw new ArgumentOutOfRangeException("percent");
            CheckedCustomWrite(o,"SetGamingFanSpeed",(ulong)id|((ulong)percent<<8),permitted);
        }
#if DEV_TEST
        // Diagnostic only. The CPU mask leaves the GPU fan mode untouched.
        internal static void TestCpuOnly(Reading identity, Func<bool> permitted, int round = 0, Action<string> progress = null) {
            int baselineRpm;
            WaitForCpuOnlyReady(identity, permitted, out baselineRpm, progress);

            var actual = Hardware.Run(null, null);
            if (!Compatible(actual) || !String.Equals(actual.Identity, identity.Identity, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Identidade do firmware mudou.");

            bool attempted = false;
            try {
                using (var o = Locate(actual)) {
                    if (!Read(o).IsMode(1)) throw new InvalidOperationException("O teste começa somente com as duas ventoinhas em Auto.");
                    DiagnosticLog.Write("CPU_ONLY_TEST", "início: CPU=" + baselineRpm + " RPM; GPU em Auto");
                    // Preload only CPU. Never enable Custom if the target cannot be read back.
                    if (progress != null) progress("Confirmando CPU em 55% e GPU em Auto");
                    attempted = true;
                    SetPercent(o, 1, 55, permitted);
                    if (ReadPercent(o, 1) != 55 || !Read(o).IsMode(1))
                        throw new InvalidOperationException("Pré-carga da CPU não confirmada em Auto.");
                    CheckedCustomWrite(o, SetName, 0x030001UL, permitted);
                    var observed = Read(o);
                    if (observed.Cpu != 3 || observed.Gpu != 1 || ReadPercent(o, 1) != 55)
                        throw new InvalidOperationException("Firmware não confirmou CPU Personalizada e GPU Auto.");
                    // Verify mode and conditions on every read, including during a comparison.
                    int rpm = 0;
                    int count = round == 0 ? 2 : 10;
                    for (int i = 0; i < count; i++) {
                        Thread.Sleep(round == 0 ? 1000 : 2000);
                        if (!permitted()) throw new InvalidOperationException("Teste interrompido.");
                        var sample = Sensors.Read(identity, false);
                        if (!MainForm.CpuOnlyTestSample(sample, 3, out rpm))
                            throw new InvalidOperationException("Modo ou condições térmicas deixaram de ser confirmados.");
                        if (progress != null) progress("Amostra " + (i + 1) + " de " + count);
                        if (round != 0) LogComparison(sample, round, "CPU55", i + 1);
                        DiagnosticLog.Write("CPU_ONLY_TEST", "modo=" + DiagnosticLog.Raw(sample.ObservedMode.Raw) +
                            " CPU=" + sample.Values[3] + " GPU=" + sample.Values[4] + " ESIF=" + sample.Values[0]);
                    }
                    if (rpm < baselineRpm + 120)
                        throw new InvalidOperationException("O modo misto respondeu, mas o aumento de RPM da CPU não foi confirmado.");
                }
            } finally {
                if (attempted) {
                    if (progress != null) progress("Restaurando e confirmando Auto nas duas ventoinhas");
                    try {
                        var observed = Read(actual);
                        if (!observed.IsMode(2)) {
                            Write(actual, observed.Raw, 1);
                            DiagnosticLog.Write("CPU_ONLY_TEST", "fim: Auto confirmado nas duas ventoinhas");
                        } else {
                            throw new InvalidOperationException("Máximo ativo após o teste; confira o painel.");
                        }
                    } catch (Exception ex) {
                        DiagnosticLog.Write("CPU_ONLY_RESTORE_ERROR", ex.Message);
                        throw new InvalidOperationException("Auto não confirmado. Verifique as ventoinhas e selecione Auto no painel se necessário.", ex);
                    }
                }
            }
        }
        internal static void CompareCpuOnly(Reading identity, Func<bool> permitted,
                                            Action<int,string> report = null) {
            if (identity.Calibration != 0) throw new InvalidOperationException("Calibração ativa.");
            DiagnosticLog.Write("CPU_COMPARE", "início: 3 pares Auto/CPU55; 10 amostras por fase");
            int step = 1;
            for (int round = 1; round <= 3; round++) {
                for (int phase = 0; phase < 2; phase++) {
                    bool boost = phase == round % 2;
                    int current = ++step;
                    Action<string> progress = detail => {
                        if (report != null) report(current, "Par " + round + " · " +
                            (boost ? "Reforço só na CPU" : "Auto da Acer") + "\r\n" + detail);
                    };
                    progress("Preparando a fase");
                    if (boost) TestCpuOnly(identity, permitted, round, progress);
                    else {
                        WaitForAutoSettling(identity, permitted, progress);
                        MeasureAuto(identity, permitted, round, progress);
                    }
                }
            }
            DiagnosticLog.Write("CPU_COMPARE", "fim: seis fases concluídas");
        }

        static SensorBatch ReadComparisonAuto(Reading identity, Func<bool> permitted, out int rpm) {
            if (!permitted()) throw new InvalidOperationException("Comparação interrompida.");
            var sample = Sensors.Read(identity, false);
            if (!MainForm.CpuOnlyTestSample(sample, 1, out rpm))
                throw new InvalidOperationException("Amostra em Auto recusada. " + MainForm.CpuOnlyWaitReason(sample, rpm));
            return sample;
        }

        static void WaitForAutoSettling(Reading identity, Func<bool> permitted, Action<string> progress) {
            int rpm;
            WaitForCpuOnlyReady(identity, permitted, out rpm, progress);
        }

        static void WaitForCpuOnlyReady(Reading identity, Func<bool> permitted, out int rpm, Action<string> progress) {
            rpm = -1;
            if (identity.Calibration != 0) throw new InvalidOperationException("Calibração ativa.");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            string lastReason = "";
            int consecutive = 0;
            while (timer.Elapsed.TotalSeconds < 35) {
                if (!permitted()) throw new InvalidOperationException("Teste cancelado. Confira a alimentação pela tomada.");
                var sample = Sensors.Read(identity, false);
                if (!permitted()) throw new InvalidOperationException("Teste cancelado. Confira a alimentação pela tomada.");
                if (sample.ObservedMode != null && !sample.ObservedMode.IsMode(1))
                    throw new InvalidOperationException("Selecione Auto nas duas ventoinhas antes do teste.");
                if (timer.Elapsed.TotalSeconds >= 35) break;

                bool valid = MainForm.CpuOnlyTestSample(sample, 1, out rpm) && rpm < 3500;
                consecutive = valid ? consecutive + 1 : 0;
                if (consecutive >= 2) return;

                string reason = valid ? "Confirmando a segunda leitura em Auto." :
                    MainForm.CpuOnlyWaitReason(sample, rpm);
                if (reason != lastReason) {
                    DiagnosticLog.Write("CPU_ONLY_WAIT", reason);
                    if (progress != null) progress(reason);
                    lastReason = reason;
                }
                Thread.Sleep(1000);
            }
            throw new InvalidOperationException("Condições do teste não confirmadas em 35 s. " + lastReason);
        }

        static bool CanRepeatAutoPhase(SensorBatch sample, int rpm) {
            return sample.ObservedMode != null && sample.ObservedMode.IsMode(1) &&
                !sample.GpuDormant && rpm > 0 && MainForm.CpuOnlySampleCool(sample) &&
                sample.GpuSource != null &&
                sample.GpuSource.StartsWith("Windows PnP: D3 em verificação", StringComparison.Ordinal);
        }

        static void MeasureAuto(Reading identity, Func<bool> permitted, int round, Action<string> progress) {
            var samples = new SensorBatch[10];
            for (int attempt = 0; attempt < 2; attempt++) {
                bool restart = false;
                for (int i = 0; i < samples.Length; i++) {
                    Thread.Sleep(2000);
                    if (!permitted()) throw new InvalidOperationException("Comparação interrompida.");
                    var sample = Sensors.Read(identity, false);
                    int rpm;
                    if (!MainForm.CpuOnlyTestSample(sample, 1, out rpm)) {
                        var reason = MainForm.CpuOnlyWaitReason(sample, rpm);
                        if (attempt != 0 || !CanRepeatAutoPhase(sample, rpm))
                            throw new InvalidOperationException("Amostra em Auto recusada. " + reason);
                        DiagnosticLog.Write("CPU_COMPARE_RETRY", "par="+round+" fase Auto descartada. "+reason);
                        if (progress != null) progress("Confirmando novamente o repouso da GPU");
                        WaitForAutoSettling(identity, permitted, progress);
                        restart = true;
                        break;
                    }
                    samples[i] = sample;
                    if (progress != null) progress("Amostra " + (i + 1) + " de " + samples.Length);
                }
                if (restart) continue;
                for (int i = 0; i < samples.Length; i++)
                    LogComparison(samples[i], round, "Auto", i + 1);
                return;
            }
        }

        static void LogComparison(SensorBatch sample, int round, string phase, int index) {
            DiagnosticLog.Write("CPU_COMPARE_SAMPLE", "par="+round+" fase="+phase+" amostra="+index+
                " ESIF="+sample.Values[0]+" CPU="+sample.Values[3]+" GPU="+sample.Values[4]+
                " usoCPU="+sample.CpuUsage+" GPUrepouso="+sample.GpuDormant+
                " modo="+DiagnosticLog.Raw(sample.ObservedMode.Raw)+" tick="+sample.TemperatureTick);
        }
#endif
        public static FanModeInfo WriteProgressive(Reading r,ulong expected,int oldCpu,int oldGpu,int cpu,int gpu,Func<bool> permitted) {
            if(cpu<ProgressiveFanCurve.Minimum||cpu>100||gpu<ProgressiveFanCurve.Minimum||gpu>100)throw new ArgumentOutOfRangeException("cpu/gpu");
            var actual=Hardware.Run(null,null);
            if(!Compatible(actual)||!String.Equals(actual.Identity,r.Identity,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Identidade do firmware mudou.");
            using(var o=Locate(actual)) {
                FanModeInfo before=Read(o);
                if(before.Raw!=expected)throw new InvalidOperationException("Modo alterado externamente.");
                if(before.IsMode(1)) {
                    // Experimental direct takeover: preload conservative nonzero targets, verify before switching.
                    if(cpu<50||gpu<40)throw new InvalidOperationException("Entrada Auto exige CPU >=50% e GPU >=40%.");
                    SetPercent(o,1,cpu,permitted);SetPercent(o,4,gpu,permitted);
                    if(ReadPercent(o,1)!=cpu||ReadPercent(o,4)!=gpu||!Read(o).IsMode(1))throw new InvalidOperationException("Pré-carga em Auto não confirmada.");
                    CheckedCustomWrite(o,SetName,0xC30009UL,permitted);
                    if(!Read(o).IsMode(3))throw new InvalidOperationException("Modo Custom não confirmado.");
                    SetPercent(o,1,cpu,permitted);SetPercent(o,4,gpu,permitted);
                } else if(before.IsMode(2)) {
                    if(cpu!=100||gpu!=100)throw new InvalidOperationException("Entrada em Custom somente com 100/100.");
                    // Preload high targets BEFORE custom, to avoid enabling stored zero/low values.
                    // Some firmware rejects preloading; fail closed and keep verified Max.
                    SetPercent(o,1,100,permitted);SetPercent(o,4,100,permitted);
                    // Require observable high targets before enabling custom (no blind transition).
                    if(ReadPercent(o,1)!=100||ReadPercent(o,4)!=100)throw new InvalidOperationException("Pré-carga 100/100 não confirmada em Máximo; Custom não habilitado.");
                    CheckedCustomWrite(o,SetName,0xC30009UL,permitted);
                    if(!Read(o).IsMode(3))throw new InvalidOperationException("Modo Custom não confirmado.");
                    SetPercent(o,1,100,permitted);SetPercent(o,4,100,permitted);
                } else if(before.IsMode(3)) {
                    if(ReadPercent(o,1)!=oldCpu||ReadPercent(o,4)!=oldGpu)throw new InvalidOperationException("Alvo percentual mudou externamente.");
                    // Increases first, decreases last. Recheck the permit before each write.
                    if(cpu>oldCpu)SetPercent(o,1,cpu,permitted);
                    if(gpu>oldGpu)SetPercent(o,4,gpu,permitted);
                    if(cpu<oldCpu)SetPercent(o,1,cpu,permitted);
                    if(gpu<oldGpu)SetPercent(o,4,gpu,permitted);
                } else throw new InvalidOperationException("Modo de origem não permitido para Custom.");
                Thread.Sleep(300);
                FanModeInfo after=Read(o);int c=ReadPercent(o,1),g=ReadPercent(o,4);
                DiagnosticLog.Write("PWM_CONFIRM","modo="+DiagnosticLog.Raw(after.Raw)+" CPU="+c+" GPU="+g+" alvos="+cpu+"/"+gpu);
                if(!after.IsMode(3)||c!=cpu||g!=gpu)throw new InvalidOperationException("Modo/percentuais não confirmados.");
                return after;
            }
        }
        public static FanModeInfo Write(Reading r, ulong expected, int target, bool requireAc = false, Func<bool> permitWrite = null, bool observeMax=false) {
            if(target != 1 && target != 2) throw new ArgumentOutOfRangeException("target");
            // Recheck actual hardware identity, rather than trusting a cached model after resume.
            var actual = Hardware.Run(null, null);
            if(!Compatible(actual) || !String.Equals(r.Identity, actual.Identity, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Identidade do firmware mudou.");
            using(var o = Locate(actual)) {
                FanModeInfo before = Read(o);
                // Auto must be explicitly reapplied even if the firmware already reports Auto.
                // Max remains unchanged if already selected; no additional write.
                DiagnosticLog.Write("FAN_REQUEST","alvo="+target+" esperado="+DiagnosticLog.Raw(expected)+" antes="+DiagnosticLog.Raw(before.Raw));
                if(target == 2 && before.IsMode(target)) {DiagnosticLog.Write("FAN_NOOP","Máximo já informado");return before;}
                if(before.Raw != expected) throw new InvalidOperationException("Modo mudou externamente. Consulte novamente.");
                if((target == 2 || requireAc) && SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Online)
                    throw new InvalidOperationException("Alimentação pela tomada necessária para este comando.");
                using(var p = Input(o, SetName, CimType.UInt64)) {
                    p["gmInput"] = target == 1 ? AutoPayload : MaxPayload;
                    if(permitWrite!=null && !permitWrite())throw new InvalidOperationException("Supervisão encerrada ou amostra expirada antes da escrita.");
                    using(var result = o.InvokeMethod(SetName, p, new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) })) {
                        if(result == null) throw new InvalidOperationException("Escrita sem resposta.");
                        object code = result["gmOutput"];
                        DiagnosticLog.Write("FAN_REPLY","payload="+DiagnosticLog.Raw((ulong)p["gmInput"])+" retorno="+Convert.ToString(code,CultureInfo.InvariantCulture));
                        if(!Hardware.WriteSucceeded(code) && !(code is ulong && (ulong)code == 0))
                            throw new InvalidOperationException("Firmware recusou o modo solicitado.");
                    }
                }
                Thread.Sleep(800);
                FanModeInfo after = Read(o);
                DiagnosticLog.Write("FAN_CONFIRM_1",DiagnosticLog.Raw(after.Raw));
                if(!after.IsMode(target)) throw new InvalidOperationException("Modo não confirmado após escrita.");
                // Keep both confirmation deadlines. A read-only ESIF observation within
                // the existing wait is diagnostic, not a substitute for a complete safety batch.
                var wait=System.Diagnostics.Stopwatch.StartNew();
                if(target==2&&observeMax&&(permitWrite==null||permitWrite())){
                    Thread.Sleep(400);
                    var probe=System.Diagnostics.Stopwatch.StartNew();
                    string value=IndependentTemperatures.ReadCpu(250);
                    DiagnosticLog.Write("FAN_WAIT_ESIF",value+";"+DiagnosticLog.CompactNumber(probe.Elapsed.TotalMilliseconds));
                }
                Thread.Sleep(Math.Max(0,1800-(int)Math.Min(1800,wait.ElapsedMilliseconds)));
                after = Read(o);
                DiagnosticLog.Write("FAN_CONFIRM_2",DiagnosticLog.Raw(after.Raw));
                if(!after.IsMode(target)) throw new InvalidOperationException("Modo alterado externamente após a escrita.");
                return after;
            }
        }
    }

    // Monotonic state for gradual changes. No hardware calls in this policy.
}
