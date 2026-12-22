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
    static class KeyboardControl {
        const uint Hotkey = 0x84;
        const uint TimeoutQuery = 0x00080000u | (Hotkey << 8) | 0x01u;
        static ManagementObject Locate() {
            using(var search = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM APGeAction"))
            using(var items = search.Get()) {
                if(items.Count != 1) throw new InvalidOperationException("Interface APGeAction ausente ou ambígua.");
                foreach(ManagementObject raw in items) {
                    using(raw) {
                        if(!String.Equals(Convert.ToString(raw["InstanceName"]), @"ACPI\PNP0C14\APGe_0", StringComparison.OrdinalIgnoreCase) || !(raw["Active"] is bool) || !(bool)raw["Active"]) throw new InvalidOperationException("Instância de teclado não coincide com a interface ativa esperada.");
                        var clone = new ManagementObject(raw.Path.Path);
                        try { clone.Get(); return clone; } catch { clone.Dispose(); throw; }
                    }
                }
            }
            throw new InvalidOperationException("APGeAction não localizado.");
        }
        static PropertyData SingleParameter(ManagementBaseObject p) {
            if(p == null || p.Properties.Count != 1) throw new InvalidOperationException("Assinatura WMI inesperada.");
            return p.Properties.Cast<PropertyData>().Single();
        }
        static ulong QueryRaw(ManagementObject o) {
            using(var input = o.GetMethodParameters("GetFunction")) {
                var arg = SingleParameter(input);
                if(arg.IsArray || arg.Type != CimType.UInt32) throw new InvalidOperationException("GetFunction não expõe UInt32 esperado.");
                input[arg.Name] = TimeoutQuery;
                using(var output = o.InvokeMethod("GetFunction", input, new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) })) {
                    if(output == null || !(output["uiOutput"] is ulong)) throw new InvalidOperationException("GetFunction sem retorno UInt64.");
                    ulong raw = (ulong)output["uiOutput"];
                    return raw;
                }
            }
        }
        public static KeyboardTimeoutInfo Read() {
            using(var o = Locate()) {
                ulong raw = QueryRaw(o);
                int brightness = (int)((raw >> 32) & 255UL);
                int seconds = (int)((raw >> 40) & 255UL);
                if((raw & 0x00080000UL) == 0 || (raw & 255UL) != 0 || (raw & ~0x0000FFFF00080000UL) != 0 || (seconds != 0 && seconds != 30) || brightness > 100) throw new InvalidOperationException("Resposta do teclado não validada. Nenhuma alteração autorizada.");
                return new KeyboardTimeoutInfo {
                    Supported = true,
                    TimeoutEnabled = seconds > 0,
                    TimeoutSeconds = seconds,
                    Brightness = brightness,
                    Raw = raw
                };
            }
        }
        public static KeyboardTimeoutInfo Write(bool timeoutEnabled, ulong expectedRaw) {
            using(var o = Locate()) {
                KeyboardTimeoutInfo before = Read();
                if(before.Raw != expectedRaw) throw new InvalidOperationException("Estado do teclado mudou desde a consulta. Leia novamente antes de alterar.");
                if(before.TimeoutEnabled == timeoutEnabled) return before;
                int brightness = before.Brightness; // never substitute an assumed brightness
                if(brightness < 0 || brightness > 100) throw new InvalidOperationException("Campo de brilho fora da faixa esperada.");
                using(var input = o.GetMethodParameters("SetFunction")) {
                    var arg = SingleParameter(input);
                    if(arg.IsArray || arg.Type != CimType.UInt64) throw new InvalidOperationException("SetFunction não expõe UInt64 esperado.");
                    ulong payload = 0x02UL | ((ulong)Hotkey << 8) | 0x00080000UL | ((ulong)(byte)brightness << 32) | (timeoutEnabled ? (30UL << 40) : 0UL);
                    input[arg.Name] = payload;
                    using(var output = o.InvokeMethod("SetFunction", input, new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) })) {
                        if(output == null || output["uiOutput"] == null) throw new InvalidOperationException("SetFunction sem resposta.");
                        uint code = Convert.ToUInt32(output["uiOutput"], CultureInfo.InvariantCulture);
                        if(code != 0) throw new InvalidOperationException("Firmware recusou o ajuste de retroiluminação (código 0x" + code.ToString("X") + ").");
                    }
                }
                Thread.Sleep(900);
                KeyboardTimeoutInfo after = Read();
                if(after.TimeoutSeconds != (timeoutEnabled ? 30 : 0) || after.Brightness != before.Brightness) throw new InvalidOperationException("O novo estado da retroiluminação não foi confirmado na leitura WMI.");
                return after;
            }
        }
    }



}
