using System;
using LibreHardwareMonitor.Hardware;
using NitroSenseLite.Hardware.Providers;
using NitroSenseLite.Hardware.Interfaces;
class S:ISensor { public string Name {get;set;} public float? Value {get;set;} public SensorType SensorType {get;set;} }
class H:IHardware { public HardwareType HardwareType {get;set;} public string Name {get;set;} public IHardware[] SubHardware {get;set;} public ISensor[] Sensors {get;set;} public int Updates; public void Update(){Updates++;} public void Accept(IVisitor v){v.VisitHardware(this);} }
class ProviderIntegration {
 static void Check(bool x,string n){if(!x)throw new Exception(n);}
 static H Hardware(HardwareType t,ISensor[] sensors){return new H {HardwareType=t,Name=t.ToString(),Sensors=sensors,SubHardware=new IHardware[0]};}
 static S Sensor(string n,float? v,SensorType t){return new S{Name=n,Value=v,SensorType=t};}
 static void Main(){
  H cpu=Hardware(HardwareType.Cpu,new ISensor[]{Sensor("CPU Package",float.NaN,SensorType.Temperature),Sensor("Core Max",62,SensorType.Temperature),Sensor("CPU Total",0,SensorType.Load)});
  H gpu=Hardware(HardwareType.GpuNvidia,new ISensor[]{Sensor("GPU Core",54,SensorType.Temperature)});
  Computer.Fixtures=new IHardware[]{cpu,gpu}; var provider=new LhmProvider(); provider.UpdateAll();
  Check(cpu.Updates==1 && gpu.Updates==1,"atualizacao"); Check(provider.GetTemperatureC()==62 && provider.CpuTemperatureSource=="Core Max","fallback");
  Check(provider.GetLoadPercent()==0,"zero"); Check(((IGpuTelemetry)provider).GetTemperatureC()==54,"gpu identificada");
  Computer.Fixtures=new IHardware[]{cpu,gpu,Hardware(HardwareType.GpuIntel,new ISensor[0])}; var multi=new LhmProvider();
  Check(((IGpuTelemetry)multi).GetTemperatureC()==null,"varias gpus"); Console.WriteLine("OK: 5 cenarios simulados de integracao do provedor");
 }
}
