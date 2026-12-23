# Histórico do PC Sense

As pendências registradas em cada versão descrevem o momento da alteração. Consulte o [estado atual](PROJECT_STATE.md) para decisões de entrega.

## 3.7.56 - adicionar lancador PC Sense para a ultima versao de develop

- adicionar lancador PC Sense para a ultima versao de develop.

## 3.7.55 - retirar copias antigas de fontes preservadas no historico

- retirar copias antigas de fontes preservadas no historico.

## 3.7.54 - remover consulta sem uso a velocidade solicitada de ventoinhas

- remover consulta sem uso a velocidade solicitada de ventoinhas.

## 3.7.53 - restringir consulta de energia aos adaptadores NVIDIA

- restringir consulta de energia aos adaptadores NVIDIA.

## 3.7.52 - concluir encerramento em PCs sem controle Acer

- concluir encerramento em PCs sem controle Acer.

## 3.7.51 - remover condicoes inalcançaveis da telemetria e registrar achados

- remover condicoes inalcançaveis da telemetria e registrar achados.

## 3.7.50 - testar limites e seguranca da curva progressiva de ventoinhas

- testar limites e seguranca da curva progressiva de ventoinhas.

## 3.7.49 - Simplificar leitura de logs compactos com compatibilidade

- Simplificar leitura de logs compactos com compatibilidade.

## 3.7.48 - Validar identidade e bloquear comandos Acer nao implementados

- Validar identidade e bloquear comandos Acer nao implementados.

## 3.7.47 - Reduzir consultas repetidas na verificacao de versoes

- Reduzir consultas repetidas na verificacao de versoes.

## 3.7.46 — Incremento de versão a cada alteração

- Incremento de versão a cada alteração.

## 3.7.45 — Atualizador e bibliotecas por versão

- Atualizador aponta para o repositório PCSense e usa o commit mais recente do canal selecionado, `develop` por padrão. Confere a referência antes de iniciar a versão.
- Executável e bibliotecas ficam em pastas separadas por build, com verificação de integridade antes da execução ou do retorno. A cópia para login inclui as bibliotecas em uma pasta específica do conjunto de arquivos.
- Validação e retorno de builds legados sem hashes de bibliotecas exigem tratamento separado. Testes completos no Windows, inicialização e login permanecem pendentes.

## 3.7.44 — Monitoramento genérico em desenvolvimento

- A versão declarada no manifesto e no assembly é 3.7.44. O histórico Git registra alterações de compatibilidade genérica e de leitura de sensores desde a 3.7.40.
- A revisão local acrescentou seleção conservadora de sensores, testes simulados e textos de identidade PC Sense. A seleção usa prioridades fixas e não comprova precisão em hardware real.
- O painel deixa de apresentar um limite de bateria genérico como confirmado quando o firmware não informa suporte. Textos e orientações distinguem os recursos Acer do monitoramento genérico em desenvolvimento.
- Compilação e testes completos no Windows, interface, distribuição com dependências e ensaios físicos permanecem pendentes. Consulte o [estado atual](PROJECT_STATE.md).

## 3.7.40 — Identidade da GPU e comparação térmica
- Uso NVIDIA atualizado na sessão NVML existente, cache visual separado da política térmica de 10 s; estado D3/ausente não vira zero.
- Rótulos Intel/NVIDIA explícitos; origem e comparação WDDM/NVML no diagnóstico. Comparação em D0, temperaturas moderadas, fora de ensaios/recuperação, no máximo uma por minuto; sem compensação artificial.
- Mantidos os gates térmicos, fan control, histórico e escalas. Validação física e pares reais pendentes.

## 3.7.39
- Nitidez: Segoe UI nativa, GDI em pixels físicos, mínimo 11 px, percentuais 13 px semibold; PerMonitorV2 no manifesto.
- Engrenagem vetorial de oito dentes e foco por borda, sem pontilhado no botão.
- Sensores, comandos, layout e políticas térmicas inalterados. Validação física/visual e troca de DPI pendentes.

## 3.7.38 — Refinamento Clean Fluent Light

- Segmentos arredondados, contraste branco no estado ativo inclusive bloqueado, switches 36×20 e ícones 36×36, rótulos sem corte.
- Medidores com pontas redondas, trilho de uso 56×96, legenda externa com pontos, preenchimento em degradê e rede em linha única.
- Fontes estáticas incorporadas ao binário, derivadas de Red Hat Display, Instrument Sans e Red Hat Mono (OFL 1.1), sem instalação no Windows.
- Sem mudar sensores, comandos, gates ou política térmica. Validação visual e física permanece supervisionada.

## 3.7.37 — Clean Fluent Light (Stitch)

- Dashboard sem navegação lateral; comando superior, CPU/GPU simétricos, medidores verticais e circulares, curvas de 60 s, RAM, rede e bateria.
- Tema claro Fluent, seleção de aparência em Configurações e preservação das preferências existentes; fontes específicas quando instaladas, equivalentes nativos caso contrário.
- Configurações reorganizadas com telemetria real, informações do dispositivo, preferências anteriores e comportamento de fechamento configurável (bandeja por padrão).
- Escalas e lacunas explícitas, distinção da GPU Intel e da temperatura da GPU dedicada; política térmica, gates, WMI de controle e watchdog preservados.
- Validação visual, DPI e hardware em equipamento real pendentes.

## 3.7.36 — Canais e manutenção

### Alterado

- Atualização isolada por canal, interface em classes parciais e validação unificada. Sem alteração intencional da política térmica.

## 3.7.35 — organização de contexto e fontes

- Separação mecânica das classes C# por área, sem mudanças intencionais de comportamento.
- Instruções e mapa de contexto compactos, exclusões de arquivos gerados, gates silenciosos e CI independente de versão.
- Reconciliação da documentação de develop com a candidata 3.7.34. Validação Windows e física não presumidas.

## 3.7.34 — dashboard Modelo 1
- Menu vertical com ícones e textos, navegação por áreas e destaque da seção ativa.
- Dashboard: monitoramento geral, temperaturas e ventoinhas lado a lado, bateria e coleta; teclado em Configurações > Interface com estado confirmado e mesmos controles de firmware.
- Mantém histórico, temas, preferências, política térmica e coleta da 3.7.33; layout visual e teste físico supervisionado ainda necessários.

## 3.7.33 — candidata térmica e telemetria do processo

- Compensação monotônica de coleta sem rajada de recuperação. Cadência adaptativa experimental 250/500 ms somente com Auto confirmado, D3 qualificado, amostra nova e coleta <=180 ms; janela de até 3 s e intervalo mínimo de 30 s entre rajadas. Retorna ao nominal na perda de elegibilidade.
- Observação ESIF read-only durante espera de confirmação de Máximo, mantendo ambas as verificações; log de limite temporal das rampas, histerese conservadora após rebote. Limiares de emergência e comandos preservados.
- NVML: espera de 5 s após falha na abertura, fallback existente, sem manter sessão em D3. Diagnóstico D3 qualificado, transitório e D0 ausente separado; formato SAMPLE v5 preservado.
- Modelos preditivos em sombra: combinação ponderada por erro, comparação logística com limiar causal, rótulos positivos observados antes de intervenção, ablação pareada com/sem sensor auxiliar e neutralização da variável Ridge. Sensor interno mantido; não autoriza novos comandos.
- APP_RESOURCE a cada minuto e no encerramento: CPU própria, ciclos, memória privada/residente/pico/heap; energia física indisponível explicitada. Estimativa CPU opcional com coeficiente medido em W/core; ferramenta de resumo offline. Não atribui consumo de WMI/driver ao processo.
- Referência 9477e75 (3.7.32), log 21/12: 6840 amostras, 3 picos ESIF 95 C em 2 episódios, cadência média 1133 ms, D3 99,21%. Validação física, latência DPC/áudio, energia e comparação térmica pendentes; candidata supervisionada.

## 3.7.32 — correção de alternância GPU

- D3 permite leitura Intel independentemente da qualificação térmica; resultados assíncronos aceitos enquanto Intel selecionada; ausência de leitura explicitada. Segurança térmica inalterada.

# NitroSense Lite

## 3.7.31 — GPU integrada no painel

- Exibe Intel quando NVIDIA está comprovadamente ociosa ou D3 qualificada; identifica adaptador por LUID e fabricante, agrega motores WDDM sem misturar históricos. Não altera telemetria térmica. Validação física pendente.

## 3.7.30 — distribuição do monitoramento

- CPU/GPU 30% cada, RAM 15%, rede 25%. RAM em linhas verticais para preservar valores e barra. Sem alteração de coleta ou controle. Validação visual física pendente.

## 3.7.29 — encerramento seguro

- Remove confirmação de saída normal e confirma Auto Acer antes de encerrar; falha mantém aplicativo aberto e preserva recuperação de Custom. Minimização não encerra. Encerramento forçado não garante restauração; validação física pendente.

## 3.7.28 — escala dos gráficos de utilização

- Grade horizontal fixa de 0 a 100% em passos de 25% nos gráficos CPU/GPU, com rótulos adaptados à altura. Preserva histórico, estados indisponíveis e coleta. Validação visual pendente.

## 3.7.27 — largura compacta

- Reduz largura nominal para 1050 unidades lógicas, mantendo altura 710 e proporções. Validação visual física pendente.

## 3.7.26 — largura do painel

- Reduz largura nominal de 1160 para 1100 unidades lógicas (5,17%), mantém altura 710, proporções, DPI e ajuste à área útil. Sem alterações de coleta ou controle. Validação visual física pendente.

## 3.7.25 — ajuste visual

- Amplia os cartões centrais e exibe °C junto aos valores atuais e extremos de temperatura. Sem alteração térmica. Validação física pendente.

## 3.7.24 — correção visual

- Aumenta altura dos modos de ventilação, reduz margens acumuladas e redistribui altura dos painéis. Seletores de coleta com texto explícito e contraste por tema. Sem mudanças na política térmica. Validação visual física pendente.

## 3.7.23 — candidata de interface e telemetria

- Painel horizontal de CPU/GPU/RAM/rede, temperaturas e respectivas ventoinhas em pares; bateria em medidor semicircular, controles inferiores e temas mantidos. Sensor auxiliar removido somente da interface; APTC, máscara, histórico e coleta internos preservados.
- CPU e GPU reutilizam amostras existentes (GPU NVML até 12 s, sem despertar e sem consultas novas). RAM por GlobalMemoryStatusEx; rede por rota preferencial IPv4 com fallback IPv6 e contadores de uma interface (inclui tráfego local). Sem testes de velocidade. Dados ausentes não equivalem a zero.
- Histórico visual de 60 s limitado; RAM/rede fora da thread UI, sem aguardar decisão térmica e suspensos com painel oculto. Testes sintéticos C# adicionados. Build e validação física/visual Windows pendentes até evidência. Candidata isolada, não promover automaticamente.


## 3.7.22 — candidata experimental: diagnóstico e qualidade estatística

- P0: RPM zero classificado por comunicação, frescor, calor/carga e possibilidade de parada OEM; eventos por transição. Não confirma parada física nem altera comandos.
- P1: fechamento de sessão NVML supervisionado por prazo absoluto e ociosidade, sem ampliar elegibilidade; cadência compensada calculada em sombra e instrumentada; motivos de inelegibilidade agregados.
- P1: ensemble exige 20 janelas comuns por regime/horizonte antes de ponderar; métricas de risco adicionais (AP aproximada em 100 bins, ECE, precisão, sensibilidade, F1), sem atuação.
- P2: Brier com nove casas, ausência GPU e contexto WMI por transições, amostras v5 com máscara diferencial e âncoras completas por segmento/a cada 60 amostras; parser compatível com versões anteriores. Resumos APTC a cada 300 s, manual/fim preservados; ausência esperada D3 sem repetição periódica de texto (máscara preservada).
- P3: testes puros de motivos, cadência e delta incluídos. Compilação Windows, replay real, desempenho e testes físicos pendentes. Não promover ao canal permanente nem habilitar nova frequência/controle sem gates.


## 3.7.21 — seleção automática da coleta
- Remove categoria Coleta experimental e três opções manuais. Preferências antigas são ignoradas, demais campos preservados. Sem nova configuração.
- Comparação automática em sessão: serial convencional (0), reuso curto NVML (1), Intel/GPU separados (2). Blocos de quatro leituras novas, 12 por estratégia, ordem rotativa, somente Inteligente em Auto nativo, AC, D0 NVML independente, temperaturas ESIF <75 / GPU <65, carga CPU <60%, carga GPU >=30% ou potência >=25W; amostras frescas. Não cria carga, não aumenta frequência nem escreve hardware para teste. A coleta completa permanece pré-requisito da decisão térmica. Fora dos critérios, serial.
- Escolhe alternativa somente com redução de pelo menos 15% e 10 ms na mediana da coleta térmica, p90 de lote no máximo baseline +25 ms e p90 de idade no máximo baseline +0,15 s; rejeita falha, lote >=1500 ms ou idade >=1,5 s. Não combina alternativas sem evidência. Escolha por sessão, sem persistir opção manual. ACQ_SAMPLE e ACQ_AUTO registram dados/decisão e rejeições. Reuso encerrado ao perder condições, D0, falha ou prazo idle. Mantém limite de duração já existente; não afirma que reuso melhora suspensão ou DPC sem medição.
- Remove leitura ESIF extra entre confirmações: não participa de controle, pode bloquear por segundos, benefício não justifica risco. Preserva 800/1800 ms e os dois readbacks; nenhuma sondagem extra nessa janela. Proteções, watchdog, Auto nativo, login, Drive e formato v4 preservados.
- Testes puros adicionados para escolha, dados inválidos, cache, rejeição, p90, D3 e limiares. Build Windows e medição real (incluindo áudio, energia e qualidade) pendentes. Não publicar binário não validado.

## 3.7.20 — prioridades da análise v3.7.19
Baseline: 397 amostras únicas, 396 Inteligente, zero paradas nesta sessão; 8 de 9 coletas lentas dominadas pela GPU. Detector memória 5s/80 C: 16 TP, 33 FP, 17 FN, 296 TN no replay exploratório (362 janelas); sem evidência para comando ativo.

| Prioridade | Recomendação | Implementação e limite |
|---|---|---|
| P0 | 12 recuperação | testes puros de duplicação, lacuna, modo divergente, leitura inválida, cancelamento, limite |
| P1 | 1 NVML | reutilização opt-in em D0, vida <=5s por sessão, idle ~2,6s, fechamento em erro/transição/saída; verificar repouso no Acer |
| P1 | 2 instrumentação | tempos individuais lentos e agregados NVML por etapa; não atribuir todo o tempo GPU à NVML |
| P1 | 4 coleta separada | Intel/GPU em tarefas distintas apenas no teste opt-in; decisão aguarda lote completo; sem controle paralelo |
| P1 | 14 idade | timestamp de conclusão térmica NVML antes de util/potência/shutdown, idade das leituras e diagnósticos lentos |
| P1 | 5 WMI | 7 casas decimais, tolerância -250ms somente inventário, previsão 0–2s, duração de suspensão, snapshot independente informa/reacelera reconstrução WMI limitada; nunca autoriza sozinho |
| P1 | 3 memória térmica | máximos 3/5/10/20s, desvio, amostras >=85, extremos de subida/queda, tempo desde pico; regra memória 5s/80 |
| P1 | 13 comparação | cinco detectores em mesmas janelas 5s, positivos observados e negativos completos; censura em lacuna/intervenção; antecedência por latência à emissão |
| P2 | 6 ensemble | quatro regimes, três horizontes, EWMA erros, correção GPU limitada |
| P2 | 7 persistência | parâmetros versionados e validados por forma/faixa, mínimo 20 janelas/regime-horizonte e 50 para classificador; limpeza integrada |
| P2 | 8 recalibração | regressão logística causal sem pesos de classe, L2 leve, duas fronteiras, Brier contra taxa causal |
| P2 | 9 CPU | descoberta manual e exportação CSV de contadores escolhidos, frequência reportada e carga por núcleo lógico; watts e frequência efetiva não confirmados |
| P2 | 10 dinâmica | resposta inicial +300 RPM, 5000 RPM, aproximação 7000/6700 RPM, rampa observada ou indisponível; não altera controle |
| P3 | 11 log | APTC_SHADOW instantâneo sem estatísticas repetidas; APTC_SUMMARY cada minuto, exportação manual e fim do Inteligente; v4 amostras intactas |

Novas opções em Configurações > Coleta experimental, desativadas por padrão; confirmar separadamente. Não alterar limites emergenciais ou watchdog, login, Drive, modo ativo ou frequência de controle. Modelos em sombra; não há evidência de validação física ou compilação Windows nesta sessão. Medir ganho líquido dos logs após execução real. Dados de CPU externos ainda precisam ser identificados e validados antes da integração. Canal fix/diagnostico-gpu.

## 3.7.19 — robustez e diagnóstico
- Recuperação de watchdog apenas após falha de comunicação em modo nativo (sem escrita/Custom): 3 leituras distintas, recentes, com GPU independente ou D3 qualificado, mesmo modo e hardware; prazo 120 s, até 3 incidentes automáticos e até 3 reconfirmações por incidente, cancelamento manual. Limites 8/20 s e regras emergenciais preservados. SMART_AVAIL mede tempo ativo/indisponibilidade de comunicação e contagens (não representa disponibilidade em toda a sessão quando não solicitado).
- POLL_STAGE identifica latências >=250 ms por etapa Acer, ESIF e GPU, sem consulta extra. Opção de teste em Experimentos permite leitura ESIF serial no intervalo da segunda confirmação nativa (desativada por padrão); ambos readbacks e tempo mínimo preservados. Não é supervisão ativa independente, não introduz acesso concorrente; validar tempo/DPC/áudio.
- WMI usa relógio monotônico ancorado ao UTC da semente, registra age/wall/skew de falha, reconciliação conservadora e snapshot alternativo Process.GetProcesses em sombra (somente contagens/estabilidade, não autoriza intervenções). Limites de validade 10/2s mantidos.
- Ensemble por horizonte com EWMA de MAE em janelas comuns completas, resíduo GPU limitado, e classificador logístico causal multivariável 5s em sombra. Reutiliza NVML recente (<=12s, D0 independente), sem novas consultas; invalida cache quando perde fonte. Métricas de risco separam positivos observados e negativos completos. HYST_SHADOW registra retorno/reincidência e proposta de espera até 8s; não atrasa retorno real. Patamar RPM por temperatura, carga e D0/D3 (bins de sessão), prior global persistente mantido.
- Script de diagnóstico CPU read-only lista contadores e amostra ProcessorInformation por núcleo lógico, frequência reportada e desempenho; opção manual de contador de potência exato. Não afirma wattagem CPU Package ou frequência efetiva sem provedor validado.
- Log v4 D;offset_ms com LOG_ORIGIN por segmento; reconstrução exata de UTC ms, compatível com v3/v2 e legado via parser atualizado. GPU_LOAD e SMART_RECOVERY compactos, eventos de segurança e atualizador preservados. Versão no nome, Drive, login, retenção e frequência mantidos.
- Build e testes Windows pendentes; não ativar previsão ou coleta paralela como controle antes de validação independente. Canal permanente fix/diagnostico-gpu.

## 3.7.18 — risco e dinâmica em sombra
- Eventos WMI com 0–10 s podem conciliar inventário na ordem de PID existente; apenas 0–2 s são candidatos de abertura; atraso bloqueia contexto por 10 s. Eventos inválidos e inconsistências continuam invalidando contexto. Recuperação limitada preservada.
- Classificador rápido (78<=ESIF<85 e subida >=5 C/s) e híbrido (rápido OU consenso APTC 5s/Ridge 10s com subida positiva e ESIF>=70) em sombra. Avaliação a cada amostra elegível Auto para 3/5 s, com censura em lacunas/intervenções; janelas sobrepostas. APTC/Ridge originais preservados.
- Inércia: regressão linear da rampa (R²>=0,9, 100–500 RPM/s), patamar após três passos estáveis <=150 RPM/s, piso observado em vez de 2500 fixo. Persiste calibração e latência de resposta ao Max em preferências; ETA descritiva, não controla firmware.
- APTC_SCHEMA define resumo compacto de métricas; amostras v3 intactas. GPU_D3_NO_TEMP distingue ausência esperada (D3 qualificado, apenas erro GPU, sem leitura), máscara de erro preservada.
- Investigar cadência 250–500 ms e potência CPU mediante testes locais read-only; nenhuma nova consulta, driver ou alteração da cadência em produção. Não alterar proteções, controle ativo, Drive ou login. Build e testes Windows pendentes.

## 3.7.17 — log compacto v3 e versão no nome

- Logs locais de produção derivam versão do assembly; logs DEV_TEST e exportações já identificam versão/commit. Cópias Drive agora se chamam NitroSenseLite_v<versão>_ultimo_A/B.txt. Após publicar nova cópia, retenção de até dois snapshots versionados gerenciados na pasta; falhas de exclusão podem exceder limite. Slots legados sem versão e demais históricos preservados.
- Amostra v3: S;utc_ms;27 campos numéricos/códigos v2 (sem repetir v2);err_mask. Timestamp Unix UTC em ms, casas decimais finais redundantes removidas (mesma precisão de até três casas). Linhas LF. LOG_SCHEMA em cada segmento; demais categorias e formato de DEV_READY/LOGIN_TASK/START_ERROR/FATAL preservados para compatibilidade do atualizador.
- Máscara de erro por amostra (bits 0–4 sensores, bit 5 Acer), descrição dos sensores com erro apenas na mudança, recuperação ou 60 s. Log detalhado continua registrando raw completo. Nenhuma redução de frequência, nenhuma alteração de segurança, coleta ou aprendizado.
- Parser tests/compact_replay.py aceita v3, v2 e legado. Testes C# puros adicionados para timestamp, números, máscara e nomes. Validação Windows pendente. Drive: escolher snapshot completo mais recente pelo CLOUD_SNAPSHOT_END, não combinar slots sobrepostos.

## 3.7.16 — configurações compactas sem rolagem

- Corrige cabeçalho cortado: título e subtítulo em linhas próprias, com altura explícita. Janela de 920 × 600 unidades lógicas, tamanho fixo para não permitir encolhimento que oculte controles.
- Remove AutoScroll da navegação e das páginas, substitui cartões altos por linhas compactas, botões ao lado das descrições e status do Drive agrupado (texto integral em tooltip).
- Divide Experimentos e Testes de hardware em páginas separadas no grupo de desenvolvimento. Testes de hardware apenas em DEV_TEST; demais ações e preferências preservadas. A página mais alta (Logs de testes) requer 356 unidades de altura nominal, diante de 364 disponíveis no layout de referência a 96 DPI.
- Sem mudanças em algoritmos, coleta, sincronização, login ou formato das preferências. Verificar visualmente em Windows nas escalas e resoluções usadas; dimensionamento em telas muito pequenas ainda não validado.

## 3.7.15 — correção CS4014 na exportação de testes
- Captura de 16/12/2026 confirma compilação, testes simulados e versão 3.7.14.0; dois avisos CS4014 (linhas 3716/3720) repetidos ao compilar aplicativo e testes. Não confirma abertura/login.
- ExportTestLogMessage separa resultado da Área de Trabalho e do Drive, solicita a cópia uma única vez, aguarda de forma assíncrona até 3 s e observa a Task quando concluída. Se exceder o prazo, informa processamento; não declara publicação na nuvem. Falha do Drive não invalida exportação local.
- Compiladores do atualizador e ABRIR_APP passam a tratar CS4014 como erro (não suprimir aviso). Nenhuma alteração térmica, de preferências ou login.
- Build/testes da 3.7.15 no Windows pendentes; verificar exportação com Drive desligado, ativo e indisponível, e ausência de CS4014. Replay histórico opcional ausente não é falha.

## 3.7.14 — separação de uso diário e desenvolvimento

- Configurações com dois grupos na navegação: USO DIÁRIO (Inicialização, Interface, Ventoinhas, Manutenção) e TESTES E DESENV. (Experimentos e testes, Logs de testes).
- Mantém aprendizado térmico de uso diário, restauração de modo, tema e login no grupo normal. Antecipação experimental, limpeza de perfis, registro manual de versão, log detalhado e sincronização Drive do projeto ficam no grupo de desenvolvimento. Nenhuma alteração nos valores atuais ou no esquema de preferências.
- Os três testes de ventoinhas saem da bandeja e ficam em Experimentos e testes, somente no build DEV_TEST. A sequência completa mantém sete passos, cancelamento e exportação; acrescentada confirmação antes de iniciar. Diálogos de teste pertencem à janela de configurações para evitar ficarem atrás dela.
- A bandeja contém apenas funções operacionais. Não altera algoritmo térmico, proteções, logs compactos, sincronização automática existente ou registro de login da atualização.
- Validação Windows pendente: grupos, rolagem, temas, confirmação/cancelamento, teste de sete passos, persistência, ausência de testes em build normal, ausência de submenu na bandeja e continuidade do monitoramento. Não executar testes de hardware automaticamente.

## 3.7.13 — janela de configurações

- Remove o submenu Preferências do menu de contexto da bandeja; mantém Abrir painel, monitoramento, estado do hardware, testes quando disponíveis, log e Sair.
- Engrenagem do painel abre janela de configurações modal, com navegação por cinco categorias, tema do aplicativo, rolagem, descrições, controles dependentes e salvamento automático. Inclui as mesmas preferências e ações existentes, além do seletor de tema já presente no painel.
- Preserva as rotinas de login, aprendizado, Google Drive, confirmações de limpeza/restauração e limites térmicos. Atualização de status do Drive apenas visual, sem nova coleta de hardware. Nenhuma mudança no esquema de preferências.
- Validar no Windows: abrir/fechar com engrenagem e Esc, navegar nas cinco categorias em tema claro/escuro e diferentes escalas, testar dependências e cancelamentos, persistência após reinício, seleção da pasta logs, login, ausência do submenu na bandeja e continuidade das medições enquanto a janela estiver aberta. Build e teste visual ainda pendentes.

## 3.7.12 — pasta de logs existente

- Destino de cópias Google Drive passa a ser a pasta existente `02-NitroSenseLite/logs`, não uma subpasta adicional. A seleção aceita também a raiz do projeto; a preferência anterior `logs/Automaticos` é migrada para `logs` sem mover ou apagar arquivos. Configuração opt-in preservada.
- Os dois slots de cópias mantêm nomes fixos. Logs históricos e a subpasta anterior não são excluídos. A regra existente `/logs/*` em .gitignore protege novos arquivos não rastreados contra inclusão normal em commits; não usar git add -f para logs.
- Pasta de leitura no conector Drive: https://drive.google.com/drive/folders/1C4u7dJsKTQBE8b2cGoK7glFRES_KsSzO . Consultar apenas filhos diretos, selecionar cópia válida mais recente (CLOUD_SNAPSHOT_END), não somar slots sobrepostos.
- Nenhuma mudança no controle térmico, intervalo, rotação local ou inicialização Windows. Testes de normalização e migração adicionados; execução Windows e sincronização real pendentes.

## 3.7.11 — cópia opcional para Google Drive

- Preferências: selecionar a pasta local sincronizada `02-NitroSenseLite/logs/Automaticos`, habilitar/desabilitar cópias, enviar agora e consultar situação. Configuração persistente, desativada por padrão até selecionar a pasta.
- A cada 5 minutos enquanto o log recebe eventos, no encerramento e ao exportar testes, copia os segmentos locais retidos em segundo plano. Dois slots `NitroSenseLite_ultimo_A.txt` e `NitroSenseLite_ultimo_B.txt` alternados, com marcador CLOUD_SNAPSHOT_END. A cópia anterior completa é preservada durante a publicação do novo slot; nenhuma exclusão de logs históricos. Falha de Drive não altera a coleta nem os comandos das ventoinhas. Encerramento aguarda no máximo 2,5 s, sem garantir sincronização remota. A função de teste usa pasta temporária local.
- Dependência: Google Drive para computador, acesso de gravação à pasta selecionada e sincronização ativa. O aplicativo não armazena credenciais nem faz chamadas à API Google. A situação mostra entrega local, não confirmação remota.
- Canal permanente fix/diagnostico-gpu, login automático da versão testada preservado. Build Windows e teste real de sincronização pendentes.

## 3.7.10 — candidata
- Preferência opcional persistente de log detalhado; compacto padrão. Compressão GZIP manual de segmentos fechados, preservando originais.
- Log compacto v2: 28 campos por amostra, estado de fonte somente quando muda, rotação 2 MiB x 5 por pasta para segmentos compactos, exportação dos segmentos da sessão ainda retidos. Logs legados preservados. Falhas de exclusão não interrompem a captura.
- Contexto: reconstrução assíncrona em 30/60/120 s e máximo três tentativas; causa categorizada sem nomes de processo. APTC independente.
- APTC: alvo exclusivamente futuro, classificação apenas ESIF inicial abaixo de 85 C, censura por intervenção; Ridge treinado em v3.7.5 (alpha=25), ajuste causal de viés por sessão e ETA de RPM em sombra. Filtro rápido auxiliar apenas para aumentar demanda CPU em Custom; redução, Auto, Máximo e emergência preservados.
- Mede latência CPU e GPU separadamente sem aumentar cadência ou concorrência WMI. Script opcional de descoberta de contadores de energia (somente leitura); potência CPU Package/RC e separação assíncrona da coleta/controle dependem de validação do provedor.
- Atualização normal registra a candidata compilada e testada para o próximo login; /validar e /voltar preservam login por padrão. Sem Git/compilação no login.
- Build e testes físicos Windows pendentes.

## 3.7.9 — candidata APTC (sombra)
- Entrega corrigida: canal permanente fix/diagnostico-gpu, validação de HEAD remoto e consistência de versão do manifesto/fonte/binário; launcher deriva nome do manifesto. Sem alterações térmicas adicionais. Validação Windows pendente.
- Base 3.7.8, commit 32005ec0: mantidos aprendizagem persistente/contextual, retorno breve e antecipação Custom existente.
- Observador contínuo independente de processos, filtro assimétrico por tempo real, tendência OLS de 5 s limitada na extrapolação, previsão amortecida dos picos em 2/5/10 s, candidatos de aceleração e retorno Auto apenas diagnósticos.
- Avaliação cronológica em Auto sem intervenção: MAE contra persistência, VP/FP/FN/VN (previsão >=80 C, pico observado >=85 C), censura por lacuna/transição/intervenção. Janelas sobrepostas; não são eventos independentes. Sem novos sensores, timers ou comandos; limites e política ativa intactos.
- Adicionados testes C# puros. Compilação Windows, validação física e eficácia pendentes; sem promoção a main. Potência CPU/RC e regressão calibrada ainda dependem de telemetria confirmada.

## 3.7.8
- Inventário inicial da sessão e eventos de início/fim de processos, contagem por executável e assinatura de contexto agrupada; perfis aprendem aquecimento e resfriamento também com aplicativos já abertos, sem varredura periódica.
- Antecipação condicionada ao histórico do contexto atual; recuperação breve com duas amostras/1 s somente se histórico confiável e contexto inalterado. Sem PWM direto, alterações de emergência ou de modo Máximo.
- Persistência compatível com registros anteriores, até 128 perfis de contexto adicionais. Testes isolados adicionados; build e consumo Windows pendentes.

## 3.7.7
- Retorno rápido ao Auto Acer após reforço Custom breve e não crítico da CPU, com queda térmica confirmada, carga baixa, GPU em D3 e confirmações de modo/RPM/percentuais. Sem redução direta de PWM nem alteração de emergência ou recuperação do Máximo.
- Testes isolados de recuperação, lacunas, rebote, GPU ativa e carga sustentada adicionados; build e validação física pendentes.

## 3.7.6
- Perfis térmicos persistentes locais: hashes de nomes, 128 perfis, oito observações, validade de 30 dias, gravações assíncronas agrupadas e opção de limpeza.
- Antecipação experimental habilitada: apenas entrada Custom já existente, reduzindo espera de reforço de 8 para 4 s com histórico mínimo 5 episódios/80%, amostra atual válida, CPU aquecendo e RPM insuficiente. Emergências e alvos preservados; nenhuma mudança para controle misto automático.
- Testes C# de persistência e confiança adicionados. Build, consumo e efeito térmico no Acer pendentes.

## 3.7.5
- Corrigida a posição do menu da engrenagem: menu visual independente, ancorado nas coordenadas de tela do botão, reutilizando as ações da bandeja.
- Engrenagem de preferências no cabeçalho, ao lado de Fechar, compartilhando o menu da bandeja e seus estados; sem duplicar ações.
- Controle preditivo em modo sombra: notificações Win32_ProcessStartTrace da sessão atual, somente Inteligente na tomada; aprendizado limitado em memória, sem comandos de ventoinha. Preferência desativável e diagnóstico sem nomes de processos.
- Testes isolados de aprendizado, previsão, carga leve, sobreposição, lacunas e preferências adicionados; compilação, consumo e validação Windows pendentes.

## 3.7.4
- Texto da versão alinhado à direita, abaixo do botão Fechar.
- Removido o botão Minimizar. Fechar e Alt+F4 ocultam o painel sem diálogo; Sair na bandeja mantém o encerramento supervisionado.
- Versão reposicionada abaixo dos botões Minimizar e Fechar, sem alterar suas ações.
- Corrigida rejeição do prefixo estendido E0 da tecla NitroSense (0x75). Mantidos os demais filtros, preferências e fluxo de abertura.
- Adicionados testes de toque, repetição e soltura estendidos e diagnóstico restrito à tecla candidata. Build e confirmação no Acer pendentes.

## 3.7.3
- Abertura do painel pela tecla dedicada NitroSense (Raw Input, identificação experimental 0x75), com opção de desativar em Preferências. Sem interferência nos comandos térmicos ou serviços OEM.
- Testes de identificação, repetição e migração de preferências adicionados; compilação e teste físico pendentes.

## 3.7.2
- Revisão de manutenção sem alteração de contratos: índices do histórico reaproveitados, fechamento de segmentos dos gráficos centralizado, expressão de log SAMPLE organizada e regex do replay reutilizada. Acrescentado teste de caracterização do histórico; build e testes C# pendentes.
- Agrupadas as três opções de testes de ventoinhas no submenu Testes da bandeja (somente DEV_TEST), preservando os comandos existentes e o tema claro/escuro.
- Consolidados os testes de ventoinhas em sete passos com progresso e exportação do log para a Área de Trabalho.
- O teste pode repetir uma fase em Auto uma vez quando a GPU precisa reconfirmar D3. Somente fases Auto completas entram na comparação.
- O reforço exclusivo de CPU permanece supervisionado. Limiares térmicos preservados.

## 3.7.0 — candidata
- Preferências locais com backup, migração de tema e restauração condicionada.
- Login do usuário sem atraso programado, com versão escolhida na bandeja ou por /instalar.
- As revisões de teste continuam separadas da versão de login.

## Manutenção do repositório
- Removidos os arquivos de importação inicial, instruções duplicadas e marcadores de pastas. Código e testes preservados.

## 3.6.1 — candidata, 14/12/2026
- Corrigido o rótulo de cache da GPU sem amostra válida. Preservados sensores, controles, gráficos e intervalos.
- Incluídos replay Python do log histórico e validação isolada para Windows. Build e validação física pendentes.

## Ferramentas de desenvolvimento da candidata 3.6.1
- Acrescentados atalho, atualização por avanço direto, teste antes da troca, logs por commit e retorno ao build anterior.
- Corrigidos o título e a mensagem de erro que ainda exibiam 3.5. Sem mudança na política de ventilação.

3.7.1 — login direto verificado, revisão de entradas duplicadas e nova tentativa de restauração do Inteligente após leituras indisponíveis.

## Notas técnicas históricas
- Registrado o protocolo de análise incremental e testes direcionados. Criadas referências concisas de arquitetura e estado do projeto.

- Em Auto nativo, aplicada a janela de 3 s também a picos ESIF de 90–94 °C. Mantidos os gatilhos críticos e a resposta antecipada em Custom.

Amostra compacta inclui código da fonte GPU; estados SMART_IDLE são registrados em transição, pico >=85 C ou heartbeat de 60 s. Filtros são deriváveis das amostras brutas; decisões e recuperação continuam detalhadas. FAN_MOTION mede resposta observada ao Máximo e rampa de retorno ao Auto, atualiza suavemente ETA de sessão apenas após rampas válidas; não autoriza comandos. Comparação Ridge/Auto usa também MAE da mesma subamostra.

Complemento 3.7.18: métricas de risco incluem antecedência média e quantidade de alertas com antecedência >= latência observada ao Max, por horizonte. Sugestão de cadência e contadores são apenas diagnósticos. Replay do log 3.7.17: 282 pares Auto válidos; 258 sugerem 1000 ms, 12 sugerem 500 ms e 12 sugerem 250 ms; estimativa de 17,02% mais consultas e ~13,94 ms de tempo de leitura CPU por segundo, NÃO medição de overhead/DPC. tests/thermal_replay.py reproduz estudo offline (Python >=3.8); tests/Descobrir-PotenciaCPU.ps1 -Amostras é manual, não executado neste ambiente; não infere watts. Validar em hardware antes de ativar coleta mais rápida. APTC_SCHEMA descreve os campos adicionais; risco usa apenas observações futuras e janelas censuradas quando incompletas.

Complemento 3.7.19: os 12 patamares contextuais são persistidos com a calibração global, validados por limites/contagem no carregamento; a previsão WMI de abertura também fica indisponível durante contexto inválido/quarentena. Score logístico é experimental, não probabilidade calibrada (treino com peso de classe). Simulação de codificação v4 sobre snapshot v3.7.18 A da sessão 14:13–14:18 de 16/12: 266/266 timestamps reconstruídos exatamente, 42.962 -> 41.014 bytes (-4,53%) antes dos novos eventos/cabeçalhos diagnósticos; não garante redução líquida. Usar iter_samples do compact_replay.py para v4, respeitar LOG_ORIGIN por segmento; não somar slots sobrepostos. O modo experimental ESIF durante confirmação deve ser ativado manualmente em Configurações > Experimentos para validação; não é coleta ativa paralela. A fonte real de potência CPU permanece sem confirmação. Nenhum teste físico ou compilação Windows foi realizado neste ambiente.

[Registro integral anterior à consolidação](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/CHANGELOG.md)
