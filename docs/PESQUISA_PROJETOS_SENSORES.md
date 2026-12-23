# Pesquisa de projetos abertos para sensores

Pesquisa de código e documentação dos repositórios originais. A análise abaixo não executou os projetos nem avaliou a segurança de seus drivers em um computador Windows. As revisões indicadas fixam o material consultado, não são recomendação para instalação de builds de desenvolvimento.

## Comparação

| Projeto | Evidência e adequação ao PC Sense | Licença e limites |
|---|---|---|
| [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/542e029e7de6174b2c302fccf1a6aa800e4e5141) | Biblioteca C# para sensores de CPU, GPU, placa-mãe, armazenamento e rede. O [exemplo oficial](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/542e029e7de6174b2c302fccf1a6aa800e4e5141/README.md) abre a sessão, atualiza recursivamente e fecha a sessão. O [contrato de sensor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/542e029e7de6174b2c302fccf1a6aa800e4e5141/LibreHardwareMonitorLib/Hardware/ISensor.cs) expõe hardware, identificador, tipo e valor opcional. É a referência mais diretamente aplicável e já existe uma DLL no projeto. | MPL 2.0 para o projeto principal, com dependências que exigem verificação própria. O código consultado suporta .NET Framework 4.7.2 e outros alvos. Sensores e permissões dependem da máquina. |
| [Open Hardware Monitor](https://github.com/openhardwaremonitor/openhardwaremonitor/tree/09c16898a4a84c36644e7c07baebf1efd299691e) | Outra referência C# para descoberta, atualização por hardware e representação de sensores. A revisão encontrada tem commit de 2020, enquanto a revisão consultada do LibreHardwareMonitor é de 2026. É útil para entender a arquitetura e o histórico, mas a idade do código consultado pesa contra adotá-lo como nova base. | O projeto informa MPL 2.0 para a maior parte do código e outras licenças para componentes. Conferir os arquivos distribuídos e suas licenças. |
| [liquidctl](https://github.com/liquidctl/liquidctl/tree/292dc561361cfbc0cdee155c26662131fe160989) | Projeto Python com implementações e testes para modelos específicos de controladores USB, coolers e outros dispositivos. Útil como referência para separar descoberta, leitura e comandos por dispositivo, sem presumir compatibilidade universal. Não substitui uma biblioteca geral de sensores de CPU e GPU. | GPL 3.0 ou posterior. O [README](https://github.com/liquidctl/liquidctl/blob/292dc561361cfbc0cdee155c26662131fe160989/README.md) lista modelos e informa que alguns dispositivos precisam de recursos marcados como inseguros ou de troca de driver no Windows. Essas ações não são necessárias nem recomendadas para a pesquisa aqui. |
| [PawnIO](https://github.com/namazso/PawnIO/tree/9d52965895588b0ffa3703b72eec75ba19f4ccc0) | Driver de baixo nível com código disponível. O README da revisão consultada do LibreHardwareMonitor o lista como uma das opções de acesso no Windows, ao lado de HAWK. É uma dependência de acesso ao hardware, não uma fonte universal de sensores. | GPL 2.0 ou posterior com exceção específica no [arquivo de licença](https://github.com/namazso/PawnIO/blob/9d52965895588b0ffa3703b72eec75ba19f4ccc0/README.md). Verificar licença dos módulos e condições de distribuição. A inclusão ou instalação exige análise de segurança, assinatura, compatibilidade e ensaios Windows. |

O [Fan Control](https://github.com/Rem0o/FanControl.Releases/tree/01dd18377d7b933505107da9b970fe939b020cd2) tem ampla documentação e informa que usa LibreHardwareMonitor, mas seu README declara que o aplicativo principal tem código fechado. Seus plugins podem ter código e licenças próprios. Por exemplo, o [plugin Dell](https://github.com/Rem0o/FanControl.DellPlugin/tree/c4b0f59e6564389a9aa2f929f48bfd8ae9b13744) depende de suporte específico para máquinas Dell. A existência de um plugin não confirma suporte a outras máquinas.

## Aplicação ao PC Sense

1. Corrigir a integração já existente com LibreHardwareMonitor. Garantir abertura, atualização das amostras, encerramento, tratamento de exceções e acesso serializado. Testar esse ciclo com um provedor simulado e depois no Windows.
2. Enumerar dispositivos e sensores com `Hardware`, `Identifier`, tipo, nome e valor opcional. Preservar origem e idade de cada amostra. Não associar automaticamente a primeira GPU ou ventoinha à GPU ou CPU desejada.
3. Separar RPM de controle percentual. A própria interface do LibreHardwareMonitor distingue `Fan` em RPM e `Control` em porcentagem. Não usar `Win32_Fan.DesiredSpeed` como RPM medido.
4. Tratar ausência, valores inválidos, sensores repetidos, suspensão e GPU adormecida explicitamente. A leitura de um sensor não prova que seja segura para controle térmico.
5. Manter a descoberta genérica em modo de leitura. Ativar controle apenas em dispositivo e firmware validados, com autorização, confirmação e retorno seguro. Não instalar drivers nem substituir drivers existentes automaticamente.
6. Antes de atualizar a biblioteca, identificar e verificar a origem, a versão e as dependências das DLLs já incluídas. A revisão atual do repositório declara múltiplos pacotes e drivers, portanto não se pode presumir que uma troca isolada da DLL funcione.

As DLLs presentes foram identificadas por SHA-256 apenas para permitir rastreamento local. Isso não verifica sua procedência nem corresponde a uma versão oficial comprovada.

- `LibreHardwareMonitorLib.dll` — `a0f2728f1734c236a9d02d9e25a88bc4f8cb7bd1faff1770726beb7af06bf8dc`
- `HidSharp.dll` — `8c58e5fba22acc751032dfe97ce633e4f8a4c96089749bf316d55283b36649c2`

Os achados do código atual estão em [REVISAO_SENSORES_WINDOWS.md](REVISAO_SENSORES_WINDOWS.md). Nenhum desses projetos garante acesso a todos os sensores de todos os computadores.
