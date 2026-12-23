using System.IO;
using System.Linq;
using System;
using NitroControleLite;

class PassiveStatusTest {
    static void Check(string value,long tick,string suffix) {
        string result=IndependentTemperatures.PassiveStatus("origem",value,tick);
        if(result!="origem; "+suffix) throw new Exception(result);
    }
    static void Require(bool ok,string name) { if(!ok)throw new Exception(name); }
    static void PreferencesTest() {
        string dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try {
            string file=Path.Combine(dir,"settings.json"),bak=Path.Combine(dir,"settings.bak");
            var store=new PreferenceStore(dir);
            var p=new Preferences();
            p.ui.theme="Light";p.monitoring.intervalSeconds=3;p.ui.x=-333;p.ui.nitroKeyEnabled=false;
            p.fans.preferredMode="Intelligent";p.fans.predictiveLearning=false;p.fans.predictiveControl=false;p.battery.chargeLimit80=true;
            p.keyboard.timeoutEnabled=false;
            store.Save(p);store.Flush();
            var original=File.ReadAllText(file);
            Require(File.Exists(bak),"backup inicial");
            var restored=new PreferenceStore(dir).Read();
            Require(restored.ui.theme=="Light" && !restored.ui.nitroKeyEnabled && restored.ui.x==-333 && restored.monitoring.intervalSeconds==3 &&
                restored.fans.preferredMode=="Intelligent" && !restored.fans.predictiveLearning && !restored.fans.predictiveControl && restored.battery.chargeLimit80==true &&
                restored.keyboard.timeoutEnabled==false && !restored.fans.allowMaximum,"preferencias");
            p.ui.theme="Automatic";store.Save(p);store.Flush();
            Require(File.ReadAllText(bak)==original,"backup anterior");
            store.Save(p);store.Flush();
            Require(File.ReadAllText(bak)==original,"sem regravacao");
            File.WriteAllText(file,"{x");
            var recover=new PreferenceStore(dir);
            p=recover.Read();Require(p.ui.theme=="Light","recuperacao");
            recover.Save(p);recover.Flush();
            Require(File.ReadAllText(bak)==original&&File.ReadAllText(file)==original,"reparo");
            for(int i=0;i<32;i++){p.ui.x=i;recover.Save(p);}
            recover.Flush();Require(new PreferenceStore(dir).Read().ui.x==31,"ultima alteracao");
            File.WriteAllText(file,"{\"schemaVersion\":1,\"monitoring\":{\"intervalSeconds\":77}}");
            p=new PreferenceStore(dir).Read();
            Require(p.monitoring.intervalSeconds==2&&p.monitoring.enabled&&p.ui.startMinimized&&p.ui.nitroKeyEnabled&&p.fans.predictiveLearning&&p.fans.predictiveControl,"migracao");
            string future="{\"schemaVersion\":9}";
            File.WriteAllText(file,future);
            var locked=new PreferenceStore(dir);
            locked.Save(locked.Read());locked.Flush();
            Require(File.ReadAllText(file)==future,"preservar versao futura");
        } finally {Directory.Delete(dir,true);}
        Console.WriteLine("OK: preferencias, backup, migracao e recuperacao");
    }
    static void FanRestoreTest() {
        var mode=FanControl.Decode(0x8200UL);
        var batch=new SensorBatch {ObservedMode=mode,GpuIndependent=true,
            TemperatureTick=10*System.Diagnostics.Stopwatch.Frequency,GpuTemperatureTick=10*System.Diagnostics.Stopwatch.Frequency};
        batch.Values[0]="60 °C";batch.Values[1]="55 °C";batch.Values[3]="3400 RPM";batch.Values[4]="3550 RPM";
        var prefs=new Preferences();
        prefs.fans.preferredMode="Intelligent";
        Require(MainForm.WantsSmart(prefs),"restauracao ativa");
        prefs.monitoring.enabled=false;
        Require(!MainForm.WantsSmart(prefs),"pausa manual");
        prefs.monitoring.enabled=true;prefs.fans.restoreOnStartup=false;
        Require(!MainForm.WantsSmart(prefs),"restauracao desativada");
        Require(MainForm.SmartReadiness(false,true,true,mode,batch,11)!="","bateria");
        Require(MainForm.SmartReadiness(true,false,true,mode,batch,11)!="","firmware pendente");
        Require(MainForm.SmartReadiness(true,true,true,null,batch,11)!="","modo pendente");
        Require(MainForm.SmartReadiness(true,true,true,mode,null,11)!="","primeira leitura ausente");
        Require(MainForm.SmartReadiness(true,true,true,mode,batch,11)=="","leitura recuperada");
        Require(MainForm.SmartReadiness(true,true,true,FanControl.Decode(0xC300UL),batch,11)!="","custom");
        batch.GpuTemperatureTick=0;
        Require(MainForm.SmartReadiness(true,true,true,mode,batch,11)!="","GPU pendente");
        batch.GpuDormant=true;
        Require(MainForm.SmartReadiness(true,true,true,mode,batch,11)=="","D3 confirmado");
        batch.GpuDormant=false;batch.GpuTemperatureTick=batch.TemperatureTick;
        Require(MainForm.SafeSample(batch,mode,11,true),"amostra normal");
        Require(!MainForm.SafeSample(batch,mode,18,true),"amostra antiga");
        batch.Values[0]="95 °C";Require(!MainForm.SafeSample(batch,mode,11,true),"pico");
        batch.Values[0]="60 °C";batch.GpuIndependent=false;
        Require(!MainForm.SafeSample(batch,mode,11,true),"GPU sem fonte independente");
        batch.Values[3]="?";Require(!MainForm.SafeSample(batch,mode,11,false),"sem RPM");
        Console.WriteLine("OK: validacao de amostras simuladas sem acesso ao hardware");
    }
    static void SmartHeatTest() {
        var policy = new SmartFanPolicy();
        policy.ObserveHeat(92, 1, false);
        policy.ObserveHeat(91, 2.05, false);
        Require(policy.EmergencyReason(91, null, true, 2.05, true) == "", "pico em Auto");
        Require(policy.EmergencyReason(91, null, true, 2.05, false) != "", "proteção em Custom");
        policy.ObserveHeat(88, 4.1, false);
        Require(policy.EmergencyReason(88, null, true, 4.1, true) != "", "calor sustentado");
        policy.ObserveHeat(88, 8.3, true);
        Require(policy.EmergencyReason(88, null, true, 8.3, true) == "", "lacuna na coleta");
        Require(policy.EmergencyReason(95, null, true, 8.3, true) != "", "Intel 95 C");
        Require(policy.EmergencyReason(70, 78, true, 8.3, true) != "", "GPU 78 C");
        Require(policy.EmergencyReason(70, null, false, 8.3, true) != "", "amostra expirada");
        Require(policy.EmergencyReason(null, null, true, 8.3, true) != "", "Intel ausente");
    }
    static void SensorHistoryTest() {
        var history = new SensorHistory();
        Require(history.Count == 0 && !history.CanConnect(0), "historico vazio");
        history.Add(new[]{"40 °C","Não disponível","47 °C","0 RPM","2000 RPM"}, 1);
        Require(!history.CanConnect(0) && history.Current(3) == 0 && !history.Current(1).HasValue,
                "primeira amostra, zero real e ausencia");
        history.Add(new[]{"44 °C","60 °C","47 °C","2200 RPM","2000 RPM"}, 1);
        Require(history.CanConnect(1) && !history.CanConnect(2), "limites do historico");
        history.MarkDiscontinuity();
        history.Add(new[]{"42 °C","Não disponível","47 °C","2300 RPM","2000 RPM"}, 3);
        Require(!history.CanConnect(2), "pausa explicita");
        history.Add(new[]{"46 °C","62 °C","47 °C","2400 RPM","2000 RPM"}, 3);
        Require(history.CanConnect(3), "continuidade apos pausa");
        int? min, max;
        double? avg;
        history.Stats(0,out min,out max,out avg);
        Require(min == 40 && max == 46 && avg == 43.0, "estatisticas CPU");
        history.Stats(1,out min,out max,out avg);
        Require(min == 60 && max == 62 && avg == 61.0, "estatisticas ignoram ausencia");
    }
    static void NitroKeyTest() {
        Require(NitroKeyInput.LayoutSupported(),"ABI Raw Input");
        double last=-1;
        Require(!NitroKeyInput.NewPress(0x1E,0,1,ref last)&&last==-1,"tecla comum ignorada");
        Require(!NitroKeyInput.NewPress(0x76,2,1,ref last),"outra tecla E0 ignorada");
        Require(!NitroKeyInput.NewPress(0x75,4,1,ref last),"prefixo E1 ignorado");
        Require(NitroKeyInput.NewPress(0x75,0,1,ref last),"primeiro toque Nitro");
        Require(!NitroKeyInput.NewPress(0x75,0,1.7,ref last),"repeticao suprimida");
        Require(!NitroKeyInput.NewPress(0x75,1,1.8,ref last)&&last==-1,"soltura");
        Require(NitroKeyInput.NewPress(0x75,0,2,ref last),"segundo toque");
        Require(NitroKeyInput.NewPress(0x75,0,4,ref last),"novo toque sem soltura");
        last=-1;
        Require(NitroKeyInput.NewPress(0x75,2,5,ref last),"toque E0");
        Require(!NitroKeyInput.NewPress(0x75,2,5.1,ref last),"repeticao E0");
        Require(!NitroKeyInput.NewPress(0x75,3,5.2,ref last)&&last==-1,"soltura E0");
        Require(NitroKeyInput.NewPress(0x75,2,5.3,ref last),"segundo toque E0");
        Require(!NitroKeyInput.NewPress(0x75,6,5.4,ref last),"E1 rejeitado");
    }
    static string PredictiveEpisode(PredictiveThermalModel model,double start,string name,bool hot) {
        model.Sample(start,56,5,true);
        model.Launch(new ProcessLaunchObserver.Launch{Name=name,Time=start+0.5},start+0.5);
        string result=null;
        for(int i=1;i<=13;i++){
            int temp=hot?(i==1?60:i==2?64:76):57;
            string next=model.Sample(start+i,temp,hot?30:5,true);
            if(next!=null){Require(result==null,"um resultado por janela");result=next;}
        }
        return result;
    }
    static void PredictiveTest() {
        var model=new PredictiveThermalModel();
        for(int i=0;i<3;i++){
            string result=PredictiveEpisode(model,1+20*i,"a.exe",true);
            Require(result!=null&&result.Contains("candidato=False calor_sustentado=True"),"aprendizado inicial");
        }
        string fourth=PredictiveEpisode(model,61,"a.exe",true);
        Require(fourth!=null&&fourth.Contains("candidato=True calor_sustentado=True")&&fourth.Contains("antecedencia_s=3.00")&&fourth.Contains("tendencia=True tendencia_antecedencia_s=3.00"),"previsao com antecedencia e comparador");
        var cold=PredictiveEpisode(model,81,"b.exe",false);
        Require(cold!=null&&cold.Contains("candidato=False calor_sustentado=False")&&cold.Contains("tendencia=False"),"aplicativo leve");
        Require(model.Summary.Contains("VP=1 FP=0 FN=3 VN=1")&&model.Summary.Contains("tendencia_VP=4 tendencia_FP=0 tendencia_FN=0 tendencia_VN=1"),"matrizes antes de aprender");
        model.Sample(101,56,5,true);
        model.Launch(new ProcessLaunchObserver.Launch{Name="a.exe",Time=101.5},101.5);
        model.Launch(new ProcessLaunchObserver.Launch{Name="b.exe",Time=102},102);
        Require(model.Sample(103,76,50,true)==null&&model.Summary.Contains("descartados=1"),"sobreposicao descartada");
        model.Sample(121,56,5,true);
        model.Launch(new ProcessLaunchObserver.Launch{Name="a.exe",Time=121.5},121.5);
        Require(model.Sample(122,76,50,true)==null&&model.Sample(122,76,50,true)==null,"duplicata nao conta");
        Require(model.Sample(127,76,50,true)==null&&model.Summary.Contains("descartados=2"),"lacuna descartada");
        model.Sample(141,56,5,true);
        model.Launch(new ProcessLaunchObserver.Launch{Name="a.exe",Time=141.5},141.5);
        Require(model.Sample(142,76,50,false)==null&&model.Summary.Contains("descartados=3"),"modo ou telemetria invalida");
    }
    static void PersistentPredictionTest() {
        var model=new PredictiveThermalModel();
        for(int i=0;i<5;i++)PredictiveEpisode(model,1+20*i,"a.exe",true);
        var snapshot=model.Snapshot();
        Require(snapshot.Rows.Length==1&&snapshot.Rows[0].Key.Length==64&&snapshot.Rows[0].Count==5,"perfil persistente");
        string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        try{
            var storage=new ThermalProfileStore(dir);
            storage.Queue(snapshot);storage.Pending.Wait();
            var recovered=new PredictiveThermalModel();
            recovered.Restore(storage.Read());
            recovered.Sample(1,56,5,true);
            recovered.Launch(new ProcessLaunchObserver.Launch{Name="A.EXE",Time=1.5},1.5);
            recovered.Sample(2,60,30,true);recovered.Sample(3,64,30,true);
            Require(recovered.CanAnticipate(3),"aprendizado recuperado");
            Require(!recovered.CanAnticipate(4),"amostra diferente");
            recovered.Sample(4,60,5,true);
            Require(!recovered.CanAnticipate(4),"queda termica e carga baixa cancelam antecipacao");
            recovered.Sample(5,68,5,true);
            Require(!recovered.CanAnticipate(5),"carga baixa nao rearma antecipacao");
            recovered.ConsumeAnticipation();
            Require(!recovered.CanAnticipate(3),"previsao consumida");
            storage.Queue(new ThermalProfileSnapshot());storage.Pending.Wait();
            Require(storage.Read().Rows.Length==0,"limpeza persistente");
        }finally{if(System.IO.Directory.Exists(dir))System.IO.Directory.Delete(dir,true);}
        Require(!PredictiveThermalModel.Confident(4,4)&&PredictiveThermalModel.Confident(5,4)&&!PredictiveThermalModel.Confident(5,3),"confianca minima");
        Require(!PredictiveThermalModel.Recent(DateTime.UtcNow.AddDays(-31).Ticks,DateTime.UtcNow.Ticks),"perfil vencido");
    }
    static void BriefRecoveryTest() {
        var p=new SmartFanPolicy();
        p.BeginBriefRecovery(1,80,true);
        Require(!p.ObserveBriefRecovery(2,68,8,true,true,false),"entrada ainda nao confirmada");
        Require(!p.ObserveBriefRecovery(3,67,8,true,true,true),"primeira leitura fria");
        Require(!p.ObserveBriefRecovery(3,67,8,true,true,true),"duplicata");
        Require(!p.ObserveBriefRecovery(4,66,8,true,true,true),"segunda leitura fria");
        Require(p.ObserveBriefRecovery(5,66,8,true,true,true),"retorno rapido");
        p.NativeMax(6);
        Require(!p.ObserveBriefRecovery(7,55,5,true,true,true),"Max nao antecipa");
        p.BeginBriefRecovery(10,80,true);
        Require(!p.ObserveBriefRecovery(11,66,30,true,true,true),"carga elevada");
        Require(!p.ObserveBriefRecovery(12,66,5,true,false,true),"GPU acordou");
        Require(!p.ObserveBriefRecovery(13,65,5,true,true,true),"nao rearma apos D0");
        p.BeginBriefRecovery(20,80,true);
        Require(!p.ObserveBriefRecovery(21,85,5,true,true,true),"calor critico");
        Require(!p.ObserveBriefRecovery(22,64,5,true,true,true),"nao rearma apos calor");
        p.BeginBriefRecovery(30,80,true);
        Require(!p.ObserveBriefRecovery(34,66,5,true,true,true),"lacuna");
        p.BeginBriefRecovery(40,80,true);
        for(int i=1;i<=16;i++)Require(!p.ObserveBriefRecovery(40+i,75,30,true,true,true),"carga sustentada");
        Require(!p.ObserveBriefRecovery(57,66,5,true,true,true),"janela expirada");
        p.BeginBriefRecovery(60,80,true);
        Require(!p.ObserveBriefRecovery(61,65,null,true,true,true),"uso desconhecido");
        Require(!p.ObserveBriefRecovery(62,65,5,true,true,true),"reinicio contagem");
        Require(!p.ObserveBriefRecovery(63,67,5,true,true,true),"rebote termico");
        Require(!p.ObserveBriefRecovery(64,66,5,true,true,true),"nova contagem");
        Require(!p.ObserveBriefRecovery(65,66,5,true,true,true),"segunda");
        Require(p.ObserveBriefRecovery(66,66,5,true,true,true),"tres amostras apos rebote");
    }
    static void UsageContextTest(){
        var inv=new ProcessInventory();
        Require(inv.Start(1,"browser.exe"),"inventario inicial");
        string single=inv.Signature();
        Require(inv.Start(1,"BROWSER.EXE")&&inv.Signature()==single,"PID duplicado");
        Require(inv.Start(2,"browser.exe")&&inv.Signature()!=single,"segunda instancia");
        string two=inv.Signature();
        Require(inv.Start(3,"editor.exe")&&inv.Signature()!=two,"software simultaneo");
        Require(inv.Stop(3,"editor.exe",false)&&inv.Signature()==two,"encerramento");
        Require(inv.Stop(2,"browser.exe",false)&&inv.Signature()==single,"retorno ao contexto");
        Require(!inv.Stop(99,"browser.exe",false),"evento inconsistente");
        var model=new UsageContextModel();
        model.Restore(new[]{new ThermalContextRecord{Key=single,Count=5,History=31,CoolCount=5,CoolHistory=31,Updated=DateTime.UtcNow.Ticks}});
        Require(model.CanCool(single)&&!model.CanCool(two),"confianca especifica do contexto");
        model.Sample(single,1,56,5,true);
        model.Sample(single,2,60,25,true);
        model.Sample(single,3,64,30,true);
        Require(model.CanHeat(single,3)&&!model.CanHeat(two,3),"carga de apps existentes");
        model.Sample(two,4,65,30,true);
        Require(!model.CanHeat(two,4),"contexto mudou");
        var policy=new SmartFanPolicy();
        policy.BeginBriefRecovery(10,80,true,single);
        Require(!policy.ObserveBriefRecovery(11,68,8,true,true,true,true),"primeira amostra prevista");
        Require(policy.ObserveBriefRecovery(12,67,8,true,true,true,true),"segunda amostra prevista");
        policy.BeginBriefRecovery(20,80,true,single);
        Require(!policy.ObserveBriefRecovery(21,68,8,true,true,true,false),"primeira normal");
        Require(!policy.ObserveBriefRecovery(22,67,8,true,true,true,false),"segunda normal");
        Require(policy.ObserveBriefRecovery(23,66,8,true,true,true,false),"terceira normal");
        policy.BeginBriefRecovery(30,80,true,single);
        policy.ForgetBriefContext();
        Require(policy.BriefContext==null,"contexto alterado nao rearma");
        Require(!policy.ObserveBriefRecovery(31,68,8,true,true,false,true),"confirmacao exigida");
        Require(!policy.ObserveBriefRecovery(32,66,8,true,false,true,true),"D3 exigido");
        var combined=new PredictiveThermalModel();
        combined.Context.Restore(model.Snapshot());
        var snapshot=combined.Snapshot();
        var restored=new PredictiveThermalModel();restored.Restore(snapshot);
        Require(restored.Context.CanCool(single),"contexto recuperado");
        // Learn complete uncontrolled episodes, not merely restored synthetic history.
        var learned=new UsageContextModel();
        for(int i=0;i<5;i++){
            double start=100+i*20;
            learned.Sample(single,start,56,5,true);
            learned.Sample(single,start+1,60,25,true);
            learned.Sample(single,start+2,64,30,true);
            for(int j=3;j<=5;j++)learned.Sample(single,start+j,78,30,true);
            for(int j=6;j<=13;j++)learned.Sample(single,start+j,65,5,true);
        }
        Require(learned.CanCool(single),"aprendeu recuperacao breve");
        Require(learned.Snapshot().Length==1&&learned.Snapshot()[0].Count==5&&learned.Snapshot()[0].History==31&&learned.Snapshot()[0].CoolHistory==31,"aprendeu calor e resfriamento");
    }
    static void DriveSnapshotTest() {
        string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        string project=Path.Combine(root,"02-NitroSenseLite");
        string folder=Path.Combine(project,"logs");
        Directory.CreateDirectory(folder);
        try{
            Require(!new Preferences().monitoring.driveLogEnabled,"drive opt-in");
            Require(DiagnosticLog.NormalizeDriveFolder(folder)==folder,"pasta logs existente");
            Require(DiagnosticLog.NormalizeDriveFolder(project)==folder,"raiz do projeto");
            Require(DiagnosticLog.NormalizeDriveFolder(Path.Combine(folder,"Automaticos"))==folder,"migracao 3.7.11");
            bool rejected=false;try{DiagnosticLog.NormalizeDriveFolder(root);}catch(IOException){rejected=true;}
            Require(rejected,"pasta incorreta recusada");
            var prefs=new Preferences();prefs.monitoring.driveLogEnabled=true;prefs.monitoring.driveLogFolder=Path.Combine(folder,"Automaticos");prefs.Validate();
            Require(prefs.monitoring.driveLogEnabled&&prefs.monitoring.driveLogFolder==folder,"preferencia migrada");
            File.WriteAllText(Path.Combine(folder,"historico.txt"),"preservar");
            File.WriteAllText(Path.Combine(folder,"NitroSenseLite_ultimo_A.txt"),"legado");
            for(int i=0;i<3;i++){
                using(var bytes=new MemoryStream(System.Text.Encoding.UTF8.GetBytes("snapshot "+i)))
                    DiagnosticLog.PublishDriveSnapshot(folder,bytes);
                System.Threading.Thread.Sleep(20);
            }
            string[] copies=Directory.GetFiles(folder,"NitroSenseLite_v"+DiagnosticLog.AppVersion+"_ultimo_*.txt");
            Require(copies.Length==2,"dois slots");
            Require(Array.Exists(copies,x=>File.ReadAllText(x)=="snapshot 2"),"snapshot recente");
            Require(File.ReadAllText(Path.Combine(folder,"historico.txt"))=="preservar","historico intacto");
            Require(Directory.GetFiles(folder,"*.tmp").Length==0,"sem temporarios");
            Require(File.ReadAllText(Path.Combine(folder,"NitroSenseLite_ultimo_A.txt"))=="legado","slot legado preservado");
        }finally{Directory.Delete(root,true);}
    }
    static void CompactAndRidgeTest() {
        Require(!new Preferences().monitoring.detailedLog,"log compacto padrao");
        Require(!DiagnosticLog.RotateNeeded(100,100),"log pequeno");
        Require(DiagnosticLog.RotateNeeded(2L*1024*1024-300,100),"rotacao");
        Require(DiagnosticLog.Field("a;b\r\nc")=="a,b  c","campo compacto");
        Require(DiagnosticLog.SampleSchema.Split(';').Length==30&&DiagnosticLog.SampleSchema.StartsWith("v5;offset_ms;"),"contrato de campos v5");
        Require(DiagnosticLog.CompactNumber(12.340)=="12.34"&&DiagnosticLog.CompactNumber(0)=="0","zeros redundantes");
        Require(DiagnosticLog.CompactSampleLine(new DateTimeOffset(1970,1,1,0,0,0,TimeSpan.Zero),"1;?")=="S;0;1;?","timestamp UTC");
        Require(DiagnosticLog.OffsetSampleLine(new DateTimeOffset(1970,1,1,0,0,1,TimeSpan.Zero),750,"1;?")=="D;250;1;?","timestamp relativo");
        string[] raw={"-","0x0 erro=faixa","0x28","0x123","0x234"};
        Require(DiagnosticLog.SensorErrorMask("",raw)==2&&DiagnosticLog.SensorErrorMask("falha",raw)==34,"mascara de erros");
        Require(DiagnosticLog.SensorErrorSignature("",raw)=="1:0x0 erro=faixa","assinatura sem RPM redundante");
        Require(Math.Abs(ContinuousThermalShadow.EstimateRidge(0,new double[8])-59.03164437)<0.0001,"ridge intercepto");
        Require(Math.Abs(ContinuousThermalShadow.FanEta(5170,2500,267)-10)<0.001,"ETA CPU");
        var motion=new FanMotionObserver();
        motion.Begin(2,1,2200,2000);
        Require(motion.Observe(2,4,7300,7000)!=null,"latencia max");
        motion.Begin(1,5,7300,7000);
        motion.Observe(1,8,6500,6200);
        for(int i=9;i<=23;i++)motion.Observe(1,i,6500-(i-8)*260,6200-(i-8)*250);
        motion.Observe(1,24,2600,2450);
        motion.Observe(1,25,2600,2450);
        Require(motion.Observe(1,26,2600,2450)!=null&&motion.Changed&&motion.CpuFloor==2600&&motion.CpuRate<267,"aprendizado acima de 2500");
        var policy=new SmartFanPolicy();
        policy.Filter(45,45,1,true);policy.Filter(80,45,1,false);
        Require(policy.HeatFilterCpu.HasValue&&policy.FilterCpu.HasValue&&policy.HeatFilterCpu.Value>policy.FilterCpu.Value,"sinal rapido maior que filtro legado");
        var future=new ContinuousThermalShadow();
        future.Observe(1,90,20,3000,2500,true,1,true,45);
        future.Observe(2,90,20,3000,2500,true,1,true,45);
        future.Observe(3,90,20,3000,2500,true,1,true,45);
        future.Observe(4,50,10,3000,2500,true,1,true,45);
        future.Observe(5,50,10,3000,2500,true,1,true,45);
        Require(future.Evaluated(0)==1&&future.Summary.Contains("h2 n=1 MAE=40.00 baseMAE=40.00 VP=0 FP=0 FN=0 VN=0"),"alvo apenas futuro; ponto inicial quente inelegivel");
    }
    static void ContinuousThermalShadowTest() {
        var m=new ContinuousThermalShadow();
        m.Observe(1,45,20,2300,2000,true,1,true);
        m.Observe(2,60,20,2300,2000,true,1,true);
        Require(m.Filtered>55,"filtro responde rapidamente");
        m.Observe(3,81,25,2300,2000,true,1,true);
        Require(m.HeatCandidate&&m.Peak2>=80,"candidato continuo sem processo");
        m.Observe(4,84,25,2300,2000,true,1,true);
        m.Observe(5,86,25,2300,2000,true,1,true);
        Require(m.Evaluated(0)==1,"janela 2s completa");
        m.Observe(5,50,0,2300,2000,true,1,true);
        Require(m.Evaluated(0)==1,"duplicata nao avalia");
        m.Observe(6,70,10,2300,2000,true,1,false);
        Require(m.Censored(1)>0&&!m.HeatCandidate,"intervencao censura");
        m.Observe(12,45,5,2300,2000,true,1,true);
        Require(m.Filtered==45&&!m.HeatCandidate,"gap reinicia filtro");
        for(int i=20;i<=26;i++)m.Observe(i,50,5,4000,4000,true,3,false);
        Require(m.ReturnCandidate,"retorno apenas candidato");
        m.Observe(27,50,5,4000,4000,false,3,false);
        Require(!m.ReturnCandidate,"GPU incerta cancela candidato");
        m.Observe(28,null,5,4000,4000,true,3,false);
        Require(!m.ReturnCandidate&&!m.HeatCandidate,"sensor ausente");
        var late=new ContinuousThermalShadow();
        late.Observe(1,40,5,2200,2000,true,1,true);
        late.Observe(2,40,5,2200,2000,true,1,true);
        late.Observe(3,40,5,2200,2000,true,1,true);
        late.Observe(6,95,5,2200,2000,true,1,true);
        Require(late.Evaluated(0)==0&&late.Censored(0)==1,"amostra depois do horizonte nao contamina alvo");
    }
    static void AutomaticAcquisitionTest(){
        Require(AutomaticAcquisition.Eligible(60,55,20,40,35,0,true,true,true),"coleta elegivel");
        Require(!AutomaticAcquisition.Eligible(75,55,20,40,35,0,true,true,true)&&!AutomaticAcquisition.Eligible(60,55,20,40,35,3,true,true,true),"bloqueio termico e D3");
        var a=new AutomaticAcquisition();
        Require(a.Next(false)==0,"fora do ensaio serial");
        for(int i=0;i<36;i++){int mode=a.Next(true);a.Observe(mode,true,true,true,mode==1?60:mode==2?90:100,mode==1?100:140,.1);}
        Require(a.Finished&&a.Chosen==1&&a.Next(false)==0,"ganho e fallback fora de D0");
        a.Observe(1,true,true,false,20,100,.1);Require(a.Chosen==0,"rejeita estrategia insegura");
        var b=new AutomaticAcquisition();
        for(int i=0;i<36;i++){int mode=b.Next(true);b.Observe(mode,true,true,true,mode==1?70:99,mode==1?250:140,mode==1?.5:.1);}
        Require(b.Finished&&b.Chosen==0,"p90 e idade vetam ganho");
        var c=new AutomaticAcquisition();c.Observe(0,true,false,true,100,130,.1);
        Require(c.Summary.StartsWith("0,"),"cache nao entra na estatistica");
        var budget=new AutomaticAcquisition();for(int i=0;i<144;i++)budget.Observe(budget.Next(true),false,true,true,100,130,.1);
        Require(budget.Finished&&budget.Chosen==0,"orcamento sem amostras comparaveis");
        var d=new AutomaticAcquisition();d.Observe(0,true,true,false,100,130,.1);
        Require(d.Finished&&d.Chosen==0,"baseline degradado impede ensaio");
    }
    static void DashboardTelemetryTest() {
        var rate=new DashboardRate();double down,up;
        Require(!rate.Observe("a",100,200,1,out down,out up),"rede primeira amostra indisponivel");
        Require(rate.Observe("a",1000100,500200,3,out down,out up)&&Math.Abs(down-4)<.00001&&Math.Abs(up-2)<.00001,"rede Mbps por tempo real");
        Require(rate.Observe("a",1000100,500200,4,out down,out up)&&down==0&&up==0,"rede zero real");
        Require(!rate.Observe("b",10000000,10000000,5,out down,out up),"troca adaptador sem pico");
        Require(!rate.Observe("b",2,3,6,out down,out up),"reset contador");
        Require(!rate.Observe("b",3,4,6,out down,out up),"intervalo nulo");
        Require(!rate.Observe("b",4,5,20,out down,out up),"lacuna rede");
        rate.Reset();Require(!rate.Observe("b",5,6,21,out down,out up),"reset explicito");
        Require(DashboardSampler.Percent("48.5%")==48.5&&DashboardSampler.Percent("0%")==0&&DashboardSampler.Percent("?")==null&&DashboardSampler.Percent("101%")==null,"CPU real");
        Require(NvidiaTemperature.DashboardLoadFresh(2.5,true)&&!NvidiaTemperature.DashboardLoadFresh(2.6,true)&&NvidiaTemperature.DashboardLoadFresh(6,false)&&!NvidiaTemperature.DashboardLoadFresh(6.6,false),"idade do uso de GPU");
        Require(IndependentTemperatures.CanCompare(true,0,65,58,20)&&!IndependentTemperatures.CanCompare(true,3,65,58,20)&&!IndependentTemperatures.CanCompare(true,0,80,58,20)&&!IndependentTemperatures.CanCompare(false,0,65,58,20),"comparacao somente D0 frio");
        Require(IndependentTemperatures.ValidComparison(0,0,58,570,100)&&!IndependentTemperatures.ValidComparison(0,3,58,570,100)&&!IndependentTemperatures.ValidComparison(0,0,58,570,251),"par de temperatura valido");
        var gpuSelection=new DashboardGpuSelection();
        Require(!gpuSelection.UseIntel(0,0,10)&&!gpuSelection.UseIntel(0,0,10)&&gpuSelection.UseIntel(0,0,11)&&!gpuSelection.UseIntel(0,1,12)&&gpuSelection.UseIntel(3,null,13)&&!gpuSelection.UseIntel(0,null,14),"selecao GPU sem flapping e D3");
        Require(MetricTile.UsageLabel(1,true).Contains("Intel")&&MetricTile.TemperatureLegend(1,true).Contains("NVIDIA"),"identidade das GPUs distintas");
        Require(DashboardSampler.GpuPercent(0,true,0)==0&&DashboardSampler.GpuPercent(3,true,0)==null&&DashboardSampler.GpuPercent(-1,true,42)==null&&DashboardSampler.GpuPercent(0,false,42)==null,"GPU zero versus D3 e erro");
        var history=new MetricHistory();
        history.Add(1,0,null);history.Add(2,null,4);history.Add(2,99,99);
        Require(history.Count==2&&history.Value(0,false)==0&&!history.Value(1,false).HasValue&&history.Max(2)==4,"historico preserva zero, lacuna e duplicata");
        history.Add(64,8,null);Require(history.Count==1&&history.Max(64)==8,"janela 60 s");
        for(int n=0;n<400;n++)history.Add(65+n*.01,1,2);
        Require(history.Count==256&&history.Count==MetricHistory.Capacity,"buffer limitado a 256");
        history.Clear();
        for(int n=0;n<=240;n++)history.Add(1+n*.25,1,null);
        Require(history.Count==241&&history.Time(240)-history.Time(0)==60,"janela completa a 250ms");
        history.Clear();Require(history.Count==0,"limpeza historico");
        Console.WriteLine("OK: telemetria de painel simulada, sem hardware");
    }

    static void ResourceAndCadenceTest(){
        Require(Math.Abs(ProcessResourceLog.CpuPercent(2,10,8)-2.5)<.0001,"CPU processo normalizada");
        Require(Double.IsNaN(ProcessResourceLog.CpuPercent(2,0,8))&&Double.IsNaN(ProcessResourceLog.CpuPercent(-1,10,8)),"CPU invalida");
        Require(ProcessResourceLog.EstimateJoules(2,3)==6&&Double.IsNaN(ProcessResourceLog.EstimateJoules(2,0)),"energia calibrada");
        Require(SensorPollScheduler.SafeDelay(1000,120)==880&&SensorPollScheduler.SafeDelay(1000,1500)==1000&&SensorPollScheduler.SafeDelay(250,180)==125,"cadencia sem catch-up");
        var c=new AdaptiveCadence();c.Observe(1,65,true,80);c.Observe(2,78,true,80);
        Require(c.Period==250,"rajada qualificada 250ms");
        c.Observe(2.25,79,true,80);Require(c.Period==250,"rajada limitada");
        c.Observe(2.5,80,false,80);Require(c.Period==1000,"D3 perdido");
        c.Observe(3,65,true,80);c.Observe(4,80,true,80);Require(c.Period==1000,"cooldown");
        var r=new ThermalRiskShadow();r.Observe(1,65,true,true,65,null);r.Observe(2,78,true,true,79,null);r.Observe(3,95,true,false,95,null);
        Require(r.Completed(0)==1&&r.Completed(1)==1,"positivo observado antes de intervencao");
        Require(MultiRiskShadow.SelectThreshold(10,5,0,5,5,5)==.25,"suporte insuficiente");
        Require(MultiRiskShadow.SelectThreshold(40,10,10,20,10,30)==.15,"limiar causal");
        Require(MainForm.GpuAvailability(false,3,false,false)=="d3_unqualified","D3 em verificacao");
        Console.WriteLine("OK: recursos, cadencia limitada, censura e risco");
    }
    static void FluentVisualTest(){
        NitroTheme.SetLight(true);
        Require(FluentCommandPaint.TextColor(true,false).ToArgb()==System.Drawing.Color.White.ToArgb(),"contraste selecionado bloqueado");
        Require(FluentCommandPaint.TextColor(true,true).ToArgb()==System.Drawing.Color.White.ToArgb(),"contraste selecionado habilitado");
        Require(NitroTheme.Selected.ToArgb()==unchecked((int)0xFF0F52BA)&&NitroTheme.SwitchOn.ToArgb()==NitroTheme.Selected.ToArgb(),"azul primario");
        foreach(string role in new[]{"Title","Label","Body","Number","NumberStrong"}){
            using(var f=FluentFonts.Create(role,8)){
                Require(f.Name.StartsWith("Segoe UI",StringComparison.OrdinalIgnoreCase)&&f.Style==System.Drawing.FontStyle.Regular&&f.Size>=11,"fonte nativa e minimo: "+role+" / "+f.Name);
            }
        }
        using(var bmp=new System.Drawing.Bitmap(400,80))
        using(var g=System.Drawing.Graphics.FromImage(bmp))
        using(var f=FluentFonts.Create("Label",13)){
            Require(FluentText.Measure(g,"Máximo",f)<66,"Maximo cabe no segmento");
            Require(FluentText.Measure(g,"Monitoramento",f)<129,"Monitoramento cabe no rotulo");
        }
        foreach(float scale in new[]{1f,1.25f,1.5f}){
            var bounds=FluentText.DeviceRectangle(new System.Drawing.RectangleF(8,10,100,20),scale);
            Require(Math.Abs(bounds.Width-100*scale)<=1&&Math.Abs(bounds.Height-20*scale)<=1,"texto em pixels DPI "+scale);
            using(var font=FluentFonts.Create("Number",11))
                Require(Math.Abs(FluentFonts.DeviceFont(font,scale).Size-11*scale)<.01,"fonte escalada "+scale);
        }
        using(var image=new System.Drawing.Bitmap(64,40))
        using(var g=System.Drawing.Graphics.FromImage(image)){
            g.Clear(System.Drawing.Color.White);
            Glyphs.Draw(g,"settings",NitroTheme.Muted,4,4,18);
            Require(image.GetPixel(13,13).ToArgb()==System.Drawing.Color.White.ToArgb(),"engrenagem com furo central");
            int painted=0;for(int y=4;y<22;y++)for(int x=4;x<22;x++)if(image.GetPixel(x,y).ToArgb()!=System.Drawing.Color.White.ToArgb())painted++;
            Require(painted>40,"contorno da engrenagem vetorial");
        }
        NitroTheme.SetLight(false);
        Console.WriteLine("OK: fontes nativas, contraste e dimensoes Fluent");
    }
    [STAThread] static void Main() {
        FluentVisualTest();
        ResourceAndCadenceTest();
        Require(MetricTile.RamPercent(8,16)==50&&MetricTile.RamPercent(null,16)==null&&MetricTile.RamPercent(8,0)==null,"RAM percentagem valida");
        Require(MetricTile.FanScale(0,2054)==3000&&MetricTile.FanScale(1,1980)==2000&&MetricTile.FanScale(1,4100)==5000,"escala RPM sem truncamento");
        Require(MetricTile.Ratio(0,100)==0&&MetricTile.Ratio(100,100)==1&&MetricTile.Ratio(130,100)==1,"normalizacao visual");
        var displayValues=new[]{"42 °C","35 °C","30 °C","2054 RPM","1200 RPM"};
        Require(MainForm.DashboardTemperatures(displayValues,false)[1]=="Não disponível"&&displayValues[1]=="35 °C"&&MainForm.DashboardTemperatures(displayValues,true)[1]=="35 °C","GPU fallback so em diagnostico");
        Require(new Preferences().ui.closeToTray,"fechar preserva bandeja por padrao");
        Require(AutomaticAcquisition.EligibilityReason(60,55,20,40,35,3,true,true,true)==2,"D3 motivo");
        Require(AutomaticAcquisition.EligibilityReason(60,55,20,5,12,0,true,true,true)==8,"carga motivo");
        Require(SensorPollScheduler.CompensatedDelay(1000,120)==880&&SensorPollScheduler.CompensatedDelay(1000,1500)==1,"cadencia sombra");
        var fields=Enumerable.Repeat("123",28).ToArray();var stamp=new DateTimeOffset(1970,1,1,0,0,1,TimeSpan.Zero);
        Require(DiagnosticLog.DeltaSampleLine(stamp,750,String.Join(";",fields),fields,false)=="E;250;0","delta igual");
        var changed=(string[])fields.Clone();changed[27]="?";
        Require(DiagnosticLog.DeltaSampleLine(stamp,750,String.Join(";",changed),fields,false)=="E;250;8000000;?","delta ultimo campo");
        Require(DiagnosticLog.DeltaSampleLine(stamp,750,String.Join(";",changed),fields,true).StartsWith("D;250;"),"delta ancora");
        Require(MainForm.RpmDiagnostic(0,0,0,true,85,40,true,false,5)=="zero_under_load_or_heat","RPM zero quente");
        Require(MainForm.RpmDiagnostic(0,0,0,true,39,null,true,true,5)=="possible_oem_stop","RPM zero hipotese OEM");
        Require(MainForm.GpuAvailability(false,3,true,false)=="expected_d3"&&MainForm.GpuAvailability(false,0,false,false)=="missing_d0","ausencia GPU");
        AutomaticAcquisitionTest();
        DriveSnapshotTest();
        Require(ProcessLaunchObserver.InventoryAge(-.1)&&!ProcessLaunchObserver.PredictiveAge(-.1)&&!ProcessLaunchObserver.InventoryAge(-.3),"tolerancia somente inventario");
        Require(ProcessLaunchObserver.InventoryAge(5)&&!ProcessLaunchObserver.PredictiveAge(5)&&!ProcessLaunchObserver.InventoryAge(11),"separacao idade WMI");
        var risk=new ThermalRiskShadow();risk.Observe(1,65,true,true,65,null);risk.Observe(2,78,true,true,79,null);
        Require(risk.Fast&&risk.Hybrid&&risk.SuggestedMs==250,"risco rapido sem uso CPU");
        Require(ThermalRiskShadow.Cadence(73,3)==500&&ThermalRiskShadow.Cadence(60,0)==1000,"cadencia somente diagnostica");
        risk.Observe(3,86,true,true,86,null);risk.Observe(4,75,true,true,76,null);risk.Observe(5,70,true,true,71,null);
        Require(risk.Completed(0)==1&&risk.Summary.StartsWith("1,0,0,0,1,0,0,0"),"risco futuro");
        var recovery=new SmartRecoveryGate();Require(recovery.Arm(0x4100),"recuperacao armada");
        Require(!recovery.Observe(true,0x4100,1)&&!recovery.Observe(true,0x4100,1)&&!recovery.Observe(true,0x4100,2)&&recovery.Observe(true,0x4100,3),"tres amostras distintas");
        Require(!recovery.Observe(true,0x8200,4)&&recovery.Samples==0,"modo externo invalida");
        recovery.Cancel();Require(recovery.Arm(0x4100)&&recovery.Arm(0x4100)&&!recovery.Arm(0x4100),"limite recuperacao");
        var gapRecovery=new SmartRecoveryGate();Require(gapRecovery.Arm(0x4100),"recuperacao simulada");
        gapRecovery.Observe(true,0x4100,1);gapRecovery.Observe(true,0x4100,2);Require(!gapRecovery.Observe(true,0x4100,7)&&gapRecovery.Samples==1,"lacuna reinicia recuperacao");
        Require(!gapRecovery.Observe(false,0x4100,8)&&gapRecovery.Samples==0,"sensor invalido reinicia");Require(!gapRecovery.Observe(true,0x4100,Double.NaN),"rejeita timestamp invalido");gapRecovery.Cancel();Require(!gapRecovery.Observe(true,0x4100,9),"cancelamento manual");
        var adaptive=new AdaptivePeakShadow();Require(Math.Abs(adaptive.Predict(0,50,60,70,0,0)-60)<.001,"ensemble inicial");
        for(int i=0;i<20;i++)adaptive.Learn(0,50,50,60,70,adaptive.Predict(0,50,60,70,0,0),0,0);
        Require(adaptive.Predict(0,50,60,70,0,0)<60,"ensemble aprende causalmente");
        Require(MultiRiskShadow.Logistic(-3)<.1&&MultiRiskShadow.Logistic(0)==.5,"risco logistico");
        var memory=new MultiRiskShadow();memory.Observe(1,80,0,10,50,null,null,null,true,true);memory.Observe(2,55,-25,10,50,null,null,null,true,true);
        Require(memory.MemoryAlarm&&memory.RecentPeak==80,"memoria de pico");memory.Observe(3,86,31,10,50,null,null,null,true,true);
        Require(memory.Summary.StartsWith("1,0,")&&memory.Summary.Split(';')[3].StartsWith("1,0,0,0"),"janelas comuns memoria");
        var persisted=new AdaptivePeakShadow();persisted.Restore(adaptive.Export());Require(Math.Abs(persisted.Predict(0,50,60,70,0,0)-adaptive.Predict(0,50,60,70,0,0))<.001,"ensemble persistido");
        Require(AdaptivePeakShadow.Regime(3,0,0)==1&&AdaptivePeakShadow.Regime(0,60,40)==2&&AdaptivePeakShadow.Regime(-3,0,0)==3,"regimes");
        var bins=new FanMotionObserver();var bc=new double[12];var bg=new double[12];var bn=new int[12];bc[0]=2800;bg[0]=2600;bn[0]=2;
        bins.RestoreBins(bc,bg,bn);Require(bins.ContextFloor(true,55,10,3)==2800&&bins.ContextFloor(false,55,10,3)==2600,"patamar contextual restaurado");
        Require(bins.ContextFloor(true,80,50,0)==2500&&bins.ExportBinCounts()[0]==2,"fallback patamar global");
        DashboardTelemetryTest();
        CompactAndRidgeTest();
        ContinuousThermalShadowTest();
        UsageContextTest();
        BriefRecoveryTest();
        PersistentPredictionTest();
        PredictiveTest();
        NitroKeyTest();
        SensorHistoryTest();
        SmartHeatTest();
        FanCurveTest.Run();
        Require(GpuPowerState.IsNvidiaAdapter(@"pci\ven_10de&DEV_1234"),"identidade PCI NVIDIA");
        Require(!GpuPowerState.IsNvidiaAdapter(@"PCI\VEN_8086&DEV_1234")&&!GpuPowerState.IsNvidiaAdapter(null),"excluir GPU integrada e identidade ausente");
        Require(!new Reading { Functions=0, Limit=100 }.BatteryLimitKnown,"limite generico nao confirmado");
        Require(new Reading { Functions=1, Limit=80 }.BatteryLimitKnown,"limite 80 confirmado");
        Require(new Reading { Functions=1, Limit=100 }.BatteryLimitKnown,"limite 100 confirmado");
        Require(!new Reading { Functions=1, Limit=50 }.BatteryLimitKnown,"limite inesperado");
        PreferencesTest(); FanRestoreTest();
        Check("Não disponível",0,"sem amostra passiva válida");
        Check("Não disponível",10,"sem amostra passiva válida");
        Check("60 °C",0,"sem amostra passiva válida");
        Check("60 °C",10,"leitura passiva recente");
        Console.WriteLine("OK: 4 casos simulados");
    }
}
