---
version: 3.7.40
---

# Estado do NitroSense Lite

**Candidata 3.7.40 — identidade da GPU e comparação térmica.** Base [baf4796](https://github.com/angelobsb/NitroSenseLite/commit/baf479600779263ea04cb67e3d065740cf655eae). Verificar CI Windows e publicação no SHA entregue; validação visual/física no Acer pendente.

- Log 3.7.39 de 22/12 (12:16–12:20, 244 amostras, 248 s): 154 NVML / 155 D0, 89 D3; 26 alternativas Acer, 64 ausentes. GPU 44–66 °C (180 valores, inclui WMI); ESIF 46–90 °C. Mediana coleta 97,6 ms; p95 177,5 ms; máximo 1046,6 ms; mediana intervalo 1013,9 ms. CPU app 0,305%, pico working set 106,8 MiB; energia não medida. Smart: 243,843 s sem indisponibilidade/parada registrada. Aquisição selecionou reuse (mediana térmica 30,601→15,397 ms; 12 por modo). Sem pares WDDM/NVML: print 3.7.37, 58 versus 57 °C, insuficiente para calibrar.
- Correção visual de cache de uso NVIDIA (independente da política), identificação Intel/NVIDIA explícita, comparação pareada com WDDM limitada e somente diagnóstica; não há offset nem mudança nas proteções. Validar novos pares e latência no Acer. APTC em sombra, evidência insuficiente para alterar sua política.
- [Evidências da 3.7.39](https://github.com/angelobsb/NitroSenseLite/pull/14).
- Estados confirmados continuam separados da disponibilidade de interação; proteção térmica e sensores preservados.
- [Evidências da 3.7.38](https://github.com/angelobsb/NitroSenseLite/pull/13).
- [Evidências da 3.7.37](https://github.com/angelobsb/NitroSenseLite/blob/ff4b301d995629f45f301d9640d2008094d9d7a4/PROJECT_STATE.md).

## Histórico preservado
- [Estado e evidências até 3.7.36](https://github.com/angelobsb/NitroSenseLite/blob/f4a6787a82a1b85636b375aca9f86d0aef7f5061/PROJECT_STATE.md).
- [Estado e evidências até 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/PROJECT_STATE.md).
- [Governança develop 3.6](https://github.com/angelobsb/NitroSenseLite/blob/336da26ef34c9edb233a5171052ad3b5bbc1accf/AGENTS.md).
- [Regras e decisões anteriores 3.7.34](https://github.com/angelobsb/NitroSenseLite/blob/ee2eb664a27cd5ef62ec85fdd6c5cd604574e376/AGENTS.md).
