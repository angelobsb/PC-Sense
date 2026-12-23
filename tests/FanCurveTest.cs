using System;
using NitroControleLite;

class FanCurveTest {
    static void Require(bool value,string message) {
        if(!value)throw new Exception(message);
    }
    public static void Run() {
        int[] temperatures={50,51,55,56,60,61,65,66,70,71,75,76,77,78,80,81,84,85,89,90,94,95};
        int[] expected={25,30,30,40,40,50,50,55,55,65,65,75,75,75,75,85,85,95,95,100,100,100};
        for(int i=0;i<temperatures.Length;i++)
            Require(ProgressiveFanCurve.CpuTarget(temperatures[i],null,true,false,true)==expected[i],"limite CPU "+temperatures[i]);
        Require(ProgressiveFanCurve.CpuTarget(null,null,true,false,true)==100,"CPU ausente");
        Require(ProgressiveFanCurve.CpuTarget(50,null,true,false,false)==100,"amostra antiga");
        Require(ProgressiveFanCurve.CpuTarget(50,78,true,false,true)==100,"GPU quente");
        Require(ProgressiveFanCurve.CpuTarget(50,null,false,false,true)==70,"CPU compartilhada");
        Require(ProgressiveFanCurve.CpuTarget(50,null,false,true,true)==25,"GPU dormente");
        Require(ProgressiveFanCurve.CpuTarget(50,75,true,false,true)==50,"influencia GPU");
        Require(ProgressiveFanCurve.GpuTarget(null,50,true,false,true)==100,"GPU ausente ativa");
        Require(ProgressiveFanCurve.GpuTarget(null,50,false,true,true)==25,"GPU ausente dormente");
        Require(ProgressiveFanCurve.GpuTarget(75,50,true,false,true)==65,"alvo GPU");
        Require(ProgressiveFanCurve.GpuTarget(78,50,true,false,true)==100,"emergencia GPU");
        Require(ProgressiveFanCurve.GpuTarget(50,95,true,false,true)==100,"emergencia CPU");
        Require(ProgressiveFanCurve.Step(70,25,false)==70,"reducao sem confirmacao");
        Require(ProgressiveFanCurve.Step(70,25,true)==60,"reducao gradual");
        Require(ProgressiveFanCurve.Step(45,25,true)==40,"estagio 40");
        Require(ProgressiveFanCurve.Step(40,25,true)==35&&ProgressiveFanCurve.Step(35,25,true)==30&&ProgressiveFanCurve.Step(30,25,true)==25,"estagios de calibracao");
        Require(ProgressiveFanCurve.Step(25,80,false)==80,"aumento imediato");
        Console.WriteLine("OK: curva progressiva simulada");
    }
    static void Main(){Run();}
}
