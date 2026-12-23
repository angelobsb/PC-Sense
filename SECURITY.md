# Segurança — PC Sense

## Comunicar uma falha

Relate falhas diretamente ao mantenedor em canal privado. Informe versão, ambiente, impacto e reprodução com dados fictícios. Remova nomes, caminhos pessoais, credenciais e logs brutos. Nunca anexe backups ou inventários reais.

## Proteções obrigatórias

Teste em simulação antes de qualquer ensaio supervisionado no equipamento. Comandos Acer dependem de modelo e firmware compatíveis. Preserve watchdog, emergência, confirmação de escrita e retorno ao Auto Acer. Telemetria inválida não permite reduzir a proteção. Não altere firmware nem serviços OEM.

## Corrigir e verificar

Registre o teste de regressão e a revisão corrigida antes de distribuir. Consulte [as regras do projeto](AGENTS.md).

| Situação | Ação |
|---|---|
| Sensor inválido | Mantenha a proteção. Não interprete ausência como zero. |
| Emergência | Dê prioridade ao watchdog e à resposta térmica sobre a previsão. |
| Escrita sem confirmação | Verifique o estado e aplique a recuperação segura para Auto Acer. |
| Ensaio físico | Exija autorização e supervisão no equipamento identificado. |
