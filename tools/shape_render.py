"""Малює моделі Vintage Story в ізометрії разом із текстурами: лише для превʼю й перевірки очима."""
import json
import math
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image

ASSETS = Path(__file__).resolve().parent.parent / "src" / "WarhammerOldWorld" / "assets" / "wholdworld"
CORNERS = {  # лівий верхній, правий верхній, лівий нижній кут грані (0 = from, 1 = to)
    "north": ((1, 1, 0), (0, 1, 0), (1, 0, 0)), "south": ((0, 1, 1), (1, 1, 1), (0, 0, 1)),
    "west": ((0, 1, 0), (0, 1, 1), (0, 0, 0)), "east": ((1, 1, 1), (1, 1, 0), (1, 0, 1)),
    "up": ((0, 1, 0), (1, 1, 0), (0, 1, 1)), "down": ((0, 0, 1), (1, 0, 1), (0, 0, 0)),
}
SHADE = {"up": 1.0, "south": 0.86, "east": 0.68, "west": 0.7, "north": 0.6, "down": 0.45}


@lru_cache(None)
def texture(path: str) -> np.ndarray:
    return np.asarray(Image.open(ASSETS / "textures" / f"{path.split(':')[-1]}.png").convert("RGBA")).astype(float)


def rotation(x: float, y: float, z: float) -> np.ndarray:
    (cx, sx), (cy, sy), (cz, sz) = ((math.cos(math.radians(a)), math.sin(math.radians(a))) for a in (x, y, z))
    return np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]) @ np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])


class Scene:
    """Полотно з буфером глибини. Камера дивиться з південного сходу згори."""

    def __init__(self, width: int, height: int, scale: float, center=(0.5, 0.5, 0.5), background=(38, 36, 42)):
        self.color = np.empty((height, width, 3))
        self.color[:] = background
        self.depth = np.full((height, width), -1e9)
        self.scale, self.center = scale, np.array(center, float)
        view = rotation(30, 0, 0) @ rotation(0, -35, 0)
        self.view = view

    def project(self, point: np.ndarray) -> np.ndarray:
        x, y, z = self.view @ (point - self.center)
        height, width = self.depth.shape
        return np.array([width / 2 + x * self.scale, height / 2 - y * self.scale, z])

    def quad(self, a, b, c, image: np.ndarray, uv, turn: int, shade: float) -> None:
        a, b, c = (self.project(np.asarray(p, float)) for p in (a, b, c))
        across, down = b - a, c - a
        det = across[0] * down[1] - across[1] * down[0]
        if det <= 1e-6:
            return
        points = np.array([a, b, c, b + down])
        x1, y1 = np.maximum(np.floor(points[:, :2].min(0)).astype(int), 0)
        x2, y2 = np.ceil(points[:, :2].max(0)).astype(int) + 1
        height, width = self.depth.shape
        x2, y2 = min(x2, width), min(y2, height)
        if x1 >= x2 or y1 >= y2:
            return
        px, py = np.meshgrid(np.arange(x1, x2) + 0.5 - a[0], np.arange(y1, y2) + 0.5 - a[1])
        u, v = (px * down[1] - py * down[0]) / det, (py * across[0] - px * across[1]) / det
        z = a[2] + u * across[2] + v * down[2]
        inside = (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1) & (z > self.depth[y1:y2, x1:x2])
        for _ in range(turn // 90):
            u, v = v, 1 - u
        size = image.shape[0]
        s = np.clip((uv[0] + (uv[2] - uv[0]) * u) / 16 * size, 0, size - 1).astype(int)
        t = np.clip((uv[1] + (uv[3] - uv[1]) * v) / 16 * size, 0, size - 1).astype(int)
        texels = image[t, s]
        inside &= texels[..., 3] > 20
        self.color[y1:y2, x1:x2][inside] = np.minimum(texels[..., :3][inside] * shade, 255)
        self.depth[y1:y2, x1:x2][inside] = z[inside]

    def shape(self, name: str, position=(0, 0, 0), rotate: float = 0, textures: dict[str, str] | None = None) -> "Scene":
        shape = json.loads((ASSETS / "shapes" / f"{name}.json").read_text(encoding="utf-8"))
        table, spin = shape["textures"] | (textures or {}), rotation(0, rotate, 0)

        def element(e: dict, matrix: np.ndarray, offset: np.ndarray) -> None:
            low, high = np.array(e["from"], float), np.array(e["to"], float)
            origin = np.array(e.get("rotationOrigin", (0, 0, 0)), float)
            turn = matrix @ rotation(e.get("rotationX", 0), e.get("rotationY", 0), e.get("rotationZ", 0))
            place = lambda p: spin @ ((turn @ (p - origin) + matrix @ origin + offset) / 16 - 0.5) + 0.5 + position
            for side, face in e.get("faces", {}).items():
                if face.get("enabled", True):
                    a, b, c = (place(np.where(corner, high, low)) for corner in CORNERS[side])
                    normal = np.cross(c - a, b - a)
                    normal /= np.linalg.norm(normal) or 1
                    light = 1.12 if face.get("glow") else 0.72 + 0.28 * normal[1] + 0.12 * normal[2] - 0.08 * normal[0]
                    self.quad(a, b, c, texture(table[face["texture"][1:]]), face["uv"], face.get("rotation", 0), light)
            for child in e.get("children", ()):
                element(child, turn, offset + matrix @ origin - turn @ origin + turn @ low)

        for e in shape["elements"]:
            element(e, np.eye(3), np.zeros(3))
        return self

    def cube(self, path: str, position=(0, 0, 0)) -> "Scene":
        base = np.array(position, float)
        for side in ("up", "south", "east"):
            a, b, c = (base + corner for corner in CORNERS[side])
            self.quad(a, b, c, texture(path), (0, 0, 16, 16), 0, SHADE[side])
        return self

    def image(self) -> Image.Image:
        return Image.fromarray(np.clip(self.color, 0, 255).astype("uint8"), "RGB")
