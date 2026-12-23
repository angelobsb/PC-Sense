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

## Possíveis problemas que dependem de decisão

- `AcerWmiFanControl.SetDutyPercent` pode retornar sucesso sem escrever no hardware. Na pesquisa estática não foi encontrado uso direto desse provedor. Alterar o retorno mudaria seu contrato e requer autorização e validação específicas.
- `FanControl.Compatible` verifica a existência da interface Acer WMI, mas não confirma explicitamente modelo e BIOS. Há verificações adicionais nos caminhos de escrita, porém a abrangência do filtro merece investigação separada. Mudá-lo altera a disponibilidade de comandos.

Nenhuma dessas hipóteses foi corrigida nesta revisão de preservação de comportamento. Testes físicos continuam sujeitos à identificação do equipamento e à supervisão previstas em [Segurança](../SECURITY.md).
