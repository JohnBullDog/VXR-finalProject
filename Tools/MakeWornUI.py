"""Worn-down tech UI textures for the pause menu and the game over / ending screens.

Writes Assets/Resources/WornUI/*.png (scratched painted metal, chipped buttons, rust, hazard stripes, a grime overlay).
The sprite borders (9-slice) are set by Assets/Editor/WornUIImport.cs. Run: python Tools/MakeWornUI.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "WornUI")
rng = np.random.default_rng(11)


def noise(h, w, cell, seed=None):
    r = np.random.default_rng(seed) if seed is not None else rng
    small = r.random((max(2, h // cell + 2), max(2, w // cell + 2))).astype(np.float32)
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((w + 2 * cell, h + 2 * cell), Image.BICUBIC)
    return np.asarray(im, np.float32)[cell:cell + h, cell:cell + w] / 255.0


def fbm(h, w, cells=(128, 48, 16, 6), weights=(0.45, 0.3, 0.15, 0.1)):
    return sum(wt * noise(h, w, c) for c, wt in zip(cells, weights))


def edge_dist(h, w):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y)), x, y


def blur(a, r):
    im = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


def scratches(h, w, n, length=(10, 90), seed=1):
    """light scratch mask and a darker shadow mask"""
    r = np.random.default_rng(seed)
    light = Image.new("L", (w, h), 0); dark = Image.new("L", (w, h), 0)
    dl, dd = ImageDraw.Draw(light), ImageDraw.Draw(dark)
    for _ in range(n):
        x, y = r.random() * w, r.random() * h
        a = r.normal(0.3, 0.6) if r.random() < 0.6 else r.random() * np.pi
        L = r.uniform(*length)
        x2, y2 = x + np.cos(a) * L, y + np.sin(a) * L
        v = int(r.uniform(90, 255))
        dl.line([(x, y), (x2, y2)], fill=v, width=1)
        dd.line([(x + 1, y + 1), (x2 + 1, y2 + 1)], fill=v // 2, width=1)
    return np.asarray(light, np.float32) / 255.0, np.asarray(dark, np.float32) / 255.0


def lerp(a, b, t):
    return a + (b - a) * t[..., None]


def save(name, rgb, alpha=None):
    rgb = np.clip(rgb * 255, 0, 255).astype(np.uint8)
    if alpha is None:
        Image.fromarray(rgb, "RGB").save(os.path.join(OUT, name))
    else:
        a = np.clip(alpha * 255, 0, 255).astype(np.uint8)
        Image.fromarray(np.dstack([rgb, a]), "RGBA").save(os.path.join(OUT, name))
    print("wrote", name)


def screw(img, cx, cy, r, seed):
    """a domed slotted screw with a rust halo, painted into img (float RGB)"""
    rr = np.random.default_rng(seed)
    h, w, _ = img.shape
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.hypot(x - cx, y - cy)
    halo = np.clip(1 - (d - r) / (r * 1.6), 0, 1) * (d > r) * noise(h, w, 6, seed)
    img[:] = lerp(img, np.array([0.30, 0.15, 0.06]), np.clip(halo * 1.4, 0, 0.85))
    ring = (d <= r + 2) & (d > r)
    img[ring] *= 0.35
    head = d <= r
    shade = np.clip(1.0 - ((x - cx + r * 0.35) ** 2 + (y - cy + r * 0.35) ** 2) / (r * r * 2.2), 0, 1)
    metal = 0.28 + 0.38 * shade
    img[head] = np.stack([metal, metal * 0.98, metal * 0.93], -1)[head]
    a = rr.random() * np.pi
    s = np.abs((x - cx) * np.sin(a) - (y - cy) * np.cos(a))
    along = np.abs((x - cx) * np.cos(a) + (y - cy) * np.sin(a))
    img[head & (s < r * 0.13) & (along < r * 0.8)] *= 0.25
    rust = head & (noise(h, w, 4, seed + 7) > 0.62)
    img[rust] = lerp(img, np.array([0.36, 0.17, 0.06]), np.full((h, w), 0.7))[rust]
    # rust run down the panel under the screw
    run = np.clip(1 - np.abs(x - cx - rr.normal(0, 2)) / (r * 0.5), 0, 1) * (y > cy) * np.clip(1 - (y - cy) / (r * rr.uniform(4, 9)), 0, 1)
    run *= noise(h, w, 3, seed + 3) * 0.9
    img[:] = lerp(img, np.array([0.26, 0.12, 0.05]), np.clip(run, 0, 0.6) * (~head))


def panel():
    S = 1024
    d, x, y = edge_dist(S, S)
    paint = np.array([0.20, 0.215, 0.20])
    steel = np.array([0.42, 0.42, 0.40])
    n = fbm(S, S)
    brushed = blur(np.repeat(rng.random((S, 1)), S, 1).astype(np.float32), 0.6)
    img = np.ones((S, S, 3), np.float32) * paint * (0.82 + 0.35 * n[..., None]) + (brushed[..., None] - 0.5) * 0.025

    # frame: dark rim, raised lip with a bevel, groove, then the plate
    lip = (d >= 10) & (d < 54)
    img[lip] *= 1.18
    bevel_hi = (d >= 10) & (d < 16) & ((y < S / 2) | (x < 16))
    img[(d >= 10) & (d < 16)] *= 0.85
    img[bevel_hi & ((y <= x) | (y <= S - x))] *= 1.45
    img[(d >= 50) & (d < 54)] *= 1.35        # inner lip highlight
    img[(d >= 54) & (d < 60)] *= 0.35        # groove
    img[(d >= 60) & (d < 64)] *= 0.7
    img[d < 10] *= 0.3

    # chipped paint showing steel, mostly along edges and the lip
    edge_w = np.clip(1 - (d - 6) / 120, 0, 1)
    chips = noise(S, S, 18, 21) * 0.65 + noise(S, S, 4, 22) * 0.35
    bare = chips + edge_w * 0.3 > 0.9
    img[bare] = (steel * (0.75 + 0.5 * n[..., None]))[bare]
    rim = blur(bare.astype(np.float32), 1.2) - bare
    img *= (1 - np.clip(rim, 0, 1) * 0.5)[..., None]

    # rust blotches near the edges
    rust = noise(S, S, 40, 31) * 0.55 + noise(S, S, 7, 32) * 0.45
    rust_t = np.clip((rust + edge_w * 0.28 - 0.8) * 4.0, 0, 0.75)
    img = lerp(img, np.array([0.33, 0.16, 0.06]) * (0.7 + 0.6 * noise(S, S, 4, 33)[..., None]), rust_t)

    # scratches
    li, da = scratches(S, S, 240, (8, 110), seed=4)
    img = img * (1 - da[..., None] * 0.3) + li[..., None] * 0.08

    # grime: darker toward the corners and into the groove
    corner = np.clip(1 - np.hypot(np.minimum(x, S - x), np.minimum(y, S - y)) / 420, 0, 1)
    img *= (1 - 0.45 * corner * noise(S, S, 30, 41))[..., None]
    img *= (1 - 0.25 * np.clip(1 - d / 160, 0, 1) * noise(S, S, 12, 42))[..., None]

    for i, (cx, cy) in enumerate([(32, 32), (S - 32, 32), (32, S - 32), (S - 32, S - 32)]):
        screw(img, cx, cy, 13, 100 + i)
    save("Panel.png", img)


def button():
    W, H = 384, 128
    d, x, y = edge_dist(H, W)
    base = np.array([0.62, 0.61, 0.57])        # tinted by the Button colours at runtime
    n = fbm(H, W, (40, 12, 4, 2))
    img = np.ones((H, W, 3), np.float32) * base * (0.85 + 0.25 * n[..., None])
    img[d < 3] *= 0.25
    img[(d >= 3) & (d < 9) & (y < H / 2) & (y < x) & (y < W - x)] *= 1.35   # top bevel
    img[(d >= 3) & (d < 9) & (y > H / 2) & (H - y < x) & (H - y < W - x)] *= 0.6   # bottom shadow
    img[(d >= 3) & (d < 9) & (x < y) & (x < H - y)] *= 1.15
    img[(d >= 3) & (d < 9) & (W - x < y) & (W - x < H - y)] *= 0.72
    # worn-through paint at the corners / edges
    bare = noise(H, W, 8, 51) * 0.8 + np.clip(1 - d / 20, 0, 1) * 0.5 > 0.97
    img[bare] = np.array([0.78, 0.77, 0.74])
    li, da = scratches(H, W, 30, (5, 50), seed=52)
    img = img * (1 - da[..., None] * 0.3) + li[..., None] * 0.12
    img *= (1 - 0.3 * np.clip(1 - d / 22, 0, 1) * noise(H, W, 8, 53))[..., None]
    save("Button.png", img)


def track():
    W, H = 256, 48
    d, x, y = edge_dist(H, W)
    img = np.ones((H, W, 3), np.float32) * 0.07 * (0.8 + 0.4 * fbm(H, W, (30, 8, 3, 2))[..., None])
    img[(d < 4) & (y < H / 2)] = 0.03      # recessed: shadow on top, light lip below
    img[(d < 4) & (y > H / 2)] = 0.32
    img[d < 1.5] = 0.18
    li, da = scratches(H, W, 25, (4, 30), seed=61)
    img = img + li[..., None] * 0.08
    save("Track.png", img)


def fill():
    W, H = 128, 32
    d, x, y = edge_dist(H, W)
    glow = 0.75 + 0.25 * np.clip(1 - np.abs(y - H / 2) / (H / 2), 0, 1)
    img = np.ones((H, W, 3), np.float32) * glow[..., None]
    img *= (0.9 + 0.1 * noise(H, W, 3, 71))[..., None]
    img[d < 2] *= 0.6
    save("Fill.png", img)                    # white: coloured amber by the Image


def knob():
    W, H = 48, 96
    d, x, y = edge_dist(H, W)
    shade = 0.35 + 0.35 * np.clip(1 - np.abs(x - W * 0.4) / (W * 0.6), 0, 1)
    img = np.ones((H, W, 3), np.float32) * shade[..., None]
    knurl = ((y // 4) % 2 == 0) & (d > 6)
    img[knurl] *= 0.6
    img[d < 3] *= 0.3
    img[(d >= 3) & (d < 5) & (x < W / 2)] *= 1.4
    img *= (0.85 + 0.3 * noise(H, W, 5, 81))[..., None]
    a = np.ones((H, W), np.float32)
    save("Knob.png", img, a)


def hazard():
    W, H = 128, 48
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    stripe = ((x + y) // 32) % 2 == 0
    img = np.where(stripe[..., None], np.array([0.86, 0.66, 0.12]), np.array([0.06, 0.06, 0.05])).astype(np.float32)
    n = noise(H, W, 5, 91)
    worn = n > 0.7
    img[worn & stripe] = lerp(img, np.array([0.4, 0.39, 0.36]), np.full((H, W), 0.8))[worn & stripe]
    img *= (0.7 + 0.4 * noise(H, W, 12, 92))[..., None]
    li, da = scratches(H, W, 30, (4, 30), seed=93)
    img = img * (1 - da[..., None] * 0.4) + li[..., None] * 0.15
    save("Hazard.png", img)


def wear():
    """grime and scratches over everything (text included), alpha only where it shows"""
    S = 1024
    d, x, y = edge_dist(S, S)
    dirt = np.clip((fbm(S, S, (160, 60, 20, 6)) - 0.48) * 2.4, 0, 1) * 0.55
    smudge = np.clip((noise(S, S, 90, 101) - 0.6) * 3, 0, 1) * 0.35
    li, da = scratches(S, S, 260, (10, 140), seed=102)
    alpha = np.clip(dirt + smudge, 0, 0.75)
    rgb = np.ones((S, S, 3), np.float32) * np.array([0.05, 0.04, 0.03])
    # scratches are light, the dirt dark
    sc = np.clip(li * 0.7, 0, 1)
    rgb = lerp(rgb, np.array([0.75, 0.72, 0.66]), np.clip(sc * 3, 0, 1))
    alpha = np.maximum(alpha, sc * 0.55)
    save("Wear.png", rgb, alpha)


def lamp():
    S = 64
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    d = np.hypot(x - S / 2 + 0.5, y - S / 2 + 0.5)
    img = np.zeros((S, S, 3), np.float32)
    a = (d < S / 2 - 1).astype(np.float32)
    bezel = (d >= S / 2 - 9)
    img[bezel] = 0.25
    glass = d < S / 2 - 9
    g = 0.65 + 0.35 * np.clip(1 - d / (S / 2 - 9), 0, 1)
    img[glass] = np.stack([g, g, g], -1)[glass]
    spec = np.hypot(x - S * 0.4, y - S * 0.36) < 5
    img[spec] = 1.0
    save("Lamp.png", img, a)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    panel(); button(); track(); fill(); knob(); hazard(); wear(); lamp()
