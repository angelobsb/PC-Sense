"""Offline v4/v3 log risk/cadence study. No hardware I/O. Run on ONE complete snapshot.
python tests/thermal_replay.py log.txt
"""
import sys
from pathlib import Path
from collections import Counter
from compact_replay import iter_samples

rows = [r for r in iter_samples(Path(sys.argv[1]).read_text(encoding="utf-8-sig").splitlines()) if "utc_ms" in r]
def auto(r):
    return r["smart"] == "1" and r["mode_hex"] == "0x4100" and r["ESIF_C"] != "?"
def sec(r):
    return int(r["utc_ms"]) / 1000
cadence = Counter()
metrics = {3: Counter(), 5: Counter()}
for i in range(1, len(rows)):
    r, p = rows[i], rows[i-1]
    dt = sec(r)-sec(p)
    if not auto(r) or not auto(p) or not 0 < dt <= 3.5:
        continue
    temp = float(r["ESIF_C"])
    slope = (temp-float(p["ESIF_C"]))/dt
    ms = 250 if temp >= 78 and slope >= 5 else 500 if temp >= 70 and slope >= 2 else 1000
    cadence[ms] += 1
    if temp >= 85:
        continue
    for h, counts in metrics.items():
        future = []
        complete = False
        for j in range(i+1, len(rows)):
            q = rows[j]
            if not auto(q) or sec(q)-sec(rows[j-1]) > 3.5:
                break
            if sec(q)-sec(r) >= h:
                complete = True
            if sec(q)-sec(r) <= h:
                future.append(q)
            if complete:
                break
        if not complete or not future or h-(sec(future[-1])-sec(r)) > 1.5:
            counts["censored"] += 1
            continue
        hot = any(float(q["ESIF_C"]) >= 85 for q in future)
        alarm = temp >= 78 and slope >= 5
        counts["TP" if alarm and hot else "FP" if alarm else "FN" if hot else "TN"] += 1
print("cadence shadow (all consecutive Auto readings)", dict(cadence))
if cadence:
    print("relative query estimate", round(sum(n*1000/ms for ms,n in cadence.items())/sum(cadence.values()), 4))
print("risk windows (overlapping, offline only)", {h:dict(m) for h,m in metrics.items()})
