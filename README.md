# PC Sense

O PC Sense é um aplicativo Windows para acompanhar temperaturas, ventoinhas, bateria e uso de recursos. O objetivo é ampliar o monitoramento para diferentes computadores. As leituras disponíveis dependem do hardware e dos drivers instalados. Uma medição ausente é apresentada como indisponível.

O monitoramento genérico está em desenvolvimento e ainda precisa de testes em computadores reais. A seleção atual prioriza sensores reconhecidos e rejeita valores inválidos ou ambíguos. Em máquinas com mais de uma GPU, a leitura genérica da GPU pode ficar indisponível. Consulte o [estado e as limitações](PROJECT_STATE.md).

Os recursos Acer de bateria, teclado e ventoinhas usam interfaces específicas de firmware. O histórico de referência é um Acer Nitro ANV15-52 com BIOS V1.60. A presença de sensores em outro equipamento não comprova compatibilidade com esses comandos. Ensaios físicos exigem autorização e supervisão. Leia as [proteções térmicas](SECURITY.md).

## Desenvolvimento e validação

O projeto usa Windows 11 x64, Windows PowerShell, Python 3 e o compilador C# do .NET Framework. A biblioteca de sensores incluída requer .NET Framework 4.7.2. Consulte [AGENTS.md](AGENTS.md) e [Validação](docs/VALIDACAO.md).

Na raiz do repositório, o comando abaixo executa as verificações previstas para Windows sem abrir o aplicativo.

```powershell
powershell -NoProfile -File scripts/Validate-AI.ps1 -All
```

Para executar somente os testes simulados de seleção de sensores com o SDK .NET 8, siga os [comandos de teste](docs/PROMPT_TESTES_SENSORES.md). Eles não substituem testes Windows nem leituras de sensores físicos.

O lançador `src/ABRIR_APP.cmd` compila e abre o aplicativo. A compilação completa, a interface e os caminhos de distribuição ainda precisam de validação no Windows antes do uso ou da publicação. O atualizador legado aponta para outro repositório e sua cópia do executável não inclui as bibliotecas de sensores. Não há fluxo de atualização ou inicialização automática validado para o PC Sense nesta revisão.

## Documentação

- [Arquitetura](ARCHITECTURE.md), [estado](PROJECT_STATE.md), [validação](docs/VALIDACAO.md) e [entrega](docs/ENTREGA.md).
- [Revisão dos sensores](docs/REVISAO_SENSORES_WINDOWS.md) e [pesquisa de projetos abertos](docs/PESQUISA_PROJETOS_SENSORES.md).
- [Base técnica](docs/BASE_CONHECIMENTO.md) e [histórico de versões](CHANGELOG.md).
- [Manual anterior e histórico até 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/README.md).
