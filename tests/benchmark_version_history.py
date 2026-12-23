"""Compare version-history validation on a synthetic Git repository.

Run from the repository root with --baseline pointing to a trusted local commit.
The benchmark executes the baseline and working-tree Python modules.
"""
import argparse
import importlib.util
import pathlib
import statistics
import subprocess
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[1]


def load(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def run_git(repo, *args):
    return subprocess.run(["git", "-C", str(repo), *args], check=True, capture_output=True, text=True, encoding="utf-8").stdout.strip()


def benchmark(baseline, repetitions):
    with tempfile.TemporaryDirectory(prefix="pcsense-benchmark-") as directory:
        temp = pathlib.Path(directory)
        original = temp / "baseline.py"
        source = run_git(ROOT, "show", f"{baseline}:scripts/check_version_history.py")
        original.write_text(source, encoding="utf-8")
        repo = temp / "repo"
        repo.mkdir()
        run_git(repo, "init", "-q")
        run_git(repo, "config", "user.name", "Benchmark")
        run_git(repo, "config", "user.email", "benchmark@example.invalid")
        (repo / "src").mkdir()
        for patch in range(46, 82):
            version = f"3.7.{patch}"
            (repo / "src/NitroControleLite.cs").write_text(f'[assembly: AssemblyVersion("{version}.0")]\n', encoding="utf-8")
            (repo / "src/NitroControleLite.manifest").write_text(f'<assembly><assemblyIdentity version="{version}.0" /></assembly>', encoding="utf-8")
            (repo / "PROJECT_STATE.md").write_text(f"version: {version}\n", encoding="utf-8")
            (repo / "CHANGELOG.md").write_text(f"# Historico\n\n## {version} - teste\n", encoding="utf-8")
            run_git(repo, "add", ".")
            run_git(repo, "commit", "-q", "-m", version)
        before = run_git(repo, "rev-list", "--max-parents=0", "HEAD")
        after = run_git(repo, "rev-parse", "HEAD")
        old = load("version_baseline", original)
        new = load("version_current", ROOT / "scripts/check_version_history.py")
        results = {"antes": [], "depois": []}
        for module in (old, new):
            if module.check(repo, before, after) != 35:
                raise RuntimeError("Numero inesperado de commits")
        for index in range(repetitions):
            order = (("antes", old), ("depois", new)) if index % 2 == 0 else (("depois", new), ("antes", old))
            for label, module in order:
                start = time.perf_counter()
                if module.check(repo, before, after) != 35:
                    raise RuntimeError("Resultado divergente")
                results[label].append(time.perf_counter() - start)
        previous = statistics.median(results["antes"])
        current = statistics.median(results["depois"])
        print(f"35 commits, {repetitions} repeticoes, mediana antes={previous:.6f}s depois={current:.6f}s variacao={(current/previous-1)*100:.2f}%")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", required=True)
    parser.add_argument("--repetitions", type=int, default=7)
    args = parser.parse_args()
    if args.repetitions < 1:
        parser.error("--repetitions deve ser positivo")
    benchmark(args.baseline, args.repetitions)
