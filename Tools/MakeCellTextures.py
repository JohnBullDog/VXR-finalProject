"""
Seamless placeholder textures for the prison cell (the downloaded model's 8K textures weren't included):

    python Tools/MakeCellTextures.py      (numpy, Pillow)

Writes Assets/Environment/Cell/Textures/Cell_Wall_Color.png (stained painted concrete, 2 m per tile) and
Cell_FloorTile_Color.png (0.3 m square tiles with grout and grime, 1.2 m per tile). BlenderSource/export_cell.py
box-maps the walls/floor at 1 UV unit = 1 m, and VXR > Cell > Build Cell Scene sets the tiling.
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Environment", "Cell", "Textures")
N = 1024
rng = np.random.default_rng(4471)


def noise(n, scale, octaves=5, persistence=0.55):
    """Tileable fractal noise in 0..1 (random spectrum, wraps at the edges)."""
    out = np.zeros((n, n))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = int(scale * 2 ** o)
        g = rng.random((cells, cells))
        # bilinear upsample with wrap
        x = np.arange(n) * cells / n
        i0 = np.floor(x).astype(int) % cells; i1 = (i0 + 1) % cells; f = x - np.floor(x)
        f = f * f * (3 - 2 * f)
        rows = g[i0][:, i0] * (1 - f)[None, :] + g[i0][:, i1] * f[None, :]
        rows1 = g[i1][:, i0] * (1 - f)[None, :] + g[i1][:, i1] * f[None, :]
        out += amp * (rows * (1 - f)[:, None] + rows1 * f[:, None])
        total += amp; amp *= persistence
    out /= total
    return (out - out.min()) / (out.max() - out.min())


def save(name, rgb):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))
    print("wrote", name)


def wall():
    base = np.array([0.66, 0.67, 0.62])                 # institutional off-white paint
    stain = noise(N, 3, 6)                              # big water stains
    grain = noise(N, 64, 3)
    drips = noise(N, 40, 2).mean(0, keepdims=True).repeat(N, 0)   # vertical streaks
    v = 1.0 - 0.28 * np.clip(stain - 0.45, 0, 1) * 2 - 0.10 * (grain - 0.5) - 0.12 * np.clip(drips - 0.55, 0, 1) * 2
    tint = np.stack([v, v * 0.985, v * 0.94], -1)       # stains go a little yellow-brown
    save("Cell_Wall_Color.png", base * tint)


def floor():
    tiles = 4                                            # 4 x 4 tiles of 0.3 m in 1.2 m
    t = N // tiles
    tone = rng.uniform(0.9, 1.06, (tiles, tiles))
    img = np.kron(tone, np.ones((t, t)))
    y, x = np.mgrid[0:N, 0:N]
    grout = ((x % t) < 6) | ((y % t) < 6)
    grime = noise(N, 4, 6)
    speck = noise(N, 128, 2)
    v = img * (1 - 0.30 * np.clip(grime - 0.4, 0, 1) * 1.6) * (0.95 + 0.1 * speck)
    v = np.where(grout, 0.32 + 0.1 * grime, v)
    base = np.array([0.50, 0.51, 0.50])
    save("Cell_FloorTile_Color.png", np.stack([v, v, v * 0.97], -1) * base)


if __name__ == "__main__":
    wall()
    floor()
