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
    sealed class Reading {
        public string Model, Bios, Instance;
        public int Limit, Calibration, Functions;
        public string Identity { get { return Model + "|" + Bios + "|" + Instance; } }
    }

    sealed class KeyboardTimeoutInfo {
        public bool Supported;
        public bool TimeoutEnabled;
        public int TimeoutSeconds;
        public int Brightness;
        public ulong Raw;
    }

    sealed class BatteryChargeReading {
        public string State = "—";
        public double? Watts;
    }

    static class BatteryChargeTelemetry {
        const uint RelativeCapacity = 0x40000000u;

        static bool HasAbsoluteUnits(string instance) {
            // The Windows battery class can report relative rates instead of mW.
            // Only display watts when the matching battery declares absolute units.
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, Active, Capabilities FROM BatteryStaticData")) {
                search.Options.Timeout = TimeSpan.FromSeconds(3);
                using(var items = search.Get()) {
                    int matches = 0;
                    bool absolute = false;
                    foreach(ManagementObject item in items) using(item) {
                        if(!(item["Active"] is bool) || !(bool)item["Active"] || !String.Equals(instance, item["InstanceName"] as string, StringComparison.OrdinalIgnoreCase)) continue;
                        matches++;
                        object flags = item["Capabilities"];
                        absolute = flags is uint && (((uint)flags & RelativeCapacity) == 0);
                    }
                    return matches == 1 && absolute;
                }
            }
        }

        public static BatteryChargeReading Read() {
            var result = new BatteryChargeReading();
            string instance = null;
            long rate = -1;
            bool charging = false, discharging = false;
            int matches = 0;
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT InstanceName, Active, Charging, Discharging, ChargeRate FROM BatteryStatus")) {
                search.Options.Timeout = TimeSpan.FromSeconds(3);
                using(var items = search.Get()) {
                    foreach(ManagementObject item in items) using(item) {
                        if(!(item["Active"] is bool) || !(bool)item["Active"]) continue;
                        matches++;
                        if(!(item["Charging"] is bool) || !(item["Discharging"] is bool)) return result;
                        charging = (bool)item["Charging"];
                        discharging = (bool)item["Discharging"];
                        instance = item["InstanceName"] as string;
                        object raw = item["ChargeRate"];
                        // Accept signed or unsigned WMI representation; reject unknown rates.
                        rate = raw is uint ? (long)(uint)raw : raw is int ? (long)(int)raw : -1;
                    }
                }
            }
            if(matches != 1 || (charging && discharging)) return result;
            result.State = charging ? "Carregando" : discharging ? "Descarregando" : "Sem carregar";
            if(rate == 0) result.Watts = 0;
            else if(charging && rate > 0 && rate <= Int32.MaxValue && !String.IsNullOrEmpty(instance)) {
                try { if(HasAbsoluteUnits(instance)) result.Watts = rate / 1000.0; }
                catch(Exception) { /* State remains valid even if units cannot be confirmed. */ }
            }
            return result;
        }
    }

    static class Hardware {
        const string GetName = "GetBatteryHealthControlStatus", SetName = "SetBatteryHealthControl";
        static string One(string query, string field) {
            using(var search = new ManagementObjectSearcher(@"root\cimv2", query))
            using(var items = search.Get()) {
                if(items.Count != 1) throw new InvalidOperationException("Identificação do computador ambígua: " + field);
                foreach(ManagementObject item in items) using(item) return Convert.ToString(item[field], CultureInfo.InvariantCulture);
            }
            throw new InvalidOperationException("Identificação indisponível: " + field);
        }
        static void Param(ManagementBaseObject input, string name, bool array) {
            var p = input.Properties[name];
            if(p == null || p.Type != CimType.UInt8 || p.IsArray != array) throw new InvalidOperationException("Assinatura WMI diferente da esperada: " + name);
        }
        static ManagementBaseObject Input(ManagementObject o, bool write) {
            var p = o.GetMethodParameters(write ? SetName : GetName);
            try {
                if(p == null || p.Properties.Count != (write ? 4 : 3)) throw new InvalidOperationException("Quantidade inesperada de parâmetros WMI.");
                Param(p, "uBatteryNo", false);
                Param(p, write ? "uFunctionMask" : "uFunctionQuery", false);
                Param(p, write ? "uReservedIn" : "uReserved", true);
                if(write) Param(p, "uFunctionStatus", false);
                p["uBatteryNo"] = (byte)1;
                p[write ? "uFunctionMask" : "uFunctionQuery"] = (byte)1;
                p[write ? "uReservedIn" : "uReserved"] = new byte[write ? 5 : 2];
                return p;
            } catch { if(p != null) p.Dispose(); throw; }
        }
        internal static bool WriteSucceeded(object code) {
            return (code is byte && (byte)code == 0) || (code is ushort && (ushort)code == 0) || (code is uint && (uint)code == 0);
        }
        static int ByteValue(object v) {
            if(v is byte) return (byte)v;
            throw new InvalidOperationException("Resposta WMI não é um byte válido.");
        }
        static byte[] ArrayValue(object v, int min) {
            byte[] a = v as byte[];
            if(a == null || a.Length < min) throw new InvalidOperationException("Resposta WMI ausente ou incompleta.");
            return a;
        }
        static Reading Read(ManagementObject o, string model, string bios, string instance) {
            using(var input = Input(o, false))
            using(var output = o.InvokeMethod(GetName, input, new InvokeMethodOptions())) {
                if(output == null) throw new InvalidOperationException("Sem resposta do firmware.");
                if(ArrayValue(output["uReturn"], 1)[0] != 0) throw new InvalidOperationException("Firmware recusou consulta de limite.");
                byte[] status = ArrayValue(output["uFunctionStatus"], 2);
                int functions = ByteValue(output["uFunctionList"]);
                if((functions & 1) == 0 || status[0] > 1 || status[1] > 1) throw new InvalidOperationException("Suporte ou estado do limite não confirmado pelo firmware.");
                return new Reading { Model = model, Bios = bios, Instance = instance, Limit = status[0] == 1 ? 80 : 100, Calibration = status[1], Functions = functions };
            }
        }
        public static Reading Run(int? target, string authorizedIdentity) {
            string manufacturer = One("SELECT Manufacturer FROM Win32_ComputerSystem", "Manufacturer");
            string model = One("SELECT Model FROM Win32_ComputerSystem", "Model");
            string bios = One("SELECT SMBIOSBIOSVersion FROM Win32_BIOS", "SMBIOSBIOSVersion");
            if(manufacturer.IndexOf("Acer", StringComparison.OrdinalIgnoreCase) < 0 || !Regex.IsMatch(model, @"\bANV15-52(?:\b|-)", RegexOptions.IgnoreCase) || String.IsNullOrWhiteSpace(bios))
                return new Reading { Model = "PC Genérico", Bios = "N/D", Instance = "", Limit = 100, Calibration = 0, Functions = 0 };
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM BatteryControl"))
            using(var items = search.Get()) {
                if(items.Count != 1) throw new InvalidOperationException("Interface BatteryControl indisponível ou ambígua. Nenhuma escrita autorizada.");
                foreach(ManagementObject o in items) using(o) {
                    string instance = Convert.ToString(o["InstanceName"]);
                    if(!String.Equals(instance, @"ACPI\PNP0C14\APGe_0", StringComparison.OrdinalIgnoreCase)) return new Reading { Model = "PC Genérico", Bios = "N/D", Instance = "", Limit = 100, Calibration = 0, Functions = 0 };
                    if(!(o["Active"] is bool) || !(bool)o["Active"]) throw new InvalidOperationException("Instância WMI não ativa.");
                    using(var schema = Input(o, true)) { }
                    Reading before = Read(o, model, bios, instance);
                    if(!target.HasValue) return before;
                    if(target.Value != 80 && target.Value != 100) throw new InvalidOperationException("Limite inválido.");
                    if(!String.Equals(authorizedIdentity, before.Identity, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Identidade do firmware alterada. Consulte novamente.");
                    if(!String.Equals(model, "Nitro ANV15-52", StringComparison.OrdinalIgnoreCase) || !String.Equals(bios, "V1.60", StringComparison.OrdinalIgnoreCase)) return new Reading { Model = "PC Genérico", Bios = "N/D", Instance = "", Limit = 100, Calibration = 0, Functions = 0 };
                    if(before.Calibration != 0) throw new InvalidOperationException("Calibração de bateria ativa. Alteração bloqueada.");
                    if(before.Limit == target.Value) return before;
                    using(var input = Input(o, true)) {
                        input["uFunctionStatus"] = (byte)(target.Value == 80 ? 1 : 0);
                        using(var output = o.InvokeMethod(SetName, input, new InvokeMethodOptions())) {
                            if(output == null) throw new InvalidOperationException("Escrita sem resposta.");
                            object code = output["uReturn"];
                            if(!WriteSucceeded(code)) throw new InvalidOperationException("Retorno de escrita inesperado ou erro do firmware.");
                        }
                    }
                    Thread.Sleep(700);
                    Reading after = Read(o, model, bios, instance);
                    if(after.Limit != target.Value || after.Calibration != 0) throw new InvalidOperationException("Alteração não confirmada pelo firmware.");
                    return after;
                }
            }
            throw new InvalidOperationException("Instância não encontrada.");
        }
    }

}
