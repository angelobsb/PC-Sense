using System;
using System.Collections;
using System.Collections.Generic;
namespace System.Management {
 public class ManagementObject { public object this[string k] { get { return null; } } }
 public class ManagementObjectSearcher : IDisposable { public ManagementObjectSearcher(string a,string b) {} public IEnumerable<ManagementObject> Get() { return new List<ManagementObject>(); } public void Dispose() {} }
}
namespace LibreHardwareMonitor.Hardware {
 public enum HardwareType { Cpu,GpuNvidia,GpuAmd,GpuIntel,Memory,Motherboard }
 public enum SensorType { Temperature,Load,Power,SmallData,Fan,Data }
 public interface ISensor { string Name {get;} float? Value {get;} SensorType SensorType {get;} }
 public interface IParameter {} public interface IVisitor { void VisitComputer(IComputer c); void VisitHardware(IHardware h); void VisitSensor(ISensor s); void VisitParameter(IParameter p); }
 public interface IHardware { HardwareType HardwareType {get;} string Name {get;} IHardware[] SubHardware {get;} ISensor[] Sensors {get;} void Update(); void Accept(IVisitor v); }
 public interface IComputer { void Traverse(IVisitor v); }
 public class Computer : IComputer {
  public static IHardware[] Fixtures; public bool IsCpuEnabled,IsGpuEnabled,IsMemoryEnabled,IsMotherboardEnabled,IsControllerEnabled,IsStorageEnabled,IsNetworkEnabled;
  public IHardware[] Hardware {get{return Fixtures;}} public void Open() {} public void Accept(IVisitor v){v.VisitComputer(this);} public void Traverse(IVisitor v){foreach(var h in Hardware)h.Accept(v);}
 }
}
