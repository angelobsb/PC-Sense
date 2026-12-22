# NitroSense Lite

Monitore temperaturas, ventoinhas, bateria e uso de recursos no Acer Nitro ANV15-52 com Windows 11 x64. Confira a [versão e as validações pendentes](PROJECT_STATE.md).

## Primeiro uso

1. Confirme o modelo do notebook e leia as [proteções térmicas](SECURITY.md).
2. Atualize o código do atualizador em uma cópia limpa de `develop`, `main` ou `fix/diagnostico-gpu`.
3. Execute `ATUALIZAR_E_TESTAR.cmd /validar` para testar sem abrir ou instalar.
4. Para usar a candidata de desenvolvimento, execute `ATUALIZAR_E_TESTAR.cmd`. A execução normal também registra a candidata para o próximo login.

Use Auto Acer como referência. Inteligente aplica a política de controle do aplicativo. Máximo solicita a ventilação máxima. Testes físicos exigem autorização e supervisão.

## Atualizar ou voltar

| Objetivo | Comando |
|---|---|
| Validar produção | `powershell -File dev/Testar.ps1 -Canal main -Validar` |
| Conferir experimento autorizado | Informe a branch exata em `-Canal` e use `-Validar` |
| Voltar à versão confirmada | `ATUALIZAR_E_TESTAR.cmd /voltar` |
| Configurar login autorizado | `ATUALIZAR_E_TESTAR.cmd /instalar` |

O canal padrão é `develop`. Uma versão experimental maior não muda essa escolha. Se a referência divergir, confira o canal e repita a validação antes de abrir.

## Desenvolvimento

Requer Git, Python 3, Windows PowerShell e compilador C# do .NET Framework. Siga [AGENTS.md](AGENTS.md). O lançador local `src/ABRIR_APP.cmd` compila e abre o aplicativo.

## Documentação

- [Arquitetura](ARCHITECTURE.md), [estado](PROJECT_STATE.md), [validação](docs/VALIDACAO.md), [entrega](docs/ENTREGA.md), [base técnica](docs/BASE_CONHECIMENTO.md), [changelog](CHANGELOG.md).
- [Manual anterior, requisitos e histórico até 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/README.md).
