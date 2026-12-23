# Revisão da coleta de sensores no Windows

Esta revisão é estática e não comprova comportamento em nenhum computador. A consulta às fontes externas retornou HTTP 403, inclusive em nova tentativa. As referências ao final são pontos de partida e não foram verificadas nesta sessão.

Os achados abaixo registram a revisão original. Uma alteração posterior passou a atualizar o provedor e a rejeitar valores inválidos, leituras ambíguas e a atribuição de `DesiredSpeed` como RPM da CPU na coleta genérica. A validação em hardware continua pendente. A pesquisa posterior em repositórios abertos está em [PESQUISA_PROJETOS_SENSORES.md](PESQUISA_PROJETOS_SENSORES.md).

## Disponibilidade por tipo de dado

| Dado | Caminho possível | Limite importante |
|---|---|---|
| Uso de CPU e memória | Contadores do Windows, informações de memória e WMI | O contador precisa de intervalo entre amostras. Memória física e de GPU são medidas diferentes. |
| Carga e bateria | `SystemInformation.PowerStatus` e `Win32_Battery` | Um desktop pode não ter bateria. Nem todos os estados ou propriedades estão disponíveis. |
| Temperatura de CPU | LibreHardwareMonitor e interfaces específicas de plataforma | O Windows não garante um sensor CPU Package em todo equipamento. Uma zona térmica ACPI não comprova a temperatura do processador. |
| Temperatura e uso de GPU | Interfaces Windows/WDDM quando suportadas e APIs do fabricante, como NVML | Suporte depende do adaptador e driver. Consultas podem afetar o estado de energia de GPU dedicada. |
| RPM e controle de ventoinha | Telemetria exposta pelo firmware, provedor OEM ou biblioteca compatível | `Win32_Fan` pode não estar preenchido. `DesiredSpeed` representa velocidade desejada e não deve ser apresentada como medição de RPM. Não há garantia de controle genérico seguro. |
| Temperaturas auxiliares | Sensores identificados pelo firmware ou biblioteca de hardware | A primeira temperatura encontrada não identifica sua localização física. |

Não existe garantia de obter todas as medições em qualquer hardware. Drivers de baixo nível ampliam a cobertura, mas exigem análise de procedência, compatibilidade, assinatura, privilégios e impacto. A disponibilidade de um valor não comprova sua identidade ou adequação a uma decisão térmica.

## Achados prioritários

1. `src/Hardware/Providers/AcerWmiFanControl.cs` anuncia controle manual quando a classe WMI existe. `SetDutyPercent` retorna sucesso sem escrever e `SetAutoMode` delega a esse método. Esse provedor aparece sem uso direto encontrado na pesquisa do código. Não deve ser integrado nem usado como evidência de controle até existir implementação e confirmação reais.
2. `src/FanControl.cs` usa a presença de Acer WMI como critério de `Compatible`. A presença da classe não confirma modelo e BIOS, apesar de outras verificações de instância nos caminhos de escrita. O filtro deve exigir identidade e versão validadas antes de qualquer funcionalidade OEM.
3. Na revisão original, o provedor usava `Win32_Fan.DesiredSpeed` como RPM da CPU e atribuía a primeira ventoinha da placa-mãe à CPU. A coleta genérica atual exige um sensor com nome reconhecido. A correspondência ainda precisa de validação física.
4. Na revisão original, `ReadUniversal` não atualizava o provedor. A coleta atual chama `LhmProvider.UpdateAll` antes de selecionar leituras. É necessário avaliar o impacto dessa atualização na GPU real.
5. A revisão original encontrou uso de zero para leituras ausentes, inferência do estado da GPU pela temperatura e tempos fictícios. A coleta atual preserva ausência e estado desconhecido e mede a duração total. A implementação precisa de validação no Windows.
6. A revisão original encontrou seleção da primeira GPU ou do primeiro sensor disponível. A coleta atual rejeita múltiplas GPUs e usa nomes reconhecidos com prioridade fixa. Isso não estabelece qual fonte é mais precisa em cada equipamento.
7. `WindowsBatteryTelemetry.IsPluggedIn` trata apenas `BatteryStatus == 2` como conectado. Os demais estados não justificam concluir que a alimentação externa está ausente. `Convert.ToInt32(null)` também pode produzir zero para uma propriedade ausente. O serviço `TelemetryService` não possui chamadas encontradas fora da própria definição.
8. O projeto também contém código específico para Intel ESIF, NVIDIA NVML, WDDM e Acer. Esses caminhos não são universais e precisam manter sua identificação, restrições de energia e validação de hardware.
9. A revisão original identificou cópias do executável sem as bibliotecas. O fluxo atual copia as dependências e verifica hashes no atualizador. O pacote e esses caminhos precisam ser testados no Windows, com reversão e integridade das dependências.

## Critérios para uma implementação portátil

- Enumerar capacidades disponíveis sem assumir que um sensor existe. Manter identificador do dispositivo, nome original, unidade, origem, instante da amostra, erro e estado indisponível.
- Associar GPU e ventoinha apenas quando houver identidade confiável. Expor medições ambíguas com seu nome original, sem classificá-las como CPU ou GPU.
- Validar valores, rejeitar NaN e infinito e não converter ausência em zero. Medir tempos reais e manter o estado de energia como desconhecido quando não houver leitura própria.
- Serializar o acesso à biblioteca e definir inicialização, atualização, descarte e isolamento de falhas. Avaliar custo, privacidade e efeitos de acordar a GPU antes de ativar provedores adicionais.
- Manter o monitoramento separado do controle de ventoinhas. Somente habilitar comandos específicos para hardware e firmware confirmados, com leitura de retorno, watchdog e recuperação já previstos pelo projeto.
- Testar sensores ausentes, múltiplas GPUs, zero real, resultados inválidos, suspensão, retomada e falha de driver com provedores simulados. Depois validar em máquinas reais de fabricantes distintos, sem alterar firmware nos testes de descoberta.

## Referências para verificar quando houver acesso

- Microsoft, classe [Win32_Fan](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-fan).
- Microsoft, classe [Win32_Battery](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-battery).
- Microsoft, [Windows sensor platform](https://learn.microsoft.com/en-us/windows/win32/sensorsapi/sensor-and-location-platform-portal).
- Microsoft, [D3DKMTQueryAdapterInfo](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtqueryadapterinfo).
- NVIDIA, [NVML API Reference](https://docs.nvidia.com/deploy/nvml-api/).
- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), documentação e código do projeto. Verificar versão, licença e dependências da DLL distribuída antes de atualizá-la.
