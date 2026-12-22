"""Read a single NitroSense log snapshot. No hardware or network I/O."""
import argparse, math, statistics
from pathlib import Path

def summarize(lines, watts_per_core=None):
    rows=[]
    for line in lines:
        fields=line.rstrip().split(" | ",2)
        if len(fields)!=3 or fields[1]!="APP_RESOURCE":
            continue
        v=fields[2].split(";")
        if len(v)!=16:
            raise ValueError("invalid APP_RESOURCE field count")
        x=[None if i=="?" else float(i) for i in v]
        if any(i is not None and (not math.isfinite(i) or i<0) for i in x):
            raise ValueError("invalid APP_RESOURCE value")
        rows.append(x)
    if not rows:
        return {"samples":0}
    intervals=[r for r in rows if r[1] is not None and r[1]>0 and r[5] is not None and r[8]]
    wall=sum(r[1] for r in intervals)
    cpu=sum(r[5] for r in intervals)
    result={"samples":len(rows),"covered_seconds":wall,"cpu_seconds":cpu,
            "cpu_pct_machine":100*sum(r[5]/r[8] for r in intervals)/wall if wall else None,
            "working_set_peak_MiB":max(r[11] for r in rows)/1048576,
            "private_sample_peak_MiB":max(r[10] for r in rows)/1048576,
            "private_sample_mean_MiB":statistics.mean(r[10] for r in rows)/1048576,
            "energy_measured_J":None}
    if watts_per_core is not None:
        if not math.isfinite(watts_per_core) or watts_per_core<=0:
            raise ValueError("calibration must be positive")
        result.update(estimated_cpu_energy_J=cpu*watts_per_core,estimated_cpu_energy_Wh=cpu*watts_per_core/3600,
                      estimated_cpu_power_W=cpu*watts_per_core/wall if wall else None,
                      calibrated_W_per_core=watts_per_core)
    return result

if __name__=="__main__":
    import json
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("log",nargs="?")
    p.add_argument("--watts-per-core",type=float,help="machine-specific measured marginal CPU W per fully active logical core; optional")
    p.add_argument("--self-test",action="store_true")
    a=p.parse_args()
    if a.self_test:
        s="t | APP_RESOURCE | 10;10;2;1;1;2;2.5;20;8;1048576;2097152;3145728;100;1000;500;?"
        out=summarize([s],3)
        assert out["cpu_pct_machine"]==2.5 and out["estimated_cpu_energy_J"]==6 and out["private_sample_mean_MiB"]==2
        assert summarize([s])["energy_measured_J"] is None
        print("OK: recursos e estimativa calibrada")
    else:
        if not a.log: p.error("log required")
        with Path(a.log).open(encoding="utf-8-sig") as f: print(json.dumps(summarize(f,a.watts_per_core),indent=2))
