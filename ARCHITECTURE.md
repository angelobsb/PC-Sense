# Arquitetura — mapa de consulta

Windows Forms C# 5, .NET Framework, x64, System.Management/WMI, Win32 P/Invoke e NVML dinâmica. Fontes sob src/, namespace NitroControleLite. Arquivos separados por responsabilidade, sem dependência nova.

| Área | Arquivos e símbolos |
|---|---|
| Entrada e versão | NitroControleLite.cs: Program, AssemblyVersion |
| Interface | MainForm.cs e MainForm.*.cs: painel, bandeja, ações, supervisão; UiControls.cs: controles e tema |
| Configuração | Preferencias.cs (dados), PreferenceStore.cs, ThermalProfileStore.cs, LoginTask.cs, MainForm.SettingsDialog.cs |
| Visualização | SensorCharts.cs: SensorHistory/SensorTile; DashboardMetrics.cs: DashboardSampler/MetricTile |
| Tema e teclado UI | ThemeAndKeys.cs: ThemeSettings, NitroKeyInput |
| Hardware Acer | Hardware.cs: Reading, BatteryChargeTelemetry, Hardware; KeyboardControl.cs |
| GPU/CPU | GpuCpuTelemetry.cs: GpuPowerState, CpuActivity; TemperatureSensors.cs: sensores independentes e NVML |
| Coleta | SensorAcquisition.cs: AutomaticAcquisition, Sensors; Polling.cs: SensorPollScheduler, AdaptiveCadence |
| Política e comandos | FanCurve.cs, FanControl.cs, SmartFanPolicy.cs: gate, política, verificação e fallback |
| Modelos experimentais | ProcessContext.cs, PredictiveModels.cs, ThermalObservers.cs: observadores e predição |
| Diagnóstico | Diagnostics.cs: DiagnosticLog e ProcessResourceLog |
| Build e lançamento | tests/Validar.ps1 e src/ABRIR_APP.cmd: lista idêntica de fontes, manifesto e ícone |
| Atualizador | dev/Testar.ps1, dev/Sessao.cs e ATUALIZAR_E_TESTAR.cmd |
| Gates | scripts/*-AI.ps1; tests/PassiveStatus.cs, Atualizador.ps1 e Python |

A política térmica e WMI não foram reescritas. A divisão preserva corpos das classes; MainForm continua parcial com MainForm.Preferences.cs. Novos arquivos de produção exigem inclusão nas duas listas de compilação (check automático).

Detalhes por tarefa: [base técnica](docs/BASE_CONHECIMENTO.md), [validação](docs/VALIDACAO.md), [entrega](docs/ENTREGA.md). Histórico de arquitetura e decisões: [3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/ARCHITECTURE.md).

## Seguir o fluxo da interface

| Arquivo em src/ | Onde começar |
|---|---|
| MainForm.cs | Estado, navegação e diagnóstico |
| MainForm.Layout.cs | Construção, escala e temas |
| MainForm.Lifecycle.cs | Inicialização, mensagens e descarte |
| MainForm.Prediction.cs | Observação e persistência da previsão |
| MainForm.FanControl.cs | Parada, proteção e ações das ventoinhas |
| MainForm.HardwareStatus.cs | Estado coletado e ensaios condicionais |
| MainForm.Monitoring.cs | Intervalo e atualização do monitoramento |
| MainForm.Preferences.cs | Preferências e escolhas |
| MainForm.SettingsDialog.cs | Janela de configurações |
| MainForm.Settings.cs | Aplicação das opções e prontidão |

A aquisição alimenta a apresentação e a política térmica. Observadores em sombra não comandam hardware. Serialize as operações e confirme a escrita antes de apresentar o estado. Mantenha a mesma ordem de fontes nos dois compiladores.
