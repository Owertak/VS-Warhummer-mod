"""Текстури 64×64 однієї культури. Мурування й шум беремо з settlement_textures, тож шви замикаються."""
import numpy as np

import settlement_textures as paint
from settlement_textures import SIZE, X, Y, blend, boards, crushed, motif, noise, rgb, stones

from .table import Culture


def emblem(name: str, size: int) -> np.ndarray:
    """Маска знака культури посередині картинки."""
    from PIL import Image
    mark = Image.fromarray((motif(name) * 255).astype("uint8")).resize((size, size), Image.Resampling.BOX)
    out = np.zeros((SIZE, SIZE))
    start = (SIZE - size) // 2
    out[start:start + size, start:start + size] = np.asarray(mark, float) / 255
    return out


def lit_edges(image: np.ndarray, mask: np.ndarray, strength: float = 0.28) -> np.ndarray:
    """Рельєф: світлий край згори, темний знизу."""
    up, down = mask & ~np.roll(mask, 2, 0), mask & ~np.roll(mask, -2, 0)
    return np.clip(image * (1 + strength * up[..., None] - strength * down[..., None]), 0, 255)


def carpet(c: Culture, seed: str) -> np.ndarray:
    main, mark = rgb(c.cloth[0]), rgb(c.cloth[1])
    dx, dy = np.abs(np.asarray(X) - 15.5), np.abs(np.asarray(Y) - 15.5)
    if c.weave == "stripes":
        pattern = (np.floor(np.asarray(Y) / 3) % 3 == 0)
    elif c.weave == "checks":
        pattern = (np.floor(np.asarray(X) / 5) + np.floor(np.asarray(Y) / 5)) % 2 == 0
    elif c.weave == "rings":
        pattern = np.floor(np.hypot(dx, dy) / 3) % 2 == 0
    elif c.weave == "fur":
        pattern = noise(seed + "fur", 16) > 0.55
    else:
        pattern = np.floor((dx + dy) / 4) % 2 == 0
    out = np.where(pattern[..., None], main, crushed(c.cloth[0], 0.68))
    border = (dx > 12) | (dy > 12)
    out = np.where(border[..., None], mark, out)
    return np.where(((dx > 13.5) | (dy > 13.5))[..., None], crushed(c.cloth[0], 0.5), out)


def door(c: Culture, seed: str) -> np.ndarray:
    out = boards(seed, c.wood[0], c.wood[1], 8, nails=True, vary=0.08, upright=True)
    dx, dy = np.abs(np.asarray(X) - 15.5), np.abs(np.asarray(Y) - 15.5)
    frame = ((dx > 10) & (dx < 12.5)) | ((dy > 11) & (dy < 13.5)) | (dy < 1.2)
    out = np.where(frame[..., None], crushed(c.wood[0], 0.72), out)
    out = lit_edges(out, frame)
    bands = (np.abs(np.asarray(Y) - 5) < 1.4) | (np.abs(np.asarray(Y) - 26.5) < 1.4)
    out = np.where(bands[..., None], rgb(c.metal[0]), out)
    out = lit_edges(out, bands)
    return blend(out, rgb(c.accent), emblem(c.motif, 22) * 0.9)


def metal(c: Culture, seed: str) -> np.ndarray:
    out = np.ones((SIZE, SIZE, 3)) * rgb(c.metal[0]) * (0.86 + 0.28 * noise(seed, 5))[..., None]
    seam = (np.floor(np.asarray(Y)) % 16 == 0)
    rivet = (np.floor(np.asarray(X)) % 8 == 3) & (np.floor(np.asarray(Y)) % 16 == 2)
    out = np.where(seam[..., None], rgb(c.metal[1]), out)
    return np.where(rivet[..., None], np.clip(rgb(c.metal[0]) * 1.45, 0, 255), out)


def carved(image: np.ndarray, c: Culture, size: int = 40) -> np.ndarray:
    """Рама зі знаком культури, врізана в матеріал."""
    dx, dy = np.abs(np.asarray(X) - 15.5), np.abs(np.asarray(Y) - 15.5)
    rim = (np.maximum(dx, dy) > 11.5) & (np.maximum(dx, dy) < 13.5)
    out = np.clip(image * np.where(rim, 0.66, 1)[..., None], 0, 255)
    mask = emblem(c.motif, size)
    solid = mask > 0.5
    return lit_edges(np.clip(out * (1 - 0.34 * mask)[..., None], 0, 255), solid, 0.42)


def culture_textures(c: Culture) -> dict[str, np.ndarray]:
    seed = lambda part: f"culture/{c.id}/{part}"
    draw = lambda part, kind, colors: paint.pattern(kind, seed(part), colors[0], colors[1])
    wall = draw("wall", c.masonry, c.stone)
    planks = boards(seed("planks"), c.wood[0], c.wood[1], 8, vary=0.1)
    roof_kind = "shingle" if c.id in ("bretonnia", "vampire", "kislev", "wood_elves") else "tile" if c.id in ("empire", "southern") else "slate"
    out = {"wall": wall, "plinth": stones(seed("plinth"), c.base[0], c.base[1], [16, 16], (24, 32), vary=0.08, relief=0.3, chips=0.05),
           "planks": planks, "wood": boards(seed("wood"), crushed(c.wood[0], 1.08), c.wood[1], 16, nails=False, vary=0.05, upright=True),
           "metal": metal(c, seed("metal")), "door": door(c, seed("door")), "rug": carpet(c, seed("rug"))}

    damp = np.clip(noise(seed("damp"), 5) - 0.48, 0, 1) * 2.2
    cracked = blend(wall, crushed(c.stone[1], 0.75), damp * 0.8)
    crack = np.abs(noise(seed("crack"), 6) - 0.5) < 0.018
    out["wall_worn"] = np.where(crack[..., None], crushed(c.stone[1], 0.5), cracked)
    out["wall_carved"] = carved(stones(seed("carved"), crushed(c.stone[0], 1.06), c.stone[1], [32], (32, 32), vary=0.03, relief=0.25, chips=0.02, shift=False), c)

    lattice = (np.floor((np.asarray(X) + np.asarray(Y)) / 8) + np.floor((np.asarray(X) - np.asarray(Y)) / 8)) % 2 == 0
    alt = np.where(lattice[..., None], wall, np.clip(wall * 0.72 + rgb(c.roof[0]) * 0.28, 0, 255))
    out["wall_alt"] = lit_edges(alt, lattice, 0.2)
    u, v = np.asarray(X), np.asarray(Y)
    timber = (u < 4) | (u > 27) | (v < 4) | (v > 27) | (np.abs(u - v) < 2.4) | ((c.weave in ("diamond", "rings")) & (np.abs(u + v - 31) < 2.4))
    plaster = np.ones((SIZE, SIZE, 3)) * np.clip(rgb(c.stone[0]) * 1.08, 0, 255) * (0.95 + 0.1 * noise(seed("plaster"), 8))[..., None]
    out["wall_brace"] = lit_edges(np.where(timber[..., None], out["wood"], plaster), timber)

    tile = (np.floor(u / 8) + np.floor(v / 8)) % 2 == 0
    grout = (np.floor(u) % 8 == 0) | (np.floor(v) % 8 == 0)
    floor = np.where(tile[..., None], rgb(c.base[0]), crushed(c.base[0], 0.72)) * (0.92 + 0.16 * noise(seed("tile"), 8))[..., None]
    out["floor_tile"] = np.where(grout[..., None], rgb(c.base[1]), np.clip(floor, 0, 255))
    inlay = (np.abs(u - 15.5) + np.abs(v - 15.5) < 13) & (np.abs(u - 15.5) + np.abs(v - 15.5) > 9)
    star = emblem(c.motif, 24)
    out["floor_inlay"] = blend(np.where(inlay[..., None], rgb(c.accent), out["floor_tile"]), rgb(c.cloth[0]), star * 0.92)

    out["beam"] = lit_edges(np.where(((v < 6) | (v > 25))[..., None], out["metal"], out["wood"]), (v < 6) | (v > 25))
    for i, colors in enumerate((c.roof, *c.roof_alt)):
        out["roof" if i == 0 else f"roof_alt{i}"] = draw("roof", roof_kind, colors)
    mould = (np.abs(u - 15.5) < 11) & (np.abs(v - 15.5) < 12) & ~((np.abs(u - 15.5) < 8.5) & (np.abs(v - 15.5) < 9.5))
    out["panel"] = lit_edges(np.clip(out["wood"] * np.where(mould, 0.7, 1)[..., None], 0, 255), mould, 0.4)
    rafters = (np.floor(u / 2) % 8 < 2) | (np.floor(v / 2) % 8 < 2)
    out["ceiling"] = lit_edges(np.where(rafters[..., None], crushed(c.wood[0], 0.7), planks), rafters)
    out["trim"] = carved(stones(seed("trim"), crushed(c.stone[0], 1.12), c.stone[1], [5, 22, 5], (32, 32), vary=0.02, relief=0.2, chips=0.02, shift=False), c, 30)
    out["carved"] = carved(out["wood"], c, 36)
    out["window"] = paint.window(seed("window"), c.glass[0], c.glass[1])
    out["crest"] = paint.flag(seed("crest"), c.cloth[0], c.cloth[1], motif(c.motif), None)
    banner = paint.flag(seed("tapestry"), c.cloth[0], c.accent, motif(c.motif), c.cloth[1])
    stripe = (np.abs(u - 3) < 1.5) | (np.abs(u - 28) < 1.5) | (v > 28)
    out["tapestry"] = np.where(stripe[..., None], rgb(c.accent), banner)
    fold = 0.86 + 0.14 * np.cos(u * np.pi / 5)
    blanket = np.ones((SIZE, SIZE, 3)) * rgb(c.cloth[0]) * fold[..., None]
    out["blanket"] = np.where(((v > 3) & (v < 7))[..., None], rgb(c.cloth[1]), blanket)
    brick = stones(seed("hearth"), crushed(c.roof[0], 0.85), c.stone[1], [6, 6, 6, 7, 7], (12, 16), vary=0.16, relief=0.25, chips=0.05)
    soot = np.clip(1 - np.asarray(Y) / 20, 0, 1) * 0.55
    out["hearth"] = blend(brick, (24, 20, 18), soot)
    return out
