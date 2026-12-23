using System;
using NitroControleLite;

class SensorSelectionTest {
    static void Check(bool ok, string name) { if(!ok) throw new Exception(name); }
    static SensorCandidate C(string name, float? value) { return new SensorCandidate(name,value); }
    static SensorCandidate Pick(SensorCandidate[] items) { return SensorSelection.Select(items,new[]{"CPU Package","Core Max","Core Average"},1,125); }
    static void Main() {
        Check(Pick(new[]{C("Core Max",60),C("CPU Package",70)}).Value==70,"prioridade");
        Check(Pick(new[]{C("CPU Package",null),C("Core Max",60)}).Value==60,"ausente");
        Check(Pick(new[]{C("CPU Package",float.NaN),C("Core Max",60)}).Value==60,"nan");
        Check(Pick(new[]{C("CPU Package",float.PositiveInfinity),C("Core Max",60)}).Value==60,"infinito");
        Check(Pick(new[]{C("CPU Package",126),C("Core Max",60)}).Value==60,"fora do limite");
        Check(Pick(new[]{C("CPU Package",60),C("cpu package",61)})==null,"ambiguo");
        Check(Pick(new[]{C("desconhecido",50)})==null,"desconhecido");
        Check(Pick(new[]{C("CPU Package",1)}).Value==1 && Pick(new[]{C("CPU Package",125)}).Value==125,"limites");
        Check(SensorSelection.Select(new[]{C("CPU Total",0)},new[]{"CPU Total"},0,100).Value==0,"zero real");
        Check(SensorSelection.Select(new[]{C("CPU Total",-1)},new[]{"CPU Total"},0,100)==null,"negativo");
        Check(Pick(new[]{C("Core Max",60),C("Core Max",61),C("CPU Package",70)}).Value==70,"empate menos prioritario");
        Check(Pick(new[]{C("CPU Package",60),C("CPU Package",61),C("Core Max",55)})==null,"prioridade ambigua");
        Check(Pick(new SensorCandidate[0])==null,"lista vazia");
        Check(Pick(new[]{C("CPU Package",float.NegativeInfinity)})==null,"infinito negativo");
        Check(SensorSelection.Select(new[]{C("CPU Total",101)},new[]{"CPU Total"},0,100)==null,"uso acima do limite");
        Check(SensorSelection.ShowGpuTemperature(true,-1,true),"gpu generica medida");
        Check(!SensorSelection.ShowGpuTemperature(false,-1,true),"gpu generica sem medicao independente");
        Check(!SensorSelection.ShowGpuTemperature(true,-1,false),"gpu estado desconhecido");
        Check(SensorSelection.ShowGpuTemperature(true,0,false),"gpu d0 medida");
        Check(!new Reading { Model="PC Genérico", Bios="N/D", Instance="", Functions=0, Limit=100, Calibration=0 }.BatteryLimitKnown,"limite de bateria nao confirmado");
        Check(new Reading { Functions=1, Limit=80 }.BatteryLimitKnown,"limite 80 confirmado");
        Check(new Reading { Functions=1, Limit=100 }.BatteryLimitKnown,"limite 100 confirmado");
        Check(!new Reading { Functions=1, Limit=50 }.BatteryLimitKnown,"limite inesperado");
        Console.WriteLine("OK: 23 cenarios simulados de sensores e bateria");
    }
}
