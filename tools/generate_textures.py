#!/usr/bin/env python3
"""Процедурний генератор текстур предметів 16x16.

Пише PNG лише стандартною бібліотекою (zlib, struct), тому Pillow не потрібен.
Результат детермінований: повторний запуск дає ті самі байти.
"""
import random
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SIZE = 16
GRAIN = 7  # найбільше відхилення яскравості пікселя

# Приглушена палітра Vintage Story: символ пікселя -> RGB. Крапка це прозорість.
PALETTE = {
    "k": (46, 36, 28),     # темний контур
    "l": (92, 66, 44),     # шкіра
    "L": (122, 90, 60),    # шкіра на світлі
    "b": (120, 88, 48),    # бронза в тіні
    "B": (158, 120, 68),   # бронза
    "H": (194, 160, 104),  # бронза на світлі
    "g": (92, 104, 100),   # скло в тіні
    "G": (138, 150, 142),  # скло
    "W": (184, 190, 178),  # відблиск скла
    "r": (70, 20, 22),     # кров у тіні
    "R": (104, 30, 30),    # кров
    "P": (134, 48, 42),    # кров на світлі
    "c": (112, 88, 62),    # корок
    "C": (146, 118, 84),   # корок на світлі
}

TEXTURES = {
    "src/FactionEmpire/assets/whempire/textures/item/sigmar_talisman.png": """
.....lLLLLl.....
...lL......Ll...
..l..........l..
..l..........l..
...l........l...
....l......l....
.....lk..kl.....
..kkkkkBBkkkkk..
..kHHHHHHHHBbk..
..kHBBBBBBBBbk..
..kBBbbBBbbbbk..
..kkkkkBbkkkkk..
......kHbk......
......kBbk......
......kBbk......
......kkkk......
""",
    "src/FactionSylvania/assets/whsylvania/textures/item/cursed_blood_vial.png": """
......kkkk......
......kCck......
......kCck......
.....kkkkkk.....
......kWgk......
......kGgk......
.....kWGggk.....
....kWG..ggk....
....kWPRRrgk....
...kWPRRRRrgk...
...kGPRRRRrgk...
...kGRRPRRrgk...
...kGRRRRrrgk...
....kGRRrrgk....
.....kggggk.....
......kkkk......
""",
}


def render(art: str, seed: str) -> list[list[tuple[int, int, int, int]]]:
    rows = art.split()
    if len(rows) != SIZE or any(len(row) != SIZE for row in rows):
        raise ValueError(f"{seed}: малюнок має бути {SIZE}x{SIZE}")
    rng = random.Random(seed)
    pixels = []
    for row in rows:
        line = []
        for symbol in row:
            if symbol == ".":
                line.append((0, 0, 0, 0))
                continue
            grain = rng.randint(-GRAIN, GRAIN)
            line.append((*(max(0, min(255, channel + grain)) for channel in PALETTE[symbol]), 255))
        pixels.append(line)
    return pixels


def encode_png(pixels: list[list[tuple[int, int, int, int]]]) -> bytes:
    def chunk(kind: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", len(pixels[0]), len(pixels), 8, 6, 0, 0, 0)  # 8 біт, RGBA
    raw = b"".join(b"\0" + bytes(channel for pixel in row for channel in pixel) for row in pixels)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def main() -> int:
    for relative, art in TEXTURES.items():
        target = ROOT / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(encode_png(render(art, target.stem)))
        print(f"OK  {relative}")
    print(f"Згенеровано текстур: {len(TEXTURES)}")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
