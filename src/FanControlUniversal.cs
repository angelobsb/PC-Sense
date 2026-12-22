using System;
using System.Globalization;
using System.Management;

namespace NitroControleLite
{
    internal static class FanControlUniversal
    {
        public static bool SupportsManualControl { get { return false; } }
        public static bool HasAnyFanTelemetry { get { return false; } }
        public static bool HasAcerWmi() { return false; }
        public static int? GetCpuFanRpm() { return null; }
        public static int? GetGpuFanRpm() { return null; }
    }
}