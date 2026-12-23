# Fluxo de entrega e distribuição

Complementa [AGENTS.md](../AGENTS.md) e [VALIDACAO.md](VALIDACAO.md). Não substitui autorizações ou evidências de execução.

O atualizador usa o repositório `angelobsb/PCSense`. Antes da distribuição, valide no Windows a compilação, os testes, a inicialização, o login e o retorno com as bibliotecas de sensores. Os canais abaixo descrevem a configuração do script. Confira se a branch escolhida existe no repositório.

## Selecionar o canal

| Canal | Referência | Condição |
|---|---|---|
| Desenvolvimento | `develop` | Padrão do atualizador |
| Produção | `main` | Promoção autorizada e validações concluídas |
| Experimental | `experiment/vX.Y.Z-descricao` | Escolha explícita da referência autorizada |

A branch do checkout local não define a candidata. Preserve `fix/diagnostico-gpu` sem forçar alterações.

O comando `ATUALIZAR_E_TESTAR.cmd` usa `develop` e busca o commit mais recente desse canal a cada execução. Para validar `main`, use `powershell -NoProfile -File dev/Testar.ps1 -Canal main -Validar`. O modo `/voltar` usa o build anterior gerenciado, se houver um com bibliotecas e hashes registrados. O login executa a versão registrada, sem buscar novos commits.

## Integração
1. Identifique a base e os canais existentes no repositório, registre o SHA e os critérios de aceitação. Use uma branch de trabalho para as alterações.
2. Implemente, revise diff, execute verificações aplicáveis e documente evidências. Integre apenas após revisão; mantenha main preservada até autorização explícita.
3. [CI do projeto](../.github/workflows/ci.yml): runner Windows, build C# com compilador e referências compatíveis com o launcher, sem iniciar aplicativo, testes puros sem hardware, falha obrigatória em erro e retenção de evidências. Use permissões mínimas, versões fixadas de ações e nenhum segredo em logs. Os checks devem concluir com sucesso antes da integração; não presuma proteção de branch configurada.

## Versões e pacotes
- Alterações documentais isoladas: commit e verificação, sem incrementar a versão do aplicativo.
- Entrega de software: selecione versão coerente com impacto e histórico; sincronize assembly, manifesto, launcher, UI, log, nome do pacote e changelog. Não reutilize tags já publicadas.
- Gere ZIP completo a partir de commit identificado, com fonte, manifesto, ícone, launcher, instruções e binário quando previsto. Exclua logs brutos, segredos, caches e dados pessoais. Confira inventário, extração e SHA-256 (PowerShell: Get-FileHash -Algorithm SHA256).
- Registre testes efetivamente executados, limitações e commit/tag. Não confunda ZIP existente com pacote validado.

## Publicação e rollback
- Com autorização aplicável, publique em GitHub Releases privado. Candidato experimental deve ser pré-release, explicitamente identificado; não distribua candidato com risco crítico conhecido. Estável exige validações aplicáveis, inclusive térmicas quando exigidas.
- Verifique tag, commit, nome, tamanho, hash e possibilidade de download. Preserve versões anteriores e instruções de retorno à versão aprovada. Não apague tags ou releases nem reescreva histórico.
- Se publicação ou validação estiver bloqueada, informe exatamente o impedimento; não promova nem alegue entrega. Não use armazenamento externo não autorizado.

## Conferir a entrega

- [ ] Candidata autorizada: após build/testes aprovados e sem bloqueio crítico, publique no canal experimental explícito (experiment/vX.Y.Z-descricao), manifesto e commit verificados. Preserve fix/diagnostico-gpu e não o force.
- [ ] Sincronize manifesto, AssemblyVersion, changelog, binário e pacote. Verifique SHA-256, tag e download; releases anteriores permanecem. Não promover estável sem validação física exigida.
- [ ] /validar não inicia/instala; /voltar preserva login salvo autorização. Atualização normal registra candidata aprovada no próximo login; verifique LOGIN_TASK e pasta protegida.
- [ ] Compare o SHA anunciado com a referência remota. Separe validação, integração, publicação e instalação no relatório.

## Verificação de documentação
Para alteração somente Markdown, confira caminhos relativos, âncoras e comandos contra a árvore/código no commit-base; procure referências a arquivos removidos e revise `git diff --check` e `git diff --name-status` (ou compare árvores/commits pela API GitHub). Não altere arquivos executáveis, versão, manifesto, tags ou releases. Preserve histórico; não transforme revisão de texto em certificação de build.

## Referências
- https://agents.md/
- https://openai.com/index/harness-engineering/
- https://platform.claude.com/docs/en/agents-and-tools/agent-skills/overview
- https://docs.github.com/en/copilot/concepts/prompting-and-context/custom-instructions
- https://csrc.nist.gov/pubs/sp/800/218/final
- https://docs.github.com/en/actions
- https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases
- https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches
- https://semver.org/
