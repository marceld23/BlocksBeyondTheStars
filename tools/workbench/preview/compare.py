# /// script
# dependencies = ["pillow"]
# ///
"""Two runs of the preview group "buildings" side by side: per scene a row of the first run and below it the same views of the second.

  uv run --no-project --with pillow python tools/workbench/preview/compare.py <before> <after> [scene ...]

<before> and <after> are the folders of two runs (artifacts/previews/<who>) or any folder with pictures and their index.tsv. Without scenes:
all that <after> has. The sheets go into <after> as compare.jpg (more than three scenes: compare_1.jpg ...), and the change of the vertex and
collider counts is printed for every graphics level both runs have.
"""
import fnmatch
import pathlib
import sys

from PIL import Image
from sheets import cell, font

SIZE = (800, 450)
PER_PAGE = 3


def pictures(run):
    """(scene, view) -> file, from the run's folder or from the folder "buildings" in it."""
    index = run / "index.tsv" if (run / "index.tsv").exists() else run / "buildings" / "index.tsv"
    lines = [line.split("\t") for line in index.read_text(encoding="utf-8").splitlines()]
    return {(scene, view): index.parent / file for file, scene, view in lines if (index.parent / file).exists()}


def counts(run):
    """(scene, level) -> (vertices, collider triangles)."""
    if not (run / "counts.tsv").exists():
        return {}
    lines = [line.split("\t") for line in (run / "counts.tsv").read_text(encoding="utf-8").splitlines()[1:]]
    return {(f[0], f[1]): (int(f[4]), int(f[6])) for f in lines}


def change(old, new):
    return f"{old} -> {new} ({(new - old) / old:+.0%})" if old else f"{old} -> {new}"


def sheet(target, scenes, before, after):
    views = [[v for s, v in after if s == scene] for scene in scenes]
    out = Image.new("RGB", (max(map(len, views)) * (SIZE[0] + 6), len(scenes) * 2 * (SIZE[1] + 6)), (40, 44, 56))
    f = font(22)
    for i, scene in enumerate(scenes):
        for x, view in enumerate(views[i]):
            for y, (name, run) in enumerate((("before", before), ("after", after))):
                if (scene, view) in run:
                    cell(out, (x * (SIZE[0] + 6), (2 * i + y) * (SIZE[1] + 6)), SIZE, run[scene, view], f"{scene} - {view} - {name}", f)
    out.save(target, quality=90)
    print(target)


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    first, second = (pathlib.Path(p) for p in sys.argv[1:3])
    wanted = sys.argv[3:] or ["*"]
    before, after = pictures(first), pictures(second)
    scenes = [s for s in dict.fromkeys(scene for scene, _ in after) if any(fnmatch.fnmatch(s, w) for w in wanted)]
    for scene in (s for s in scenes if not any(b == s for b, _ in before)):
        print(f"{scene}: not in {first}")
    for old in second.glob("compare*.jpg"):
        old.unlink()
    pages = [scenes[i:i + PER_PAGE] for i in range(0, len(scenes), PER_PAGE)]
    for number, page in enumerate(pages, 1):
        sheet(second / f"compare{'' if len(pages) == 1 else f'_{number}'}.jpg", page, before, after)
    old, new = counts(first), counts(second)
    for scene, level in (k for k in new if k in old and k[0] in scenes):
        a, b = old[scene, level], new[scene, level]
        print(f"{scene} {level}: vertices {change(a[0], b[0])}, collider triangles {change(a[1], b[1])}")
    return 0 if scenes else 1


if __name__ == "__main__":
    sys.exit(main())