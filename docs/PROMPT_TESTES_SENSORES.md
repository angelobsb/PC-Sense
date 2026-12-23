# Prompt para implementação e testes de sensores

Implemente a seleção automática de leituras de sensores disponíveis para monitoramento, com prioridades explícitas e identificação da origem. Atualize o provedor antes da leitura. Rejeite medições ausentes, inválidas, fora da faixa ou ambíguas. Preserve zero real quando válido e retorne indisponível quando não houver alternativa identificável. Crie testes simulados para prioridades, falhas, múltiplos candidatos, zero e limites e execute-os. Não faça testes de escrita em firmware, não instale drivers e não use os resultados genéricos para comandar ventoinhas. Relate o que foi verificado e o que depende de Windows e hardware físico.

## Executar os testes simulados

Na raiz do projeto, com o SDK .NET 8 instalado, execute:

```sh
dotnet run --project tests/dotnet/selection/SensorSelectionTests.csproj
dotnet run --project tests/dotnet/provider/SensorProviderTests.csproj
```

O segundo teste usa implementações simuladas para a biblioteca de sensores e o WMI. Os projetos possuem pastas de compilação separadas. Os mesmos testes também estão registrados no validador Windows. Eles não verificam leituras físicas nem a compilação completa da aplicação Windows.
