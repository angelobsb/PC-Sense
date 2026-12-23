---
version: 3.7.54
---

# Estado do PC Sense

## Revisão de manutenção

- A revisão parcial baseada em `5d540c6` e a comparação reproduzível do verificador de versões estão em [Revisão de código](docs/REVISAO_CODIGO.md). O tempo medido para 35 commits sintéticos caiu de 0,498581 s para 0,285650 s na mediana de sete repetições. Isso mede a CI local, não o aplicativo.
- Após autorização do usuário, o provedor Acer que não implementa escrita passou a retornar falha e o filtro de ventoinhas exige modelo, BIOS e instância específicos. O comportamento anterior e a correção foram testados com WMI simulada. Nenhum comando de hardware foi executado nesta revisão.
- A leitura dos formatos compactos v3 e v4 compartilha a verificação de campos. Testes de caracterização cobrem formatos legados, ordem e mensagens de erro. A revisão integral do código permanece pendente, conforme [Revisão de código](docs/REVISAO_CODIGO.md).
- A curva progressiva de ventoinhas agora tem testes simulados dos limites, emergências e redução gradual, integrados à validação Windows. A lógica de controle permanece inalterada; ainda não há validação física.

- A revisão de encerramento e telemetria identificou falhas corrigidas no encerramento de PCs genéricos e na seleção da GPU NVIDIA. A remoção de duas condições constantes preserva o comportamento. Veja [Revisão de código](docs/REVISAO_CODIGO.md).

## Revisão local do PC Sense

- A seleção genérica prioriza sensores de nome reconhecido com valores válidos e rejeita empate de prioridade. A seleção é por regras fixas, não compara precisão em hardware real. Múltiplas GPUs permanecem ambíguas. O estado de energia da GPU genérica permanece desconhecido, embora uma temperatura identificada possa aparecer no gráfico.
- Foram executados no Linux 19 cenários simulados de seleção e apresentação e 5 de integração com provedor simulado. Os comandos estão em `docs/PROMPT_TESTES_SENSORES.md`. A leitura genérica chama `UpdateAll`, que pode consultar a GPU. Seu impacto em suspensão e consumo ainda precisa de validação em equipamento real.
- Compilação cruzada das fontes em Linux com SDK .NET 8, referências .NET Framework 4.7.2 e C# 5 passou. O compilador apontou CS0162 em `TemperatureSensors.cs:426`, em uma condição `if(false)` anterior a esta revisão. A compilação não incluiu os recursos do pacote nem substitui o validador Windows.
- A identidade visível e o pacote de CI foram atualizados para PC Sense. Nomes de armazenamento e referências históricas permanecem para compatibilidade.
- Em hardware genérico, o limite de carga não é apresentado como confirmado quando o firmware não informa suporte. O controle correspondente permanece indisponível até existir uma leitura compatível.
- O validador reúne fontes C# recursivamente e inclui as bibliotecas em `src/lib`. O lançamento local usa o mesmo build. A biblioteca LibreHardwareMonitor requer .NET Framework 4.7.2.
- O atualizador aponta para o repositório PCSense e seleciona o commit mais recente do canal escolhido, `develop` por padrão. As novas versões incluem bibliotecas verificadas e têm pastas separadas para permitir retorno. A tarefa de login copia as bibliotecas para a pasta protegida da versão. Esses caminhos precisam de validação no Windows antes da distribuição.
- Em Linux, os testes PowerShell exercitaram referências Git locais, mudanças concorrentes, seleção de novo commit com a mesma versão e rejeição de bibliotecas ausentes ou alteradas. Testes C# exercitaram cópia e identificação dos arquivos. As fontes normal e DEV_TEST compilaram em modo cruzado; o aviso preexistente CS0162 permanece. Esses testes não executaram Windows, Agendador, elevação ou aplicativo.
- A [validação automática Windows do commit f43fa57](https://github.com/angelobsb/PCSense/actions/runs/51238389701) passou em 3.7.45, incluindo build e testes sem hardware. A geração e publicação de pacote foram ignoradas para `develop`. O teste não executou a atualização completa, UAC, Agendador, interface nem sensores físicos. O primeiro fluxo falhou por caminhos de teste e foi corrigido no commit f43fa57.
- Versões anteriores do atualizador que não registraram hashes das bibliotecas não são elegíveis para retorno automático pelo novo fluxo. São necessárias duas versões novas e verificadas para testar o retorno completo.
- Ainda é necessário validar no Windows a interface, o atualizador de ponta a ponta, a tarefa de login e o pacote.
- A validação física e os controles de hardware dependem de equipamento autorizado e supervisionado.

## Registro histórico da candidata 3.7.40

A candidata tratava da identidade da GPU e da comparação térmica. A base histórica foi [baf4796](https://github.com/angelobsb/NitroSenseLite/commit/baf479600779263ea04cb67e3d065740cf655eae). As observações abaixo pertencem àquela revisão e não certificam o estado atual.

- Log 3.7.39 de 22/12 (12:16–12:20, 244 amostras, 248 s): 154 NVML / 155 D0, 89 D3; 26 alternativas Acer, 64 ausentes. GPU 44–66 °C (180 valores, inclui WMI); ESIF 46–90 °C. Mediana coleta 97,6 ms; p95 177,5 ms; máximo 1046,6 ms; mediana intervalo 1013,9 ms. CPU app 0,305%, pico working set 106,8 MiB; energia não medida. Smart: 243,843 s sem indisponibilidade/parada registrada. Aquisição selecionou reuse (mediana térmica 30,601→15,397 ms; 12 por modo). Sem pares WDDM/NVML: print 3.7.37, 58 versus 57 °C, insuficiente para calibrar.
- Correção visual de cache de uso NVIDIA (independente da política), identificação Intel/NVIDIA explícita, comparação pareada com WDDM limitada e somente diagnóstica; não há offset nem mudança nas proteções. Validar novos pares e latência no Acer. APTC em sombra, evidência insuficiente para alterar sua política.
- [Evidências da 3.7.39](https://github.com/angelobsb/NitroSenseLite/pull/14).
- Estados confirmados continuam separados da disponibilidade de interação; proteção térmica e sensores preservados.
- [Evidências da 3.7.38](https://github.com/angelobsb/NitroSenseLite/pull/13).
- [Evidências da 3.7.37](https://github.com/angelobsb/NitroSenseLite/blob/ff4b301d995629f45f301d9640d2008094d9d7a4/PROJECT_STATE.md).

## Histórico preservado
- [Estado e evidências até 3.7.36](https://github.com/angelobsb/NitroSenseLite/blob/f4a6787a82a1b85636b375aca9f86d0aef7f5061/PROJECT_STATE.md).
- [Estado e evidências até 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/PROJECT_STATE.md).
- [Governança develop 3.6](https://github.com/angelobsb/NitroSenseLite/blob/336da26ef34c9edb233a5171052ad3b5bbc1accf/AGENTS.md).
- [Regras e decisões anteriores 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/AGENTS.md).
