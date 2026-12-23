"""Deterministic repository checks; no hardware or application launch."""
import ast
import pathlib
import re
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parents[1]
src = ROOT / "src"
names = {str(p.relative_to(src)).replace("\\", "/") for p in src.rglob("*.cs")}
assert "NitroControleLite.cs" in names and "Hardware/Providers/LhmProvider.cs" in names
launcher = (src / "ABRIR_APP.cmd").read_text(encoding="utf-8-sig")
content = (ROOT / "tests/Validar.ps1").read_text(encoding="utf-8-sig")
assert "Validar.ps1" in launcher and "-SomenteBuild" in launcher and "-SaidaLocal" in launcher
assert re.search(r"Get-ChildItem\s+-LiteralPath\s+\.\s+-Filter\s+'\*\.cs'.*-Recurse", content)
assert "/warnaserror:4014" in content
for library in ("LibreHardwareMonitorLib.dll", "HidSharp.dll"):
    assert (src / "lib" / library).is_file() and library in content
font_assets = {str(p.relative_to(src)).replace("\\", "/") for p in (src / "fonts").iterdir() if p.suffix in (".ttf", ".txt")}
assert len(font_assets) == 8, font_assets
match = re.search(r"\$fontAssets\s*=\s*@\(([^)]*)\)", content)
assert match and set(re.findall(r"'([^']+)'", match[1])) == font_assets
assert "/resource:" in content
version = ET.parse(src / "NitroControleLite.manifest").getroot().find("{*}assemblyIdentity").attrib["version"]
declarations = [v for p in src.glob("*.cs") for v in re.findall(r'\[assembly:\s*AssemblyVersion\("([^"]+)"\)\]', p.read_text(encoding="utf-8-sig"))]
assert declarations == [version], declarations
for path in (ROOT / "tests").glob("*.py"):
    ast.parse(path.read_text(encoding="utf-8-sig"), filename=str(path))
assert len((ROOT / "AGENTS.md").read_text(encoding="utf-8").splitlines()) <= 100
print(f"OK: {len(names)} fontes, manifesto {version}, Python e AGENTS.md")
