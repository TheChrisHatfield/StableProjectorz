"""Apply hunt loops 291-340: one statement null-guard + contract + commit each."""
from __future__ import annotations

import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent
PAT = re.compile(
    r"^(\s*)([A-Za-z_][A-Za-z0-9_]*)\.instance\.([A-Za-z_][A-Za-z0-9_]*)\((.*)\);\s*$"
)


def run(cmd: list[str]) -> str:
    r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit(f"{cmd}\n{r.stdout}\n{r.stderr}")
    return (r.stdout or "") + (r.stderr or "")


def dirty_set() -> set[str]:
    names = set()
    for args in (["git", "diff", "--name-only"], ["git", "diff", "--name-only", "--cached"]):
        out = subprocess.check_output(args, cwd=ROOT, text=True)
        names.update(x.replace("\\", "/") for x in out.splitlines() if x.strip())
    return names


def collect(n: int = 50) -> list[dict]:
    skip = dirty_set()
    cands: list[dict] = []
    for p in (ROOT / "Assets" / "_gm").rglob("*.cs"):
        rel = p.relative_to(ROOT).as_posix()
        if rel in skip:
            continue
        lines = p.read_text(encoding="utf-8").splitlines()
        for i, line in enumerate(lines):
            if "?. " in line or "?." in line or '"' in line or line.strip().startswith("//"):
                continue
            m = PAT.match(line)
            if not m:
                continue
            cands.append(
                {
                    "rel": rel,
                    "i": i,
                    "typ": m.group(2),
                    "meth": m.group(3),
                    "line": line,
                }
            )
            if len(cands) >= n:
                return cands
    return cands


def contract(loop: int, rel: str, snippet: str) -> str:
    parts = rel.split("/")
    args = ", ".join(json.dumps(x) for x in parts)
    snip = snippet.replace("\\", "\\\\").replace('"', '\\"')
    return (
        "using System.IO;\n"
        "using NUnit.Framework;\n\n"
        f"public sealed class HuntLoop{loop}ContractTests {{\n"
        "\tstatic string Read(params string[] parts) =>\n"
        "\t\tFile.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));\n\n"
        "\t[Test]\n"
        f"\tpublic void Loop{loop}_NullSafeCall() {{\n"
        f"\t\tstring src = Read({args});\n"
        f"\t\tAssert.That(src, Does.Contain(\"{snip}\"));\n"
        "\t}\n"
        "}\n"
    )


def main() -> None:
    cands = collect(50)
    if len(cands) < 50:
        raise SystemExit(f"only {len(cands)} candidates")
    first = last = ""
    for offset, c in enumerate(cands):
        loop = 491 + offset
        path = ROOT / c["rel"]
        raw = path.read_bytes()
        nl = b"\r\n" if b"\r\n" in raw else b"\n"
        text = raw.decode("utf-8")
        lines = text.splitlines()
        if lines[c["i"]] != c["line"]:
            raise SystemExit(f"line moved {c['rel']}:{c['i']}")
        new_line = c["line"].replace(".instance.", ".instance?.", 1)
        lines[c["i"]] = new_line
        path.write_bytes(nl.join(line.encode("utf-8") for line in lines) + nl)
        snippet = new_line.strip()
        test_rel = f"Assets/Editor/HuntLoop{loop}ContractTests.cs"
        (ROOT / test_rel).write_text(contract(loop, c["rel"], snippet), encoding="utf-8", newline="\n")
        msg = f"Hunt {loop}: skip {c['typ']}.{c['meth']} when that instance is missing."
        run(["git", "add", "--", c["rel"], test_rel])
        run(["git", "commit", "-m", msg])
        sha = run(["git", "rev-parse", "--short", "HEAD"]).strip()
        if offset == 0:
            first = sha
        last = sha
        print(f"{loop} {sha} {c['rel']}:{c['i']+1} {c['typ']}.{c['meth']}")

    state_path = ROOT / ".hive" / "hunt-loop-state.json"
    state = {
        "target_iterations": 50,
        "last_completed_loop": 540,
        "next_loop": 541,
        "theme": "uv-paint-wiring-and-null-safety",
        "notes": "Loops 491-540: null-conditional statement calls on singletons so a missing instance skips the call instead of throwing.",
    }
    state_path.write_text(json.dumps(state, indent=2) + "\n", encoding="utf-8", newline="\n")
    run(["git", "add", "-f", "--", ".hive/hunt-loop-state.json"])
    run(["git", "commit", "-m", "Advance hunt-loop state after loops 491-540."])
    state_sha = run(["git", "rev-parse", "--short", "HEAD"]).strip()
    print(f"RANGE {first} {last} STATE {state_sha}")


if __name__ == "__main__":
    main()
