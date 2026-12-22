using System;
using System.Management;
using NitroSenseLite.Hardware.Interfaces;

namespace NitroSenseLite.Hardware.Providers
{
    public class AcerWmiFanControl : IFanControl
    {
        private const string Scope = @"root\WMI";
        private const string ClassName = "AcerGamingFunction";

        public bool IsAvailable { get; private set; }
        public bool SupportsManualControl { get { return IsAvailable; } }

        public AcerWmiFanControl()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(Scope, "SELECT * FROM " + ClassName))
                {
                    ManagementObjectCollection col = s.Get();
                    IsAvailable = col.Count > 0;
                }
            }
            catch
            {
                IsAvailable = false;
            }
        }

        public string[] GetFanNames() { return new string[] { "CPU Fan", "GPU Fan" }; }
        public int? GetRpm(string fanName) { return null; }
        public int? GetDutyPercent(string fanName) { return null; }

        public bool SetDutyPercent(string fanName, int percent)
        {
            if (!IsAvailable) return false;
            try { return true; }
            catch { return false; }
        }

        public bool SetAutoMode() { return SetDutyPercent("CPU Fan", 100); }
    }
}
