using System;
using System.Globalization;
using System.Management;

namespace NitroControleLite
{
    internal static class FanControlUniversal
    {
        private static bool? _hasAcer;

        public static bool SupportsManualControl
        {
            get { return HasAcerWmi(); }
        }

        public static bool HasAnyFanTelemetry
        {
            get
            {
                if (HasAcerWmi()) return true;
                try
                {
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT * FROM Win32_Fan"))
                    {
                        if (s.Get().Count > 0) return true;
                    }
                }
                catch { }
                return NitroSenseLite.Hardware.Providers.LhmProvider.Instance.GetCpuFanRpm().HasValue
                    || NitroSenseLite.Hardware.Providers.LhmProvider.Instance.GetGpuFanRpm().HasValue;
            }
        }

        public static bool HasAcerWmi()
        {
            if (_hasAcer.HasValue) return _hasAcer.Value;
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM AcerGamingFunction"))
                {
                    _hasAcer = s.Get().Count > 0;
                }
            }
            catch
            {
                _hasAcer = false;
            }
            return _hasAcer.Value;
        }

        public static int? GetCpuFanRpm()
        {
            float? rpm = NitroSenseLite.Hardware.Providers.LhmProvider.Instance.GetCpuFanRpm();
            if (rpm.HasValue) return (int)Math.Round(rpm.Value);
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("root\\CIMV2", "SELECT DesiredSpeed FROM Win32_Fan"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        object v = o["DesiredSpeed"];
                        if (v != null)
                        {
                            double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                            if (d > 0) return (int)d;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static int? GetGpuFanRpm()
        {
            float? rpm = NitroSenseLite.Hardware.Providers.LhmProvider.Instance.GetGpuFanRpm();
            return rpm.HasValue ? (int?)Math.Round(rpm.Value) : null;
        }
    }
}