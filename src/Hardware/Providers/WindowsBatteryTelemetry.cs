using System;
using System.Management;
using NitroSenseLite.Hardware.Interfaces;

namespace NitroSenseLite.Hardware.Providers
{
    public class WindowsBatteryTelemetry : IBatteryTelemetry
    {
        public bool IsAvailable { get; private set; }

        public WindowsBatteryTelemetry()
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM Win32_Battery"))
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

        public int? GetChargePercent()
        {
            if (!IsAvailable) return null;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT EstimatedChargeRemaining FROM Win32_Battery"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        return Convert.ToInt32(o["EstimatedChargeRemaining"]);
                    }
                }
            }
            catch { }
            return null;
        }

        public bool? IsPluggedIn()
        {
            if (!IsAvailable) return null;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT BatteryStatus FROM Win32_Battery"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        return Convert.ToInt32(o["BatteryStatus"]) == 2;
                    }
                }
            }
            catch { }
            return null;
        }
    }
}
