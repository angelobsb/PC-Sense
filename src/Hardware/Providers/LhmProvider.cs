using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using LibreHardwareMonitor.Hardware;
using NitroSenseLite.Hardware.Interfaces;
using NitroControleLite;

namespace NitroSenseLite.Hardware.Providers
{
    public class LhmProvider : ICpuTelemetry, IGpuTelemetry
    {
        private static readonly object Sync = new object();
        private static LhmProvider instance;

        public static LhmProvider Instance
        {
            get
            {
                lock (Sync)
                {
                    if (instance == null) instance = new LhmProvider();
                    return instance;
                }
            }
        }

        private Computer computer;
        private IHardware cpu;
        private IHardware gpu;
        private IHardware memory;
        private IHardware motherboard;

        public LhmProvider()
        {
            try
            {
                computer = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMotherboardEnabled = true,
                    IsControllerEnabled = true,
                    IsMemoryEnabled = true,
                    IsStorageEnabled = true,
                    IsNetworkEnabled = true,
                    
                };
                computer.Open();
                Discover();
            }
            catch
            {
                computer = null;
                cpu = null;
                gpu = null;
            }
        }

        private void Discover()
        {
            if (computer == null) return;
            cpu = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
            IHardware[] adapters = computer.Hardware.Where(h => h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.GpuIntel).ToArray();
            gpu = adapters.Length == 1 ? adapters[0] : null;
            memory = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);
            motherboard = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard);
        }

        private static IEnumerable<IHardware> Walk(IHardware root)
        {
            if (root == null) yield break;
            yield return root;
            if (root.SubHardware != null)
            {
                foreach (IHardware sub in root.SubHardware)
                {
                    foreach (IHardware deep in Walk(sub)) yield return deep;
                }
            }
        }

        private static ISensor FindSensor(IHardware root, SensorType type, string nameContains)
        {
            if (root == null) return null;
            foreach (IHardware h in Walk(root))
            {
                foreach (ISensor s in h.Sensors)
                {
                    if (s.SensorType == type && s.Value.HasValue)
                    {
                        if (String.IsNullOrEmpty(nameContains) ||
                            (s.Name != null && s.Name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0))
                            return s;
                    }
                }
            }
            return null;
        }

        private static SensorCandidate Select(IHardware root, SensorType type, string[] names, float min, float max)
        {
            var candidates = new List<SensorCandidate>();
            foreach (IHardware hardware in Walk(root))
                foreach (ISensor sensor in hardware.Sensors)
                    if (sensor.SensorType == type) candidates.Add(new SensorCandidate(sensor.Name, sensor.Value));
            return SensorSelection.Select(candidates, names, min, max);
        }

        public string CpuTemperatureSource { get; private set; }
        public string GpuTemperatureSource { get; private set; }

        public bool IsAvailable { get { return cpu != null; } }

        public float? GetTemperatureC()
        {
            SensorCandidate s = Select(cpu, SensorType.Temperature, new[] { "CPU Package", "Core Max", "Core Average" }, 1, 125);
            CpuTemperatureSource = s == null ? null : s.Name;
            return s != null ? s.Value : null;
        }

        public float? GetLoadPercent()
        {
            SensorCandidate s = Select(cpu, SensorType.Load, new[] { "CPU Total" }, 0, 100);
            return s != null ? s.Value : null;
        }

        public float? GetPowerWatts()
        {
            ISensor s = FindSensor(cpu, SensorType.Power, "Package")
                     ?? FindSensor(cpu, SensorType.Power, null);
            return s != null ? s.Value : null;
        }

        bool IGpuTelemetry.IsAvailable { get { return gpu != null; } }

        public string AdapterName
        {
            get { return gpu != null && !String.IsNullOrEmpty(gpu.Name) ? gpu.Name : "N/D"; }
        }

        float? IGpuTelemetry.GetTemperatureC()
        {
            SensorCandidate s = Select(gpu, SensorType.Temperature, new[] { "GPU Core" }, 1, 125);
            GpuTemperatureSource = s == null ? null : s.Name;
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetLoadPercent()
        {
            SensorCandidate s = Select(gpu, SensorType.Load, new[] { "GPU Core", "D3D 3D" }, 0, 100);
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetVramUsedMb()
        {
            ISensor s = FindSensor(gpu, SensorType.SmallData, "GPU Memory Used")
                     ?? FindSensor(gpu, SensorType.SmallData, "Memory Used");
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetVramTotalMb()
        {
            ISensor s = FindSensor(gpu, SensorType.SmallData, "GPU Memory Total")
                     ?? FindSensor(gpu, SensorType.SmallData, "Memory Total");
            return s != null ? s.Value : null;
        }

        public float? GetAuxTemperatureC()
        {
            if (computer == null) return null;
            foreach (IHardware h in computer.Hardware)
            {
                if (h == cpu || h == gpu) continue;
                ISensor s = FindSensor(h, SensorType.Temperature, null);
                if (s != null && s.Value.HasValue) return s.Value;
            }
            return null;
        }

        public float? GetCpuFanRpm()
        {
            SensorCandidate s = Select(motherboard, SensorType.Fan, new[] { "CPU Fan" }, 0, 15000);
            return s == null ? (float?)null : s.Value;
        }

        public float? GetGpuFanRpm()
        {
            SensorCandidate s = Select(gpu, SensorType.Fan, new[] { "GPU Fan", "GPU" }, 0, 15000);
            return s == null ? (float?)null : s.Value;
        }

        private static float? ReadWin32FanRpm()
        {
            try
            {
                using (ManagementObjectSearcher wmi = new ManagementObjectSearcher("root\\CIMV2", "SELECT DesiredSpeed FROM Win32_Fan"))
                {
                    foreach (ManagementObject o in wmi.Get())
                    {
                        object v = o["DesiredSpeed"];
                        if (v != null)
                        {
                            double rpm = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                            if (rpm > 0) return (float)rpm;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public float? GetRamUsedGb()
        {
            ISensor used = FindSensor(memory, SensorType.Data, "Memory Used");
            if (used != null && used.Value.HasValue) return used.Value;
            try
            {
                using (ManagementObjectSearcher wmi = new ManagementObjectSearcher("root\\CIMV2", "SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject o in wmi.Get())
                    {
                        double totalKb = Convert.ToDouble(o["TotalVisibleMemorySize"], CultureInfo.InvariantCulture);
                        double freeKb = Convert.ToDouble(o["FreePhysicalMemory"], CultureInfo.InvariantCulture);
                        return (float)((totalKb - freeKb) / 1024.0 / 1024.0);
                    }
                }
            }
            catch { }
            return null;
        }

        public float? GetRamTotalGb()
        {
            ISensor used = FindSensor(memory, SensorType.Data, "Memory Used");
            ISensor avail = FindSensor(memory, SensorType.Data, "Memory Available");
            if (used != null && used.Value.HasValue && avail != null && avail.Value.HasValue)
                return used.Value + avail.Value;
            try
            {
                using (ManagementObjectSearcher wmi = new ManagementObjectSearcher("root\\CIMV2", "SELECT TotalVisibleMemorySize FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject o in wmi.Get())
                    {
                        double totalKb = Convert.ToDouble(o["TotalVisibleMemorySize"], CultureInfo.InvariantCulture);
                        return (float)(totalKb / 1024.0 / 1024.0);
                    }
                }
            }
            catch { }
            return null;
        }

        public void UpdateAll()
        {
            if (computer != null)
            {
                computer.Accept(new UpdateVisitor());
            }
        }

        private class UpdateVisitor : IVisitor
        {
            public void VisitComputer(IComputer computer)
            {
                computer.Traverse(this);
            }
            public void VisitHardware(IHardware hardware)
            {
                hardware.Update();
                foreach (IHardware subHardware in hardware.SubHardware)
                    subHardware.Accept(this);
            }
            public void VisitSensor(ISensor sensor) { }
            public void VisitParameter(IParameter parameter) { }
        }
    }
}
