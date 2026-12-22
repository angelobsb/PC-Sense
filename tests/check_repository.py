"""Deterministic repository checks; no hardware or application launch."""
import ast
import pathlib
import re
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[1]
src = ROOT / "src"
names = {p.name for p in src.glob("*.cs")}
expected_order = None
for path in ("src/ABRIR_APP.cmd", "tests/Validar.ps1"):
    content = (ROOT / path).read_text(encoding="utf-8-sig")
    match = re.search(r"\$sources\s*=\s*@\(([^)]*)\)", content)
    assert match, path
    listed = re.findall(r"'([^']+\.cs)'", match[1])
    assert len(listed) == len(set(listed)) and set(listed) == names, (path, listed, names)
    if expected_order is not None:
        assert listed == expected_order, "Compiler order mismatch"
    expected_order = listed
    assert listed.index("MainForm.cs") < listed.index("Preferencias.cs"), path
    assert "/warnaserror:4014" in content, path
font_assets = {str(p.relative_to(src)).replace("\\", "/") for p in (src / "fonts").iterdir() if p.suffix in (".ttf", ".txt")}
assert len(font_assets) == 8, font_assets
for path in ("src/ABRIR_APP.cmd", "tests/Validar.ps1"):
    content = (ROOT / path).read_text(encoding="utf-8-sig")
    match = re.search(r"\$fontAssets\s*=\s*@\(([^)]*)\)", content)
    assert match and set(re.findall(r"'([^']+)'", match[1])) == font_assets, path
    assert "/resource:" in content, path
version = ET.parse(src / "NitroControleLite.manifest").getroot().find("{*}assemblyIdentity").attrib["version"]
declarations = [v for p in src.glob("*.cs") for v in re.findall(r'\[assembly:\s*AssemblyVersion\("([^"]+)"\)\]', p.read_text(encoding="utf-8-sig"))]
assert declarations == [version], declarations
for path in (ROOT / "tests").glob("*.py"):
    ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
assert len((ROOT / "AGENTS.md").read_text(encoding="utf-8").splitlines()) <= 100
print(f"OK: {len(names)} fontes, manifesto {version}, Python e AGENTS.md")
