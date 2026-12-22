using System;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using NitroSenseLite.Hardware.Interfaces;

namespace NitroSenseLite.Hardware.Providers
{
    public class LhmProvider : ICpuTelemetry, IGpuTelemetry
    {
        private readonly Computer _c;
        private IHardware _cpu;
        private IHardware _gpu;

        public LhmProvider()
        {
            try
            {
                _c = new Computer
                {
                    IsCpuEnabled = true,
                    IsGpuEnabled = true,
                    IsMotherboardEnabled = true,
                    IsControllerEnabled = true,
                    IsMemoryEnabled = true
                };
                _c.Open();
                Discover();
            }
            catch
            {
                _cpu = null;
                _gpu = null;
            }
        }

        private void Discover()
        {
            if (_c == null) return;
            _cpu = _c.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
            _gpu = _c.Hardware.FirstOrDefault(h =>
                h.HardwareType == HardwareType.GpuNvidia ||
                h.HardwareType == HardwareType.GpuAmd ||
                h.HardwareType == HardwareType.GpuIntel);
        }

        public bool IsAvailable { get { return _cpu != null; } }

        public float? GetTemperatureC()
        {
            if (_cpu == null) return null;
            _cpu.Update();
            ISensor s = _cpu.Sensors.FirstOrDefault(x =>
                x.SensorType == SensorType.Temperature &&
                x.Name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0);
            if (s == null)
                s = _cpu.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Temperature);
            return s != null ? s.Value : null;
        }

        public float? GetLoadPercent()
        {
            if (_cpu == null) return null;
            _cpu.Update();
            ISensor s = _cpu.Sensors.FirstOrDefault(x =>
                x.SensorType == SensorType.Load &&
                x.Name.IndexOf("Total", StringComparison.OrdinalIgnoreCase) >= 0);
            if (s == null)
                s = _cpu.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Load);
            return s != null ? s.Value : null;
        }

        public float? GetPowerWatts()
        {
            if (_cpu == null) return null;
            _cpu.Update();
            ISensor s = _cpu.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Power);
            return s != null ? s.Value : null;
        }

        bool IGpuTelemetry.IsAvailable { get { return _gpu != null; } }

        public string AdapterName
        {
            get { return _gpu != null ? _gpu.Name : "N/D"; }
        }

        float? IGpuTelemetry.GetTemperatureC()
        {
            if (_gpu == null) return null;
            _gpu.Update();
            ISensor s = _gpu.Sensors.FirstOrDefault(x => x.SensorType == SensorType.Temperature);
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetLoadPercent()
        {
            if (_gpu == null) return null;
            _gpu.Update();
            ISensor s = _gpu.Sensors.FirstOrDefault(x =>
                x.SensorType == SensorType.Load &&
                x.Name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0);
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetVramUsedMb()
        {
            if (_gpu == null) return null;
            _gpu.Update();
            ISensor s = _gpu.Sensors.FirstOrDefault(x =>
                x.SensorType == SensorType.SmallData &&
                x.Name.IndexOf("Memory Used", StringComparison.OrdinalIgnoreCase) >= 0);
            return s != null ? s.Value : null;
        }

        float? IGpuTelemetry.GetVramTotalMb()
        {
            if (_gpu == null) return null;
            _gpu.Update();
            ISensor s = _gpu.Sensors.FirstOrDefault(x =>
                x.SensorType == SensorType.SmallData &&
                x.Name.IndexOf("Memory Total", StringComparison.OrdinalIgnoreCase) >= 0);
            return s != null ? s.Value : null;
        }
    }
}
