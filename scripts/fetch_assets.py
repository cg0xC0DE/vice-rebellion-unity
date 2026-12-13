#!/usr/bin/env python3
"""Download and verify the Vice Rebellion Unity GitHub Release binary asset pack."""

from __future__ import annotations

import argparse
import hashlib
import pathlib
import sys
import tempfile
import urllib.error
import urllib.request
import zipfile

DEFAULT_URL = "https://github.com/cg0xC0DE/vice-rebellion-unity/releases/download/assets-v1/vice-rebellion-assets-v1.zip"
EXPECTED_SHA256 = "691cf780800f969017bf26b7c4f938460194e0353057d36c7f4a2f99a6087d04"


def compute_sha256(path: pathlib.Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest().lower()


def download_with_progress(url: str, dest: pathlib.Path) -> None:
    print(f"Downloading asset pack from:\n  {url}")
    req = urllib.request.Request(url, headers={"User-Agent": "vice-rebellion-unity-asset-fetcher/1.0"})
    try:
        with urllib.request.urlopen(req, timeout=60) as resp:
            total_hdr = resp.headers.get("Content-Length")
            total = int(total_hdr) if total_hdr and total_hdr.isdigit() else 0
            downloaded = 0
            last_pct = -1
            with dest.open("wb") as out:
                while True:
                    chunk = resp.read(256 * 1024)
                    if not chunk:
                        break
                    out.write(chunk)
                    downloaded += len(chunk)
                    if total > 0:
                        pct = int(downloaded * 100 / total)
                        if pct != last_pct and (pct % 5 == 0 or pct == 100):
                            print(f"\r  Progress: {pct:3d}% ({downloaded / 1048576:.1f} / {total / 1048576:.1f} MiB)", end="", flush=True)
                            last_pct = pct
                    else:
                        print(f"\r  Downloaded: {downloaded / 1048576:.1f} MiB", end="", flush=True)
            print()
    except urllib.error.HTTPError as exc:
        raise RuntimeError(
            f"HTTP {exc.code} downloading {url}. Ensure Release tag 'assets-v1' has 'vice-rebellion-assets-v1.zip' attached."
        ) from exc
    except urllib.error.URLError as exc:
        raise RuntimeError(f"Network error downloading {url}: {exc}") from exc


def safe_extract(zip_path: pathlib.Path, repo_root: pathlib.Path) -> int:
    root_resolved = repo_root.resolve()
    count = 0
    with zipfile.ZipFile(zip_path, "r") as zf:
        infos = zf.infolist()
        for info in infos:
            member = pathlib.PurePosixPath(info.filename)
            if member.is_absolute() or ".." in member.parts:
                raise RuntimeError(f"Unsafe path in archive: {info.filename}")
            target = (repo_root / pathlib.Path(*member.parts)).resolve()
            if target != root_resolved and root_resolved not in target.parents:
                raise RuntimeError(f"Path traversal blocked: {info.filename}")
        for info in infos:
            if info.is_dir():
                continue
            member = pathlib.PurePosixPath(info.filename)
            target = repo_root / pathlib.Path(*member.parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            with zf.open(info, "r") as src, target.open("wb") as dst:
                dst.write(src.read())
            count += 1
    return count


def main() -> int:
    parser = argparse.ArgumentParser(description="Fetch and extract Vice Rebellion Unity binary asset pack.")
    parser.add_argument("--url", default=DEFAULT_URL, help="Download URL for vice-rebellion-assets-v1.zip")
    parser.add_argument("--local-zip", type=pathlib.Path, default=None, help="Extract from an existing local zip instead of downloading")
    parser.add_argument("--target-dir", type=pathlib.Path, default=None, help="Override extraction root (defaults to repository root)")
    parser.add_argument("--skip-verify", action="store_true", help="Skip SHA-256 verification")
    args = parser.parse_args()

    repo_root = (args.target_dir or pathlib.Path(__file__).resolve().parents[1]).resolve()
    repo_root.mkdir(parents=True, exist_ok=True)

    if args.local_zip is not None:
        zip_path = args.local_zip.resolve()
        if not zip_path.is_file():
            print(f"ERROR: Local zip not found: {zip_path}", file=sys.stderr)
            return 2
        cleanup_tmp = False
        tmp_dir = None
    else:
        tmp_dir = tempfile.TemporaryDirectory(prefix="vice_assets_")
        zip_path = pathlib.Path(tmp_dir.name) / "vice-rebellion-assets-v1.zip"
        cleanup_tmp = True
        download_with_progress(args.url, zip_path)

    try:
        if not args.skip_verify:
            actual = compute_sha256(zip_path)
            if actual != EXPECTED_SHA256:
                print(
                    f"ERROR: SHA-256 mismatch!\n  expected: {EXPECTED_SHA256}\n  actual:   {actual}",
                    file=sys.stderr,
                )
                return 3
            print(f"SHA-256 verified: {actual}")

        extracted = safe_extract(zip_path, repo_root)
        print(f"Extracted {extracted} asset/meta files into {repo_root}")
        print("Done! Open this folder in Unity 6000.7.0f1 (open Assets/Scenes/ViceMiamiUltra.unity).")
        return 0
    finally:
        if cleanup_tmp and tmp_dir is not None:
            tmp_dir.cleanup()


if __name__ == "__main__":
    raise SystemExit(main())
