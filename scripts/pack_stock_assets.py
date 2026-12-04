#!/usr/bin/env python3
"""Package stock Starsiege: Tribes 1 archives (.zip/.vol + .ted) for T1 Demo Studio Web / GitHub Pages.

Examples:
  # Create stock-t1-base.zip ready to upload to a GitHub Release:
  python scripts/pack_stock_assets.py --tribes "C:\\realstocktribe" --out stock-t1-base.zip

  # Populate a local directory (for testing the static web build locally):
  python scripts/pack_stock_assets.py --tribes "C:\\realstocktribe" --out-dir dist/site/base

  # Generate assets-manifest.json for an already-unpacked base/ directory:
  python scripts/pack_stock_assets.py --manifest-only dist/site/base
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import sys
import zipfile
from pathlib import Path

ARCHIVE_EXTS = {".vol", ".zip", ".ted"}
CORE_TOP_STEMS = {"interface", "entities", "fonts", "sound"}
BIOME_SUFFIXES = ("dml", "terrain", "world")
VOICE_RE = re.compile(r"^(male|female)[1-5]$", re.IGNORECASE)


def find_base_dir(tribes_path: Path) -> Path:
    if (tribes_path / "base").is_dir():
        return tribes_path / "base"
    if tribes_path.is_dir():
        return tribes_path
    raise SystemExit(f"Error: folder not found: {tribes_path}")


def is_selected(rel: Path, include_audio: bool, include_all: bool) -> bool:
    ext = rel.suffix.lower()
    if ext not in ARCHIVE_EXTS:
        return False
    parts = [p.lower() for p in rel.parts]
    stem = rel.stem.lower()
    if not include_audio:
        if stem == "sound" or (len(parts) >= 2 and parts[0] == "voices") or VOICE_RE.match(stem):
            return False
    if include_all:
        return True
    if len(parts) == 1:
        if ext == ".ted":
            return True
        if stem in CORE_TOP_STEMS or VOICE_RE.match(stem):
            return True
        return any(stem.endswith(suf) for suf in BIOME_SUFFIXES)
    if parts[0] == "missions":
        return ext in ARCHIVE_EXTS
    if parts[0] == "voices":
        return ext in {".vol", ".zip"} and bool(VOICE_RE.match(stem))
    return False


def collect_archives(base_dir: Path, include_audio: bool, include_all: bool) -> list[tuple[Path, str]]:
    """Return [(source_path, rel_posix_path)], preferring .zip over .vol when both exist for a stem."""
    chosen: dict[tuple[str, str], tuple[Path, str]] = {}
    for src in sorted(base_dir.rglob("*")):
        if not src.is_file():
            continue
        rel = src.relative_to(base_dir)
        if not is_selected(rel, include_audio=include_audio, include_all=include_all):
            continue
        rel_posix = rel.as_posix()
        ext = rel.suffix.lower()
        # Deduplicate .vol vs .zip for the same folder+stem (keep .ted separate from map .vol/.zip).
        dedupe_kind = "ted" if ext == ".ted" else "arc"
        key = (rel.parent.as_posix().lower() + "/" + rel.stem.lower(), dedupe_kind)
        prev = chosen.get(key)
        if prev is None or (ext == ".zip" and prev[0].suffix.lower() == ".vol"):
            chosen[key] = (src, rel_posix)
    return sorted(chosen.values(), key=lambda item: item[1].lower())


def build_manifest(rel_paths: list[str], label: str) -> str:
    payload = {
        "version": 1,
        "label": label,
        "baseUrl": "base/",
        "files": rel_paths,
    }
    return json.dumps(payload, indent=2) + "\n"


def write_manifest_only(target_dir: Path, label: str) -> int:
    if not target_dir.is_dir():
        raise SystemExit(f"Error: directory not found: {target_dir}")
    rels = sorted(
        (p.relative_to(target_dir).as_posix() for p in target_dir.rglob("*") if p.is_file() and p.suffix.lower() in ARCHIVE_EXTS),
        key=str.lower,
    )
    out_path = target_dir / "assets-manifest.json"
    out_path.write_text(build_manifest(rels, label), encoding="utf-8")
    print(f"Wrote {out_path} ({len(rels)} archives)")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Pack stock Tribes 1 archives for T1 Demo Studio Web / GitHub Pages.")
    parser.add_argument("--tribes", type=Path, help="Tribes installation folder (or its base/ folder)")
    parser.add_argument("--out", type=Path, help="Output .zip path (ready for GitHub Release upload)")
    parser.add_argument("--out-dir", type=Path, help="Output directory to copy archives and assets-manifest.json into")
    parser.add_argument("--manifest-only", type=Path, help="Generate assets-manifest.json inside an existing base/ directory")
    parser.add_argument("--label", default="Stock Tribes 1", help="Display label stored in assets-manifest.json")
    parser.add_argument("--no-audio", action="store_true", help="Exclude sound and voice archives")
    parser.add_argument("--all", dest="include_all", action="store_true", help="Include every .vol/.zip/.ted in base/")
    args = parser.parse_args()

    if args.manifest_only:
        return write_manifest_only(args.manifest_only, args.label)

    if not args.tribes or (not args.out and not args.out_dir):
        parser.error("Provide --tribes along with --out and/or --out-dir (or use --manifest-only DIR).")

    base_dir = find_base_dir(args.tribes)
    items = collect_archives(base_dir, include_audio=not args.no_audio, include_all=args.include_all)
    if not items:
        raise SystemExit(f"Error: no matching .vol, .zip, or .ted archives found under {base_dir}")

    rel_paths = [rel for _, rel in items]
    manifest_text = build_manifest(rel_paths, args.label)
    total_bytes = sum(src.stat().st_size for src, _ in items)
    largest_src, largest_rel = max(items, key=lambda it: it[0].stat().st_size)
    largest_mb = largest_src.stat().st_size / (1024 * 1024)

    if args.out_dir:
        args.out_dir.mkdir(parents=True, exist_ok=True)
        for src, rel in items:
            dst = args.out_dir / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dst)
        (args.out_dir / "assets-manifest.json").write_text(manifest_text, encoding="utf-8")
        print(f"Copied {len(items)} archives ({total_bytes / (1024 * 1024):.1f} MiB) to {args.out_dir}")

    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        with zipfile.ZipFile(args.out, "w", compression=zipfile.ZIP_STORED) as zf:
            for src, rel in items:
                # Re-compress only uncompressed .vol/.ted; keep already-compressed .zip stored.
                comp = zipfile.ZIP_STORED if src.suffix.lower() == ".zip" else zipfile.ZIP_DEFLATED
                zf.write(src, arcname=rel, compress_type=comp)
            zf.writestr("assets-manifest.json", manifest_text, compress_type=zipfile.ZIP_DEFLATED)
        zip_mb = args.out.stat().st_size / (1024 * 1024)
        print(f"Wrote {args.out} ({zip_mb:.1f} MiB, {len(items)} archives, largest entry {largest_rel}: {largest_mb:.1f} MiB)")
        print(f'Upload to GitHub Release: gh release create stock-t1-base "{args.out}" --title "Stock Tribes 1 Assets" --notes "Stock base pack for GitHub Pages"')

    if largest_mb >= 100:
        print(f"Warning: largest file ({largest_rel}) is {largest_mb:.1f} MiB (>= 100 MiB).", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
