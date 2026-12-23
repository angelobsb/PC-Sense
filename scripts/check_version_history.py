"""Verify one patch increment per commit in a develop push."""
import argparse
import re
import subprocess
import sys
import xml.etree.ElementTree as ET


def git(repo, *args):
    result = subprocess.run(["git", "-C", str(repo), *args], text=True, encoding="utf-8", capture_output=True, check=True)
    return result.stdout.strip()


def version_at(repo, commit):
    assembly = git(repo, "show", f"{commit}:src/NitroControleLite.cs")
    manifest = git(repo, "show", f"{commit}:src/NitroControleLite.manifest")
    state = git(repo, "show", f"{commit}:PROJECT_STATE.md")
    changelog = git(repo, "show", f"{commit}:CHANGELOG.md")
    matches = re.findall(r'^\s*\[assembly:\s*AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)\s*\]', assembly, re.M)
    identity = ET.fromstring(manifest).find("{*}assemblyIdentity")
    versions = re.findall(r'^version:\s*(\d+\.\d+\.\d+)\s*$', state, re.M)
    latest = re.search(r'^##\s+(\d+\.\d+\.\d+)(?=\s|$)', changelog, re.M)
    if len(matches) != 1 or identity is None or len(versions) != 1 or latest is None:
        raise ValueError(f"{commit[:12]}: declaracoes de versao ausentes ou ambiguas")
    current = matches[0]
    if identity.get("version") != current + ".0" or versions[0] != current or latest.group(1) != current:
        raise ValueError(f"{commit[:12]}: assembly, manifesto, estado e changelog divergem")
    return tuple(map(int, current.split(".")))


def check(repo, before, after):
    if not before or set(before) == {"0"}:
        commits = [after]
    else:
        subprocess.run(["git", "-C", str(repo), "merge-base", "--is-ancestor", before, after], check=True, capture_output=True)
        commits = git(repo, "rev-list", "--reverse", f"{before}..{after}").splitlines()
    if not commits:
        raise ValueError("Nenhum commit para verificar")
    # Adjacent commits share a parent. Commit hashes are immutable, so reuse the
    # parsed version within this verification without retaining state across runs.
    versions = {}

    def cached_version(commit):
        if commit not in versions:
            versions[commit] = version_at(repo, commit)
        return versions[commit]

    for commit in commits:
        parents = git(repo, "rev-list", "--parents", "-n", "1", commit).split()
        if len(parents) < 2:
            raise ValueError(f"{commit[:12]}: commit sem versao anterior")
        previous, current = cached_version(parents[1]), cached_version(commit)
        if current != (previous[0], previous[1], previous[2] + 1):
            raise ValueError(f"{commit[:12]}: esperado incremento de patch apos {'.'.join(map(str, previous))}, encontrado {'.'.join(map(str, current))}")
    return len(commits)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", default=".")
    parser.add_argument("--before", default="")
    parser.add_argument("--after", default="HEAD")
    args = parser.parse_args()
    try:
        count = check(args.repository, args.before, args.after)
        print(f"OK: versao incrementada em {count} commit(s).")
    except (ValueError, subprocess.CalledProcessError, ET.ParseError) as exc:
        print(f"Falha na verificacao de versao: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
