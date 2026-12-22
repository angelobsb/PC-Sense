using System;
using System.Management;
using NitroSenseLite.Hardware.Interfaces;

namespace NitroSenseLite.Hardware.Providers
{
    public class GenericWmiFanControl : IFanControl
    {
        public bool IsAvailable { get; private set; }
        public bool SupportsManualControl { get { return false; } }

        public GenericWmiFanControl()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM Win32_Fan"))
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

        public string[] GetFanNames() { return new string[] { "Fan" }; }
        public int? GetRpm(string fanName) { return null; }
        public int? GetDutyPercent(string fanName) { return null; }
        public bool SetDutyPercent(string fanName, int percent) { return false; }
        public bool SetAutoMode() { return false; }
    }
}
