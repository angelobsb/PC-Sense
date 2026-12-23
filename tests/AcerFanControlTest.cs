using System;
using NitroControleLite;
using NitroSenseLite.Hardware.Providers;

class AcerFanControlTest {
    static void Require(bool value,string label) { if(!value)throw new Exception(label); }
    static Reading Identity(string model,string bios,string instance) {
        return new Reading { Model=model, Bios=bios, Instance=instance, Limit=100, Calibration=0, Functions=1 };
    }
    static void Main(string[] args) {
        bool baseline=args.Length==1&&args[0]=="--baseline";
        string instance=@"ACPI\PNP0C14\APGe_0";
        var valid=Identity("Nitro ANV15-52","V1.60",instance);
        Require(FanIdentity.IsCompatible(valid,true),"modelo e BIOS confirmados");
        Require(!FanIdentity.IsCompatible(valid,false),"WMI ausente");
        Require(!FanIdentity.IsCompatible(null,true),"identidade ausente");
        Require(FanIdentity.IsCompatible(Identity("nitro anv15-52","v1.60",instance.ToLowerInvariant()),true),"identidade sem diferenca de maiusculas");
        Require(FanIdentity.IsCompatible(Identity("PC Genérico","N/D",""),true)==baseline,"modelo nao confirmado");
        Require(FanIdentity.IsCompatible(Identity("Nitro ANV15-52","V1.61",instance),true)==baseline,"BIOS nao confirmada");
        Require(FanIdentity.IsCompatible(Identity("Nitro ANV15-52","V1.60","outra"),true)==baseline,"instancia nao confirmada");
        var provider=new AcerWmiFanControl();
        Require(provider.IsAvailable,"WMI simulada");
        Require(provider.SupportsManualControl==baseline,"capacidade nao implementada");
        Require(provider.SetDutyPercent("CPU Fan",50)==baseline,"escrita nao implementada");
        Require(provider.SetDutyPercent("GPU Fan",-1)==baseline,"valor invalido nao implementado");
        Require(provider.SetAutoMode()==baseline,"modo automatico nao implementado");
        Console.WriteLine(baseline?"OK: comportamento anterior caracterizado":"OK: controles e identidade Acer simulados");
    }
}
