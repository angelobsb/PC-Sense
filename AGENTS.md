# PC Sense — instruções para agentes

## Preparar a alteração

- Confira as referências disponíveis no GitHub e o AGENTS.md da base aplicável. Fixe o SHA. Confira `git status --short --branch`, `git fetch origin` e `git log -1 --oneline`. Preserve trabalho local, histórico e main.
- Confirme manifesto, base e candidata no [estado](PROJECT_STATE.md). Nome de branch ou ZIP não comprova entrega.
- Alvo de monitoramento: diferentes computadores com Windows 11 x64, WinForms, C# 5 e .NET Framework 4.7.2. Disponibilidade de sensores depende do equipamento. Comandos Acer exigem validação específica do modelo e firmware. Não imponha novas dependências externas.

| Tarefa | Consulta obrigatória |
|---|---|
| Localizar código | [Arquitetura](ARCHITECTURE.md) |
| Hardware e sensores | [Segurança](SECURITY.md) e [base técnica](docs/BASE_CONHECIMENTO.md) |
| Logs e ensaios | [Validação](docs/VALIDACAO.md) |
| Integrar ou distribuir | [Entrega](docs/ENTREGA.md) |
| Investigar uma versão | Apenas a seção pertinente do [histórico](CHANGELOG.md) |

## Eficiência de contexto
- Comece pelo diff e pela busca de símbolo (rg -n); abra intervalos de linhas, não arquivos inteiros. Use git ls-files e prefira buscas restritas a src/tests/scripts.
- Reaproveite resultado verificável no mesmo SHA; revalide após mudança de base. Não releia histórico, binário, logs antigos, caches ou docs completas sem necessidade.
- Use `.gitignore` e `.cursorindexingignore` conforme suporte; não são controle de acesso. Não invente suporte a .codexignore.

- Use comandos agrupados, saída compacta e diffs direcionados. Evite ferramentas repetidas, agentes paralelos e novas tentativas sem hipótese.
- Respeite modelo e configuração de inteligência selecionados pelo usuário; decomponha internamente a tarefa, sem exigir troca desnecessária.
- Planeje conforme risco: P0 segurança/integridade; P1 regressão/função/entrega; P2 desempenho/UX; P3 manutenção. Execute todo escopo autorizado e prossiga no que for viável.

## Validar no Windows

Na raiz, execute `powershell -NoProfile -File scripts/Validate-AI.ps1 -All`.

| Opção | Uso |
|---|---|
| `-Lint` | Verificar regras e documentação |
| `-Build` | Compilar |
| `-Test` | Executar testes |
| `-All` | Validação completa antes de integrar |
| `-Detailed` | Acrescentar diagnóstico ao modo escolhido |

Não execute `src/ABRIR_APP.cmd` como teste. O comando abre o aplicativo.

- Preserve avisos e códigos de saída; nunca suprimir CS4014, falhas ou gates. Testes puros não equivalem a teste físico. Sem suíte disponível, não invente resultados.
- Revise git diff --check, versão, inventário de fontes, documentação e dependências. Aguarde CI terminal, corrija regressões e repita os gates; reportar bloqueios comprovados.
- Cada commit de alteração em `develop`, inclusive documentação, incrementa o patch da versão. Execute `powershell -NoProfile -File scripts/Incrementar-Versao.ps1 -Descricao "resumo da alteração"` antes de validar e commitar. Não certifique build sem execução.

## Código e segurança
- Preserve contratos, design, temas, DPI, preferências, migrações, desempenho, login e compatibilidade. C# 5; KISS, teste determinístico, cancelamento, descarte e exceções tratadas.
- Não ignore Tasks; aguarde ou encaminhe a supervisor explícito. Mantenha /warnaserror:4014.
- Não instale drivers, altere BIOS/EC/WMI/serviços OEM ou proteções sem autorização e validação específica. Confirme hardware/BIOS. Teste físico somente autorizado e supervisionado.

- Use Auto Acer como referência. Nunca force o desligamento das ventoinhas nem reduza proteção com dados inválidos.
- Não permita que previsões contornem emergência, watchdog, confirmação de escrita ou retorno seguro ao Auto.

- ESIF não é CPU Package confirmado; GPU D0, D3, indisponível e zero real são distintos. Preserve origens, idade de amostras, logs LOG_SCHEMA, eventos críticos e histórico gráfico.
- Serialize hardware; preserve latência de áudio, suspensão GPU e UI responsiva. Simulações ficam em testes rotulados; modelos sombra não comandam hardware.
- Proteja credenciais, caminhos pessoais, logs brutos e código privado. Não acrescente dependências/privilégios sem benefício comprovado.

- Preserve versões e logs legados; não confunda gravação local com sincronização remota.

## Entrega e continuidade
- Faça as alterações diretamente em `develop`, com commits pequenos e rastreáveis, e envie cada alteração ao GitHub após as verificações disponíveis. Preserve trabalho existente e, se houver divergência, reconcilie os históricos sem reescrevê-los. Não altere `main` sem autorização.
- Confira o resultado da CI em `develop` e relate falhas ou verificações não executadas. A publicação em `develop` não comprova validação física nem aprovação para produção. Consulte docs/ENTREGA.md.

- Registre evidências, limitações e pendências atuais em PROJECT_STATE.md; histórico no Git e CHANGELOG.md. Não sobrescreva Base de Conhecimento Mestre.
- Sugira regras novas/obsoletas do AGENTS.md e altere quando autorizado. Conclua com escopo, testes reais, versão/SHA, links e bloqueios.

## Antes de concluir

- [ ] Revise o diff e confirme o SHA validado.
- [ ] Registre testes, falhas e limitações. Diferencie CI de teste físico.
- [ ] Informe versão, branch, commit e links em português. Confirme a integração antes de anunciá-la.
