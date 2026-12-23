# Validar o PC Sense

## Preparar o ambiente

Antes de modificar: registrar `git status`, commit, versão, modelo, BIOS, ambiente e resultado do build original. Conferir launcher, manifesto e dependências. Não executar launcher automaticamente: pode compilar e abrir o aplicativo com acesso a hardware.

## Validar sem acionar o hardware

1. Execute `powershell -NoProfile -File scripts/Validate-AI.ps1 -All` na raiz.
2. Confirme inventário, fontes compiladas, manifesto, sintaxe, testes C# e Python, recursos, atualizador e DEV_TEST. Investigue avisos com `-Detailed`.
3. Verifique em cópia isolada se a mudança da referência durante a operação interrompe a atualização. Teste o canal padrão com experimento de versão superior disponível.
4. Confira o SHA e a versão do manifesto. O atualizador usa o repositório PCSense e `develop` por padrão. Seu fluxo completo no Windows ainda precisa ser validado. Consulte o [estado atual](../PROJECT_STATE.md).

## Registrar resultados por ensaio

Copie a matriz para o relatório do SHA avaliado. Pendente é o estado inicial do ensaio, não o resultado da CI da versão atual.

| Teste | Critério | Estado inicial |
|---|---|---|
| Build Windows | Compilar sem erros no compilador usado pelo projeto | Pendente |
| Política térmica pura | Testes de picos, calor sustentado, sensores ausentes, recuperação e transições de estado | Pendente |
| Controle físico | Auto, Máximo e Inteligente; RPM real, confirmação de escrita, proteção e recuperação | Pendente, requer supervisão |
| Sensores | Comparação temporal com fonte confiável; zero real distinto de erro | Pendente |
| Bateria/teclado | Limite 80%, carga efetiva, potência, temporizador e estado confirmado | Pendente |
| Áudio | Comparar reprodução antes/depois, observar DPC/ISR se necessário | Pendente |
| Interface | Tema claro/escuro/automático; janela, gráficos e minimização sem cortes indevidos | Pendente |
| Recursos | CPU/RAM/GPU, coleta e consumo em condições equivalentes | Pendente |

Registre entradas, resultados antes/depois, método, data, falhas preexistentes e variação percentual quando medida. Testes físicos devem ser aprovados e conduzidos em condições seguras; não desligue proteções do fabricante. Não promova releases com falhas críticas ou testes térmicos pendentes.

## Ensaios supervisionados

- Registre autorização, BIOS, carga, duração e condições de energia. Compare com Auto Acer sob condições equivalentes.
- Verifique perda de sensor e recuperação primeiro em simulação. Nunca desabilite proteções para produzir uma falha.
- Observe RPM, temperatura, resposta ao comando, áudio, consumo e latência. Interrompa se houver risco ou perda de controle.
- Confira temas, DPI, bandeja, minimização, teclado, bateria e retorno ao painel. Verifique login somente no escopo autorizado.

## Analisar logs

- Analise logs por resumo estatístico, esquema, versão, eventos e recorte temporal. Dados brutos locais/Drive somente quando autorizados. Não cole logs completos no chat.
- Para logs Drive, consulte apenas filhos diretos de https://drive.google.com/drive/folders/1C4u7dJsKTQBE8b2cGoK7glFRES_KsSzO; escolha snapshot completo mais recente por CLOUD_SNAPSHOT_END, confira START e não some slots sobrepostos.
- Preserve versões e logs legados; não confunda gravação local com sincronização remota.

Informe período, total válido, lacunas, unidade, referência e método. Diferencie medições de estimativas e simulações. Não apresente uma previsão como leitura física.

## Decidir e registrar

Identifique cada ensaio como aprovado, reprovado, pendente ou inconclusivo. Registre desvio, evidência e ação necessária. Compare o resultado ao critério definido antes do ensaio. Consulte [o estado da candidata](../PROJECT_STATE.md) antes de afirmar disponibilidade.

## Relatórios históricos

Os links abaixo preservam os métodos e resultados originais, inclusive comandos antigos. Confirme a aplicabilidade antes de reutilizá-los.

- [Candidata 3.6.1 — 14/12/2026](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L18)
- [Ciclo local de testes](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L25)
- [3.7.0 — candidata](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L29)
- [Revisão de manutenção — base 38afac0 (3.7.2)](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L39)
- [3.7.3 — tecla NitroSense](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L46)
- [3.7.5 — predição passiva](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L50)
- [3.7.6 — memória e antecipação experimental](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L56)
- [3.7.7 — recuperação breve](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L62)
- [3.7.8 — contexto de uso](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L66)
- [APTC 3.7.9 (candidata)](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L70)
- [Verificação do canal de entrega](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L75)
- [Validação 3.7.10](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L81)
- [3.7.11 — cópia opcional para Google Drive](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L87)
- [3.7.12 — pasta de logs existente](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L94)
- [3.7.13 — janela de configurações](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L101)
- [3.7.14 — separação de uso diário e desenvolvimento](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L108)
- [3.7.15 — correção CS4014 na exportação de testes](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L116)
- [3.7.16 — configurações compactas sem rolagem](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L122)
- [3.7.17 — log compacto v3 e versão no nome](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L129)
- [3.7.18 — risco e dinâmica em sombra](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L136)
- [3.7.19 — robustez e diagnóstico](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L145)
- [3.7.20 — prioridades da análise v3.7.19](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L156)
- [3.7.21 — seleção automática da coleta](https://github.com/angelobsb/NitroSenseLite/blob/89e78e0009e3ae806e993e01b96fba41a2c7aa55/docs/VALIDACAO.md#L178)
