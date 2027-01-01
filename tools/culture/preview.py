"""Контакт-листи пака: docs/previews/v033_assets_culture_1.png і _2.png. Запуск: python -m culture.preview із tools/."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

from shape_render import Scene

from . import shared
from .table import ARCHITECTURE, CUBES, CULTURES, FURNITURE, FUNCTIONAL, SIGNATURE

OUT = Path(__file__).resolve().parent.parent.parent / "docs" / "previews"
CELL, COLUMNS, LABEL = 112, 17, 26


def font(size: int):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "C:/Windows/Fonts/arial.ttf"):
        if Path(path).exists():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default(size)


def cell(kind: str, path: str) -> Image.Image:
    scene = Scene(CELL, CELL, 56, center=(0.5, 0.5, 0.5))
    if kind == "cube":
        scene.cube(path)
    else:
        # Високі деталі (статуї, брама) не повинні вилазити за клітинку.
        import json

        import settlement_blocks as sb
        elements = json.loads((sb.ASSETS / "shapes" / f"{path}.json").read_text(encoding="utf-8"))["elements"]
        flat = []
        def walk(items):
            for e in items:
                if e.get("faces"):
                    flat.append(e)
                walk(e.get("children", []))
        walk(elements)
        low, high = sb.extent(flat)
        size = max(high[i] - low[i] for i in range(3))
        scene = Scene(CELL, CELL, min(62, 76 * 16 / max(size, 16)), center=tuple((low[i] + high[i]) / 32 for i in range(3)))
        scene.shape(path)
    return scene.image()


def section(title: str, entries: list[tuple[str, str]]) -> Image.Image:
    rows = (len(entries) + COLUMNS - 1) // COLUMNS
    image = Image.new("RGB", (COLUMNS * CELL, LABEL + rows * CELL), (38, 36, 42))
    ImageDraw.Draw(image).text((8, 4), title, font=font(18), fill=(232, 214, 160))
    for i, (kind, path) in enumerate(entries):
        image.paste(cell(kind, path), (i % COLUMNS * CELL, LABEL + i // COLUMNS * CELL))
    return image


def culture_section(c) -> Image.Image:
    entries = [("cube", f"block/culture/{c.id}/{code}") for code, _, _ in CUBES]
    for code, _, _ in (*ARCHITECTURE, *FUNCTIONAL, *FURNITURE, *SIGNATURE[c.id]):
        entries.append(("shape", f"block/culture/{c.id}/{'bed_head' if code == 'bed' else code}"))
    return section(f"{c.uk} / {c.en}: {len(entries)}", entries)


def sheet(parts: list[Image.Image], name: str) -> None:
    image = Image.new("RGB", (COLUMNS * CELL, sum(p.height for p in parts)))
    y = 0
    for part in parts:
        image.paste(part, (0, y))
        y += part.height
    OUT.mkdir(parents=True, exist_ok=True)
    image.save(OUT / name, optimize=True)
    print(name, image.size)


def main() -> None:
    sheet([culture_section(c) for c in CULTURES[:6]], "v033_assets_culture_1.png")
    rows = [*shared.LOOT, *shared.STREET, *shared.SMALL]
    extra = [("shape", f"block/culture/shared/{row[0]}") for row in rows] + [("shape", f"block/culture/shared/bed_{row[0]}_head") for row in shared.BEDS]
    sheet([culture_section(c) for c in CULTURES[6:]] + [section(f"Спільний набір і тара для луту: {len(extra)}", extra)], "v033_assets_culture_2.png")


if __name__ == "__main__":
    main()
