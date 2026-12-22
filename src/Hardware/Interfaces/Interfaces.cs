namespace NitroSenseLite.Hardware.Interfaces
{
    public interface ICpuTelemetry
    {
        bool IsAvailable { get; }
        float? GetTemperatureC();
        float? GetLoadPercent();
        float? GetPowerWatts();
    }
    public interface IGpuTelemetry
    {
        bool IsAvailable { get; }
        string AdapterName { get; }
        float? GetTemperatureC();
        float? GetLoadPercent();
        float? GetVramUsedMb();
        float? GetVramTotalMb();
    }
    public interface IFanControl
    {
        bool IsAvailable { get; }
        bool SupportsManualControl { get; }
        string[] GetFanNames();
        int? GetRpm(string fanName);
        int? GetDutyPercent(string fanName);
        bool SetDutyPercent(string fanName, int percent);
        bool SetAutoMode();
    }
    public interface IBatteryTelemetry
    {
        bool IsAvailable { get; }
        int? GetChargePercent();
        bool? IsPluggedIn();
    }
}
