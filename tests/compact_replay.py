"""Read-only replay of compact v5/v4/v3/v2 and legacy NitroSense logs, no hardware I/O.
Usage: python tests/compact_replay.py log.txt [log2.txt ...]
"""
import sys
from pathlib import Path
from collections import Counter
from statistics import mean
import re
SCHEMA = "v2;AC;bat_pct;limit_pct;charge_W;dt_ms;read_ms;ESIF_C;GPU_C;Aux_C;CPU_RPM;GPU_RPM;mode_hex;smart;ESIF_age_s;GPU_age_s;CPU_pct;GPU_power;GPU_independent;GPU_D3_qualified;curve_CPU;curve_GPU;target_CPU_GPU;read_PWM;ESIF_tick_s;CPU_read_ms;GPU_read_ms;GPU_source".split(";")
SCHEMA_V3 = ["S", "utc_ms"] + SCHEMA[1:] + ["err_mask"]
def parse(line, origin=None):
    if line.startswith("D;"):
        if origin is None:
            raise ValueError("SAMPLE v4 without LOG_ORIGIN")
        values = line.rstrip().split(";")
        if len(values) != len(SCHEMA_V3):
            raise ValueError("SAMPLE v4 invalid field count")
        values[0] = "S"
        values[1] = str(origin + int(values[1]))
        return dict(zip(SCHEMA_V3, values))
    if line.startswith("S;"):
        values = line.rstrip().split(";")
        if len(values) != len(SCHEMA_V3):
            raise ValueError("SAMPLE v3 invalid field count")
        return dict(zip(SCHEMA_V3, values))
    fields = line.rstrip().split(" | ", 2)
    if len(fields) != 3 or fields[1] != "SAMPLE":
        return None
    if fields[2].startswith("v2;"):
        values = fields[2].split(";")
        if len(values) != len(SCHEMA):
            raise ValueError("SAMPLE v2 invalid field count")
        return dict(zip(SCHEMA, values))
    kv = dict(x.split("=", 1) for x in fields[2].split(" | ") if "=" in x)
    def num(v):
        m = re.match(r"^-?\d+(?:[.,]\d+)?", v)
        return m.group(0).replace(",", ".") if m else "?"
    return {k: num(kv.get(old, "?")) for k, old in (
        ("ESIF_C", "Intel"), ("GPU_C", "GPU"), ("Aux_C", "Aux"),
        ("CPU_RPM", "CPUfan"), ("GPU_RPM", "GPUfan"), ("CPU_pct", "CPUuso"),
        ("read_ms", "coleta"))}
def iter_samples(lines):
    origin = None
    previous = None
    for line in lines:
        if line.startswith("LOG_ORIGIN | "):
            origin = int(line.split(" | ", 1)[1])
            previous = None
            continue
        if line.startswith("E;"):
            if origin is None or previous is None:
                raise ValueError("SAMPLE v5 without anchor")
            values = line.rstrip("\r\n").split(";")
            if len(values) < 3 or not re.fullmatch(r"[0-9A-Fa-f]{1,7}", values[2]):
                raise ValueError("SAMPLE v5 invalid mask")
            mask = int(values[2], 16)
            fields = values[3:]
            if len(fields) != bin(mask).count("1"):
                raise ValueError("SAMPLE v5 invalid field count")
            current = previous.copy()
            it = iter(fields)
            for i in range(len(current)):
                if mask & (1 << i):
                    current[i] = next(it)
            previous = current
            yield dict(zip(SCHEMA_V3, ["S", str(origin + int(values[1]))] + current))
            continue
        row = parse(line, origin)
        if row is not None:
            previous = [row[k] for k in SCHEMA_V3[2:]] if line.startswith("D;") else None
            yield row

def main(paths):
    events = Counter()
    samples = []
    total = 0
    for path in paths:
        raw = Path(path).read_bytes()
        total += len(raw)
        lines = raw.decode("utf-8-sig").splitlines()
        for line in lines:
            parts = line.split(" | ", 2)
            if line.startswith(("S;", "D;", "E;")):
                events["SAMPLE"] += 1
            elif len(parts) == 3:
                events[parts[1]] += 1
        samples.extend(iter_samples(lines))
    print("bytes", total, "samples", len(samples), "events", dict(events))
    for key in ("ESIF_C", "GPU_C", "Aux_C", "CPU_RPM", "GPU_RPM", "CPU_pct", "read_ms", "CPU_read_ms", "GPU_read_ms"):
        values = [float(row[key]) for row in samples if row.get(key, "?") != "?"]
        if values:
            print(key, len(values), min(values), round(mean(values), 3), max(values))
if __name__ == "__main__":
    main(sys.argv[1:])
