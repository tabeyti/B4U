"""Refactor a C# project (or any folder) by replacing all occurrences of an
old name with a new name, preserving the casing style of each occurrence.

The original project is never touched: it is copied to a temp directory,
the rename is performed on the copy, then the copy is zipped and placed
inside the original project folder (or wherever --out points).

Usage:
    python scripts/zip_b4u.py -p <project_path> -o <old_name> -n <new_name> [--out DIR] [--file-list FILE]

Example:
    python scripts/zip_b4u.py -p C:\\src\\BaconBit -o BaconBit -n Ham
    -> produces C:\\src\\BaconBit\\Ham.zip

    python scripts/zip_b4u.py -p C:\\src\\BaconBit -o BaconBit -n Ham --file-list files.txt
    -> produces C:\\src\\BaconBit\\Ham.zip containing only the listed files

Exclusions
----------
Two pattern lists below control what gets dropped:

  COPY_EXCLUDES     - never copied into the staging area (saves time, never
                      reaches the zip). Use for build output, IDE caches,
                      VCS metadata, etc.
  ARCHIVE_EXCLUDES  - copied into staging (so the rename pass still touches
                      them) but stripped before the zip is written. Use when
                      a file needs to be renamed/rewritten in place but you
                      don't want it shipped in the artifact.

Pattern syntax is fnmatch-style globs, matched against:
  - the basename of any file or directory (so "bin" matches every bin/ folder)
  - the full posix path relative to the project root (so "src/legacy/**"
    targets one specific subtree)
"""

import argparse
import fnmatch
import re
import shutil
import sys
import tempfile
import zipfile
from pathlib import Path

# ---------------------------------------------------------------------------
# Exclusion config — edit these to taste.
# ---------------------------------------------------------------------------

COPY_EXCLUDES = [
    # VCS / IDE
    ".git", ".vs", ".idea", ".vscode", ".github",
    # .NET build output
    "bin", "obj",
    # Docs aren't needed
    "docs",
    # Seeding stuffs
    ".*-seeding",
    # Other dev artifacts
    "site", "_site", ".scratch", "_docs",
    "artifacts", "infra", "tmp", ".localappdata",
    "__pycache__", ".dotnet-home", "tmp",
    "*.user",
    # Dependencies / test output
    "node_modules", "TestResults",
]

ARCHIVE_EXCLUDES = [
    # e.g. "secrets.local.json", "src/Sandbox/**"
]

# File extensions we treat as binary and never rewrite content for.
BINARY_EXTS = {
    ".dll", ".exe", ".pdb", ".so", ".dylib", ".lib", ".a", ".o", ".obj",
    ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".ico", ".tif", ".tiff",
    ".pdf", ".zip", ".7z", ".rar", ".gz", ".tar",
    ".mp3", ".mp4", ".wav", ".avi", ".mov",
    ".ttf", ".otf", ".woff", ".woff2",
    ".snk", ".pfx", ".ilk", ".exp"
}


# ---------------------------------------------------------------------------
# Pattern matching
# ---------------------------------------------------------------------------

def matches_any(rel_path: Path, patterns) -> bool:
    """True if `rel_path` (relative to project root) matches any pattern.

    A pattern matches when it hits the basename, the full posix path, or any
    ancestor segment — so bare names like "bin" exclude every bin/ folder
    anywhere in the tree, while "src/legacy/**" pins one subtree.
    """
    if not patterns:
        return False
    posix = rel_path.as_posix()
    for pat in patterns:
        pat = pat.rstrip("/\\")
        if fnmatch.fnmatch(rel_path.name, pat):
            return True
        if fnmatch.fnmatch(posix, pat):
            return True
        for part in rel_path.parts[:-1]:
            if fnmatch.fnmatch(part, pat):
                return True
    return False


def is_binary_path(path: Path) -> bool:
    """True when `path` looks like a binary file we should not stage or rewrite."""
    return path.suffix.lower() in BINARY_EXTS


def make_copy_ignore(src_root: Path, patterns):
    """Return an `ignore` callback for shutil.copytree that drops `patterns`."""
    src_root = src_root.resolve()

    def ignore(dirpath, names):
        here = Path(dirpath).resolve()
        try:
            rel_here = here.relative_to(src_root)
        except ValueError:
            rel_here = Path(".")
        skip = set()
        for n in names:
            rel = rel_here / n if str(rel_here) != "." else Path(n)
            if matches_any(rel, patterns):
                skip.add(n)
                continue
            if (here / n).is_file() and is_binary_path(rel):
                skip.add(n)
        return skip

    return ignore


# ---------------------------------------------------------------------------
# Casing-aware replacement
# ---------------------------------------------------------------------------

def style_of(token: str) -> str:
    if token.isupper():
        return "upper"
    if token.islower():
        return "lower"
    if token[0].islower():
        return "camel"
    return "pascal"


def apply_style(new_name: str, style: str) -> str:
    if style == "upper":
        return new_name.upper()
    if style == "lower":
        return new_name.lower()
    if style == "camel":
        return new_name[0].lower() + new_name[1:]
    return new_name


def make_replacer(old: str, new: str):
    pattern = re.compile(re.escape(old), re.IGNORECASE)

    def repl(match: re.Match) -> str:
        return apply_style(new, style_of(match.group(0)))

    return pattern, repl


# ---------------------------------------------------------------------------
# File / path mutation passes
# ---------------------------------------------------------------------------

def rewrite_file(path: Path, pattern: re.Pattern, repl) -> bool:
    if is_binary_path(path):
        return False
    try:
        original = path.read_text(encoding="utf-8")
    except (UnicodeDecodeError, OSError):
        return False
    updated = pattern.sub(repl, original)
    if updated == original:
        return False
    try:
        path.write_text(updated, encoding="utf-8")
    except PermissionError as exc:
        print(f"  ! warn: could not update {path}: {exc}", file=sys.stderr)
        return False
    except OSError as exc:
        print(f"  ! warn: could not update {path}: {exc}", file=sys.stderr)
        return False
    return True


def rewrite_tree(root: Path, pattern: re.Pattern, repl) -> int:
    changed = 0
    for p in root.rglob("*"):
        if p.is_file() and rewrite_file(p, pattern, repl):
            changed += 1
    return changed


def rename_paths(root: Path, pattern: re.Pattern, repl) -> int:
    """Rename files/dirs whose names contain `old`. Bottom-up to keep paths valid."""
    renamed = 0
    all_paths = sorted(root.rglob("*"), key=lambda p: len(p.parts), reverse=True)
    for p in all_paths:
        new_name = pattern.sub(repl, p.name)
        if new_name == p.name:
            continue
        target = p.with_name(new_name)
        if target.exists():
            print(f"  ! skip rename, target exists: {target}", file=sys.stderr)
            continue
        p.rename(target)
        renamed += 1
    return renamed


# ---------------------------------------------------------------------------
# Archive
# ---------------------------------------------------------------------------

def read_file_list(file_list_path: Path, src_root: Path) -> list[Path]:
    """Read newline-delimited files and return paths relative to `src_root`."""
    try:
        lines = file_list_path.read_text(encoding="utf-8-sig").splitlines()
    except OSError as exc:
        raise ValueError(f"could not read file list {file_list_path}: {exc}") from exc

    rel_paths: list[Path] = []
    seen: set[str] = set()
    for line_number, raw in enumerate(lines, start=1):
        value = raw.strip().strip('"')
        if not value:
            continue

        candidate = Path(value)
        if not candidate.is_absolute():
            candidate = src_root / candidate

        try:
            rel = candidate.resolve().relative_to(src_root)
        except ValueError as exc:
            raise ValueError(
                f"file list entry {line_number} is outside project root: {value}"
            ) from exc

        source_file = src_root / rel
        if not source_file.is_file():
            raise ValueError(f"file list entry {line_number} is not a file: {value}")

        key = rel.as_posix().lower()
        if key not in seen:
            rel_paths.append(rel)
            seen.add(key)

    return rel_paths


def renamed_relative_path(rel_path: Path, pattern: re.Pattern, repl) -> Path:
    """Apply the path rename rule to each relative path segment."""
    return Path(*(pattern.sub(repl, part) for part in rel_path.parts))


def validate_included_files(staged: Path, include_files: set[str], archive_excludes) -> list[str]:
    """Return listed archive paths that cannot be written."""
    missing: list[str] = []
    for rel_posix in sorted(include_files):
        rel = Path(rel_posix)
        if matches_any(rel, archive_excludes) or not (staged / rel).is_file():
            missing.append(rel_posix)
    return missing


def write_zip(staged: Path, zip_path: Path, archive_excludes, include_files: set[str] | None = None) -> int:
    """Zip the contents of `staged` into `zip_path`, flat (no wrapping folder).

    Returns the number of files written.
    """
    written = 0
    include_lookup = {rel.lower() for rel in include_files} if include_files is not None else None
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as zf:
        for p in staged.rglob("*"):
            if not p.is_file():
                continue
            rel = p.relative_to(staged)
            if matches_any(rel, archive_excludes):
                continue
            if include_lookup is not None and rel.as_posix().lower() not in include_lookup:
                continue
            zf.write(p, arcname=rel.as_posix())
            written += 1
    return written


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

def main() -> int:
    ap = argparse.ArgumentParser(
        description=__doc__,
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    ap.add_argument("-p", dest="project_path", required=True, type=Path,
                    help="Path to the project folder to rename")
    ap.add_argument("-o", dest="old_name", required=True,
                    help="Existing project name (e.g. BaconBit)")
    ap.add_argument("-n", dest="new_name", required=True,
                    help="Replacement project name (e.g. Ham)")
    ap.add_argument("--out_dir", dest="out", type=Path, default=None,
                    help="Directory to write the zip into (default: inside project_path)")
    ap.add_argument("--file-list", dest="file_list", type=Path, default=None,
                    help="Newline-delimited list of files to include in the zip after renaming")
    args = ap.parse_args()

    src: Path = args.project_path.resolve()
    if not src.is_dir():
        print(f"error: {src} is not a directory", file=sys.stderr)
        return 2

    out_dir: Path = (args.out or src).resolve()
    out_dir.mkdir(parents=True, exist_ok=True)

    pattern, repl = make_replacer(args.old_name, args.new_name)
    include_files: set[str] | None = None
    if args.file_list is not None:
        try:
            selected_files = read_file_list(args.file_list.resolve(), src)
        except ValueError as exc:
            print(f"error: {exc}", file=sys.stderr)
            return 2

        include_files = {
            renamed_relative_path(rel, pattern, repl).as_posix()
            for rel in selected_files
        }
        if not include_files:
            print(f"error: file list contains no files: {args.file_list}", file=sys.stderr)
            return 2

        print(f"Using file list: {args.file_list.resolve()} ({len(include_files)} file(s))")

    with tempfile.TemporaryDirectory(prefix="rename_project_") as tmp:
        staged = Path(tmp) / src.name
        print(f"Copying {src} -> {staged}")
        shutil.copytree(
            src, staged, symlinks=False,
            ignore=make_copy_ignore(src, COPY_EXCLUDES),
        )

        print("Rewriting file contents...")
        changed = rewrite_tree(staged, pattern, repl)
        print(f"  {changed} file(s) updated")

        print("Renaming files and directories...")
        renamed = rename_paths(staged, pattern, repl)
        print(f"  {renamed} path(s) renamed")

        zip_path = out_dir / f"{args.new_name}.zip"
        if zip_path.exists():
            zip_path.unlink()

        if include_files is not None:
            missing = validate_included_files(staged, include_files, ARCHIVE_EXCLUDES)
            if missing:
                print("error: listed file(s) are missing from the staged project after rename:", file=sys.stderr)
                for rel in missing:
                    print(f"  {rel}", file=sys.stderr)
                return 2

        print(f"Zipping -> {zip_path}")
        count = write_zip(staged, zip_path, ARCHIVE_EXCLUDES, include_files)
        print(f"  {count} file(s) archived")

    print(f"Done: {zip_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
