"""Write or compare DemoIndex baselines.

  python -I scripts/index_baselines.py write <recordings.txt> <out_dir> [--exe bin/Release/net8.0/T1DemoStudio.exe]
  python -I scripts/index_baselines.py compare <dir_a> <dir_b>

recordings.txt holds one .rec path per line. Each index lands in out_dir as <n>-<stem>.json, so the
same list always gives the same names. compare ignores key case (the desktop JSON is PascalCase, the
WebAssembly JSON camelCase) and prints the first differing path per file.
"""

import json
import re
import subprocess
import sys
import time
from pathlib import Path


def out_name(n, rec):
    return f"{n:02d}-{re.sub(r'[^A-Za-z0-9._-]+', '_', Path(rec).stem)}.json"


def write(listing, out_dir, exe):
    exe = str(Path(exe).resolve())  # CreateProcess won't take a relative forward-slash path
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    recs = [l.strip() for l in Path(listing).read_text(encoding="utf-8").splitlines() if l.strip()]
    failed = 0
    for n, rec in enumerate(recs, 1):
        t = time.time()
        r = subprocess.run([exe, "--index", rec], capture_output=True)
        if r.returncode:
            failed += 1
            print(f"FAIL {n:02d} {rec}: {r.stderr.decode(errors='replace')[-400:]}")
            continue
        (out / out_name(n, rec)).write_bytes(r.stdout)
        print(f"ok   {n:02d} {len(r.stdout):>11,} B {time.time() - t:5.1f}s {rec}")
    return failed


def norm(v):
    if isinstance(v, dict):
        return {k.lower(): norm(x) for k, x in v.items()}
    if isinstance(v, list):
        return [norm(x) for x in v]
    return v


def first_diff(a, b, path="$"):
    if type(a) is not type(b) and not (isinstance(a, (int, float)) and isinstance(b, (int, float))):
        return f"{path}: {type(a).__name__} vs {type(b).__name__}"
    if isinstance(a, dict):
        for k in sorted(set(a) | set(b)):
            if k not in a or k not in b:
                return f"{path}.{k}: only in {'b' if k not in a else 'a'}"
            d = first_diff(a[k], b[k], f"{path}.{k}")
            if d:
                return d
        return None
    if isinstance(a, list):
        if len(a) != len(b):
            return f"{path}: length {len(a)} vs {len(b)}"
        for i, (x, y) in enumerate(zip(a, b)):
            d = first_diff(x, y, f"{path}[{i}]")
            if d:
                return d
        return None
    return None if a == b else f"{path}: {str(a)[:80]!r} vs {str(b)[:80]!r}"


def compare(dir_a, dir_b):
    a_files = {p.name for p in Path(dir_a).glob("*.json")}
    b_files = {p.name for p in Path(dir_b).glob("*.json")}
    bad = 0
    for name in sorted(a_files | b_files):
        if name not in a_files or name not in b_files:
            bad += 1
            print(f"MISSING {name} in {'a' if name not in a_files else 'b'}")
            continue
        a = norm(json.loads(Path(dir_a, name).read_bytes()))
        b = norm(json.loads(Path(dir_b, name).read_bytes()))
        d = first_diff(a, b)
        if d:
            bad += 1
            print(f"DIFF    {name}: {d}")
        else:
            print(f"same    {name}")
    print(f"{len(a_files | b_files) - bad} same, {bad} different or missing")
    return bad


if __name__ == "__main__":
    assert first_diff(norm({"A": [1, 2.0]}), norm({"a": [1, 2]})) is None
    assert first_diff({"a": [1]}, {"a": [2]}) == "$.a[0]: '1' vs '2'"
    if len(sys.argv) >= 4 and sys.argv[1] == "write":
        exe = sys.argv[sys.argv.index("--exe") + 1] if "--exe" in sys.argv else "bin/Release/net8.0/T1DemoStudio.exe"
        sys.exit(1 if write(sys.argv[2], sys.argv[3], exe) else 0)
    if len(sys.argv) == 4 and sys.argv[1] == "compare":
        sys.exit(1 if compare(sys.argv[2], sys.argv[3]) else 0)
    print(__doc__)
    sys.exit(2)
