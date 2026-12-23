# Revisão de código e medições

Base examinada: commit `5d540c65373ddab236cf7ce753069f9a54d99126`, versão 3.7.46. A árvore estava limpa no início. A [CI Windows da base](https://github.com/angelobsb/PCSense/actions/runs/51240279285) passou.

## Escopo e limitações

Foram examinados os pontos de entrada, o mapa de arquitetura, a aquisição e seleção de sensores, partes do controle térmico, persistência, atualização, build, CI e testes de logs e versões. O inventário cobre as fontes próprias presentes no checkout, mas esta revisão não examinou todas as linhas da interface, dos modelos térmicos e dos caminhos de hardware. Ela permanece parcial. As bibliotecas binárias incluídas não foram auditadas como código-fonte do projeto.

Na base, passaram os 9 testes Python, inventário, recursos, testes isolados de sensores e cópia de arquivos, testes PowerShell de versão e atualizador e verificação de documentação. A compilação cruzada para .NET Framework passou com o aviso preexistente CS0162 em `TemperatureSensors.cs:426`. O ambiente Linux não executa o aplicativo Windows nem reproduz sensores, UAC ou Agendador de Tarefas.

## Mudança e desempenho

O verificador de histórico de versões relia o mesmo commit quando ele aparecia como versão atual e como pai do próximo. A alteração reutiliza o resultado apenas durante uma chamada de verificação. A ordem, os resultados e as mensagens de erro permanecem cobertos pelos testes, inclusive para um commit inválido no meio da sequência.

Medição em Linux x86_64, Python 3.12.14 e Git 2.56.1, sem outros testes em execução. A entrada consistiu em 35 commits sintéticos válidos no mesmo repositório temporário. As duas implementações receberam os mesmos dados, foram aquecidas uma vez e executadas em ordem alternada por sete repetições.

| Cenário | Mediana anterior | Mediana alterada | Variação |
|---|---:|---:|---:|
| Verificação de 35 commits | 0,498581 s | 0,285650 s | -42,71% |

Para repetir a comparação a partir da raiz, execute `python tests/benchmark_version_history.py --baseline 5d540c6`. O tempo mede a verificação da CI, incluindo processos Git locais. Não mede inicialização, consumo ou velocidade do aplicativo.

## Problemas Acer tratados com autorização

- `AcerWmiFanControl.SetDutyPercent` retornava sucesso sem escrever no hardware. Com autorização, o provedor passou a informar que não oferece controle manual e a retornar falha para os comandos não implementados.
- `FanControl.Compatible` verificava a existência da interface Acer WMI sem confirmar explicitamente modelo e BIOS. Com autorização, o filtro passou a exigir o modelo ANV15-52, a BIOS V1.60 e a instância de firmware identificada, além da interface WMI.

O comportamento anterior foi caracterizado com WMI simulada antes das mudanças. Os testes posteriores não acionam firmware. As alterações restringem comandos e podem tornar recursos indisponíveis em outros equipamentos ou versões de BIOS. A validação física continua pendente e sujeita à identificação do equipamento e à supervisão previstas em [Segurança](../SECURITY.md).

## Continuação da revisão

Na base `609fbfa`, a [CI Windows](https://github.com/angelobsb/PCSense/actions/runs/51241903827) passou. A leitura de logs compactos v3 e v4 foi simplificada com uma função compartilhada para verificar o número de campos. Antes da alteração, testes de caracterização confirmaram formatos antigos, ordenação, espaços finais e mensagens de erro. Os mesmos testes passaram após a alteração. Esta mudança visa manutenção e não reivindica ganho de desempenho.

A revisão integral permanece pendente para partes da interface, modelos térmicos e caminhos que dependem de hardware. O resultado da CI não comprova comportamento físico ou visual.

Na continuação, foram examinadas a curva progressiva, a política de recuperação e as classes dos modelos e observadores térmicos. A curva não tinha testes diretos: foram acrescentadas verificações das faixas de temperatura, de leituras ausentes ou antigas, das situações de emergência e dos estágios de redução. Os ensaios são simulações e não alteram a política existente nem comprovam o comportamento físico das ventoinhas. Ainda faltam partes da interface e caminhos de hardware para completar a revisão.

## Fluxos de interface e telemetria

A inspeção de inicialização, encerramento e aquisição identificou dois pontos que exigem decisão antes de alterar comportamento:

- `MainForm.Lifecycle.cs`: `ExitApp` interrompe timers e marca uma operação pendente antes de conferir a compatibilidade Acer. Em um PC genérico, o retorno antecipado pode deixar a instância aberta sem monitoramento e sem liberar a operação.
- `GpuCpuTelemetry.cs`: a enumeração de adaptadores que alimenta o estado de energia da GPU NVIDIA aceita todo adaptador com nome e identificador. Uma GPU integrada pode causar ambiguidade ou ser identificada como NVIDIA. A validação precisa incluir um adaptador integrado sozinho e um sistema híbrido.

Foram removidas duas condições constantes que não afetavam a execução. A consulta de nome da NVML e a seleção atual de adaptadores continuam com os mesmos resultados.

Com autorização, o encerramento em PCs genéricos passou a executar a limpeza normal. A consulta de energia passou a considerar apenas adaptadores PCI NVIDIA e mantém a exigência de um único candidato. O teste automatizado cobre o filtro de identidade. O encerramento na interface e a leitura em um sistema híbrido real dependem de ensaio no Windows.

Na análise dos provedores genéricos, foi removida uma função privada sem chamadas que consultava `Win32_Fan.DesiredSpeed`. Esse campo representa a velocidade solicitada. A leitura de RPM continua vindo de sensores identificados pelo LibreHardwareMonitor. Foram examinados também os caminhos de atualização das preferências, renderização dos gráficos e descarte de recursos na interface.

## Inventário e validação final

O inventário do aplicativo contém 43 fontes C#. O fluxo de compilação usa os arquivos `.cs` ativos, e o atualizador e o empacotamento também usam extensões explícitas. Quatro cópias antigas com sufixo `.bak_pc_sense` estavam versionadas e sem referências no repositório. Foram retiradas da árvore de trabalho e seguem disponíveis no histórico do Git.

Os nomes históricos no Registro e no Agendador de Tarefas fazem parte dos contratos de compatibilidade com instalações existentes. A marca visível do aplicativo é PC Sense.

A CI Windows verifica compilação e testes automatizados. A validação interativa de layout e DPI, encerramento, login, sensores e controle Acer exige um computador com Windows e, para os comandos de firmware, o equipamento compatível sob supervisão.
