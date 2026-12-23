# Base de conhecimento do PC Sense

Use esta referência para interpretar observações. Para executar testes, siga [Validação](VALIDACAO.md). Consulte [Entrega](ENTREGA.md) para canais e publicação.

## Ambiente observado

- Equipamento dos ensaios históricos: ANV15-52, BIOS V1.60, i9-13900H, RTX 4060 Laptop. O monitoramento genérico para outros computadores permanece em desenvolvimento. Confirme modelo e BIOS antes de comandos de hardware.
- Interface AcerGamingFunction via WMI foi usada para leitura de RPM e seleção de Auto/Máximo/Personalizado. Registros históricos contêm Auto 0x4100, Máximo 0x8200, Custom 0xC300. Não são especificação oficial universal.

## Sensores e limitações

- Sensor ESIF 5 foi responsivo a carga, mas CPU Package não foi identificado definitivamente. Acer WMI apresentou 25 °C fixos em testes anteriores. Nunca trate uma fonte incerta como temperatura exata de junção.
- NVML forneceu temperatura da RTX 4060 durante jogos. D0/D3 e ausência de leitura devem ser diferenciados; consultas podem despertar GPU. A telemetria de uso e consumo NVML foi acrescentada na v3.4, segundo histórico; verificar no código importado.

## Controle térmico, áudio e interface

- Curvas agressivas v2.7–v3.3 produziram ruído excessivo. Auto nativo é o controlador de referência; intervenções devem ser justificadas por temperatura sustentada e insuficiência de refrigeração, preservando emergência e retorno seguro.
- v3.2: mitigação de estalos de áudio por redução das consultas frequentes (1–3 s passivos, 1 s Inteligente, conforme histórico). Causa DPC/ISR é hipótese, não medição confirmada.
- v3.4: regras de emergência e recuperação ajustadas; limiares são experimentais, não recomendações oficiais da Acer.
- v3.5: histórico de 60 s e tolerância gráfica a atrasos curtos, sem fabricar amostras, conforme entrega anterior. Validar visualmente no Windows.

## Classificar novas descobertas

| Classe | Evidência necessária |
|---|---|
| Confirmado | Reprodução independente no ambiente identificado |
| Observado | Medição com origem, data e limitações |
| Hipótese | Pergunta e teste que pode refutá-la |
| Experimental | Implementação isolada e critério para promoção |
| Superado | Referência à decisão substituta |

Registre versão, BIOS, método, unidade, resultado e limites. Um resultado em um aparelho não comprova compatibilidade com outro modelo.

## Referências técnicas para verificar durante manutenção

- Intel i9-13900H: https://www.intel.com/content/www/us/en/products/sku/232135/intel-core-i913900h-processor-24m-cache-up-to-5-40-ghz/specifications.html
- NVIDIA NVML: https://docs.nvidia.com/deploy/nvml-api/latest/api/group__nvmlDeviceQueries.html
- Microsoft estados de energia: https://learn.microsoft.com/en-us/windows-hardware/drivers/kernel/device-sleeping-states
- Fan Control: https://github.com/Rem0o/FanControl.Releases

## Estudos anteriores

Consulte os [registros originais](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/BASE_CONHECIMENTO.md) para reproduzir os estudos. Instruções antigas de canal e pendências não determinam o estado atual.

## Revisão de 14/12/2026

Cópia isolada reconstruída em Linux, sem acesso ao G:. Commits locais 6fe7fe1 (main 3.5) e a73513a (develop 3.6). Manifesto e AssemblyVersion 3.6.0.0. SHA256 do ZIP 3.6 b46414d429fe231bcff7770917865441c4cf2c689416026070a7bdd3c8802d90. O histórico original não foi consultado. A 3.6 acrescentou uso de CPU, aviso ESIF, idade e origem da leitura GPU e NVML passivo em D0 na tomada com cache de 5 s.

Log NitroSense_Lite_v3.4_20261214_195322_443.txt do ANV15-52 BIOS V1.60, do START ao END. Contagem efetiva de 2.981 registros (corrige a estimativa de 2.982), 1.178 amostras. Intel ESIF 48–98 °C, sem confirmação de CPU Package. GPU final 44–76 °C em 1.105 amostras, 73 sem valor numérico. CPUfan 2.328–7.384 RPM e GPUfan 2.067–7.092 RPM. Coleta 33–1.869 ms, intervalo máximo 4.229 ms, duas leituras lentas de 1.769 e 410 ms. Quatro decisões de Máximo e quatro retornos a Auto. Nove pedidos com dupla confirmação, incluindo reaplicação de Auto. Sem evidência suficiente para alterar proteção ou cadência.

Em GPU_SOURCE, 728 registros sem valor independente, dos quais 429 indicavam leitura passiva recente. SAMPLE pode usar alternativa Acer. A 3.6 ainda anexava esse texto incondicionalmente ao reutilizar o cache. A candidata 3.6.1 exige valor disponível e marca temporal positiva para esse rótulo. A mudança afeta apenas diagnóstico e identificação da versão. Verificar em novo log sob supervisão. Não inferir melhora de disponibilidade, temperatura ou desempenho.

## Execução histórica de desenvolvimento

O símbolo DEV_TEST inclui o protocolo de troca entre processos e logs locais por build. A saída usa ExitApp e as confirmações existentes. ABRIR_APP.cmd continua com o fluxo normal, sem o protocolo de troca. Versão observada à época: 3.6.1. O commit diferencia cada revisão de teste.

## 3.7.0 — preferências e login

Base dee6ccb. Por solicitação do usuário, a tarefa de login usa o binário escolhido em Program Files e o token interativo elevado do usuário. O parâmetro --login elimina as três esperas de 500 ms. Mantidas as leituras de hardware em sequência. START_TIMING mede a inicialização interna a partir da construção da janela, sem incluir o tempo de despacho do Agendador. A tarefa é independente da pasta Testes.

O modo salvo corresponde à última seleção confirmada, não a intervenções temporárias do controlador. O modo Inteligente pode aguardar até 30 s de coleta passiva por amostra válida, inclusive GPU em suspensão confirmada. Para sair de Máximo em direção a Auto, a restauração exige três amostras frias com GPU independente e nova verificação antes da escrita. Não há alteração nas curvas. Restaurar padrões requer sair do modo Inteligente.

3.7.1 — substitui a janela de 30 s por 120 s. A intenção é registrada antes da primeira consulta. Apenas a leitura de modo confirmada pode iniciar supervisão. As curvas e as proteções permanecem iguais. Não foi recebido o log original do login relatado.

## 16/12/2026 — APTC candidato

Log v3.7.5 justifica observar picos independentes de abertura; a v3.7.8 já amplia contexto e retorno breve. A versão candidata 3.7.9 acrescenta observador contínuo em sombra, previsão 2/5/10 s e métricas contra persistência. Não altera proteções nem instala sensores/drivers. CPU Package Power, identificação de CPU Package e modelo RC exigem fonte comprovada e testes supervisionados; não inferir watts de CPU%. A desaceleração OEM não é controlável diretamente por essa previsão.

## 3.7.10 — candidata
- Log compacto v2: 28 campos por amostra, estado de fonte somente quando muda, rotação 2 MiB x 5 por pasta para segmentos compactos, exportação dos segmentos da sessão ainda retidos. Logs legados preservados. Falhas de exclusão não interrompem a captura.
- Contexto: reconstrução assíncrona em 30/60/120 s e máximo três tentativas; causa categorizada sem nomes de processo. APTC independente.
- APTC: alvo exclusivamente futuro, classificação apenas ESIF inicial abaixo de 85 C, censura por intervenção; Ridge treinado em v3.7.5 (alpha=25), ajuste causal de viés por sessão e ETA de RPM em sombra. Filtro rápido auxiliar apenas para aumentar demanda CPU em Custom; redução, Auto, Máximo e emergência preservados.
- Mede latência CPU e GPU separadamente sem aumentar cadência ou concorrência WMI. Script opcional de descoberta de contadores de energia (somente leitura); potência CPU Package/RC e separação assíncrona da coleta/controle dependem de validação do provedor.
- Atualização normal registra a candidata compilada e testada para o próximo login; /validar e /voltar preservam login por padrão. Sem Git/compilação no login.
- Build e testes físicos Windows pendentes.

Amostra compacta inclui código da fonte GPU; estados SMART_IDLE são registrados em transição, pico >=85 C ou heartbeat de 60 s. Filtros são deriváveis das amostras brutas; decisões e recuperação continuam detalhadas. FAN_MOTION mede resposta observada ao Máximo e rampa de retorno ao Auto, atualiza suavemente ETA de sessão apenas após rampas válidas; não autoriza comandos. Comparação Ridge/Auto usa também MAE da mesma subamostra.


Para os estudos de robustez, prioridades e seleção da coleta, consulte [as entradas 3.7.19 a 3.7.21](../CHANGELOG.md).
