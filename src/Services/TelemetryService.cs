using NitroSenseLite.Hardware.Interfaces;
using NitroSenseLite.Hardware.Providers;

namespace NitroSenseLite.Services
{
    public class TelemetryService
    {
        public ICpuTelemetry Cpu { get; private set; }
        public IGpuTelemetry Gpu { get; private set; }
        public IFanControl Fan { get; private set; }
        public IBatteryTelemetry Battery { get; private set; }

        public TelemetryService()
        {
            LhmProvider lhm = LhmProvider.Instance;
            Cpu = lhm;
            Gpu = lhm;
            AcerWmiFanControl acer = new AcerWmiFanControl();
            Fan = acer.IsAvailable ? (IFanControl)acer : new GenericWmiFanControl();
            Battery = new WindowsBatteryTelemetry();
        }
    }
}
