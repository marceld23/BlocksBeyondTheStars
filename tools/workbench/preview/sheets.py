# /// script
# dependencies = ["pillow"]
# ///
"""Contact sheets of a preview run: every folder with an index.tsv becomes <folder>.jpg beside it (more than 30 rows: _1, _2 ...).

index.tsv: file <tab> row label <tab> column label. Ships: a row per hull, a column per view. Film: four pictures per row, in order.
"""
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont


def font(size):
    for name in ("segoeuib.ttf", "arialbd.ttf", "DejaVuSans-Bold.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default(size)


def cell(sheet, at, size, picture, text, f):
    img = Image.open(picture).convert("RGB")
    img.thumbnail(size, Image.LANCZOS)
    sheet.paste(img, at)
    draw = ImageDraw.Draw(sheet)
    box = draw.textbbox((at[0] + 10, at[1] + 8), text, font=f)
    draw.rectangle((box[0] - 6, box[1] - 4, box[2] + 6, box[3] + 5), fill=(8, 12, 24))
    draw.text((at[0] + 10, at[1] + 8), text, font=f, fill=(255, 214, 120))


def sheet(folder):
    entries = {}
    for line in (folder / "index.tsv").read_text(encoding="utf-8").splitlines():
        file, row, column = line.split("\t")
        if (folder / file).exists():
            entries[file] = (row, column)  # a repeated run replaces its picture
    if not entries:
        return
    film = folder.name.startswith("intro")
    first = Image.open(folder / next(iter(entries)))
    width = 640 if film else 800
    size = (width, round(width * first.height / first.width))
    if film:
        files = sorted(entries)
        rows = [[(f, entries[f][1]) for f in files[i:i + 4]] for i in range(0, len(files), 4)]
    else:
        views = [r for r, _ in entries.values()]
        names = sorted(dict.fromkeys(views), key=lambda r: views.count(r) == 1)  # a single picture (the menu) goes last
        rows = [[(f, f"{r} - {c}") for f, (r, c) in entries.items() if r == n] for n in names]
    per_page = 8 if film else 6
    f = font(22)
    pages = [rows[i:i + per_page] for i in range(0, len(rows), per_page)]
    for old in folder.parent.glob(folder.name + "_sheet*.jpg"):
        old.unlink()
    for number, page in enumerate(pages, 1):
        columns = max(len(r) for r in page)
        out = Image.new("RGB", (columns * (size[0] + 6), len(page) * (size[1] + 6)), (40, 44, 56))
        for y, row in enumerate(page):
            for x, (file, text) in enumerate(row):
                cell(out, (x * (size[0] + 6), y * (size[1] + 6)), size, folder / file, text, f)
        target = folder.parent / f"{folder.name}_sheet{'' if len(pages) == 1 else '_' + str(number)}.jpg"
        out.save(target, quality=90)
        print(target)


if __name__ == "__main__":
    for root in sys.argv[1:]:
        for index in sorted(pathlib.Path(root).rglob("index.tsv")):
            sheet(index.parent)
