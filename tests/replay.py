"""Simulação de diagnóstico sobre o log v3.4. Não executa o aplicativo."""
from pathlib import Path
import sys
import re
from collections import Counter

lines = Path(sys.argv[1]).read_text(encoding="utf-8-sig").splitlines()
events = Counter(line.split(" | ")[1] for line in lines)
assert events["START"] == events["END"] == 1
print(len(lines), events)
samples = [line for line in lines if " | SAMPLE | " in line]
for key in ("Intel", "GPU", "CPUfan", "GPUfan", "real", "coleta"):
    pattern = re.compile(r"\b" + key + r"=(\d+)")
    values = [int(m[1]) for line in samples if (m := pattern.search(line))]
    print(key, len(values), min(values), max(values))
cache = [line for line in lines if " | GPU_SOURCE | " in line and "leitura passiva recente" in line]
missing = "Não disponível"
values = [line.split(" | valor=")[1].split(" | ")[0] for line in cache]
assert len(values) == values.count(missing) == 429
def recent(value, tick):
    return value != missing and tick > 0
assert [recent(v,t) for v in (missing,"60 °C") for t in (0,1)] == [False,False,False,True]
assert not any(recent(v,0) for v in values)
print("Simulação de rótulos incorretos: 429 -> 0")
