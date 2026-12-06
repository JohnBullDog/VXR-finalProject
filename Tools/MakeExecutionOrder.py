"""
The execution order shown on the cell TV in the gun-free Silenced ending (GameSettings.AvoidGuns): a photo of a court
order lying on a table, as a short still video the TV plays once and holds.

  python Tools/MakeExecutionOrder.py          (needs Pillow and ffmpeg on PATH)

Writes Assets/Story/Cell/Epilogue/EXECUTION_CourtOrder.mp4 (640 x 480, like the orientation clips), with a PNG copy
in Logs/vxr_execution_order.png for checking.
"""
import math
import os
import random
import subprocess
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Story", "Cell", "Epilogue")
TMP = os.path.join(os.environ.get("TEMP", "/tmp"), "vxr_execution_order")
F = "C:/Windows/Fonts/"
S = 2                       # drawn at 2x, scaled down at the end
W, H = 640 * S, 480 * S
rng = random.Random(4471)


def font(name, size): return ImageFont.truetype(F + name, size * S)


def wrap(d, text, f, width):
    words, lines, line = text.split(), [], ""
    for w in words:
        t = (line + " " + w).strip()
        if d.textlength(t, font=f) <= width: line = t
        else: lines.append(line); line = w
    lines.append(line)
    return lines


def paper():
    """The order itself, upright, before it's photographed."""
    pw, ph = 520 * S, 600 * S
    im = Image.new("RGB", (pw, ph), (226, 221, 204))
    px = im.load()
    for _ in range(9000):   # paper grain
        x, y = rng.randrange(pw), rng.randrange(ph)
        c = rng.randint(-14, 8)
        r, g, b = px[x, y]
        px[x, y] = (r + c, g + c, b + c)
    d = ImageDraw.Draw(im)
    ink, red = (28, 26, 24), (150, 28, 26)
    m = 34 * S

    # letterhead: a seal and the division
    cx, cy, r = m + 34 * S, m + 34 * S, 30 * S
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=ink, width=3 * S)
    d.ellipse((cx - r + 7 * S, cy - r + 7 * S, cx + r - 7 * S, cy + r - 7 * S), outline=ink, width=S)
    d.text((cx, cy), "AAD", font=font("timesbd.ttf", 18), fill=ink, anchor="mm")
    d.text((m + 80 * S, m + 14 * S), "ANTI-ANOMALY DIVISION", font=font("timesbd.ttf", 21), fill=ink)
    d.text((m + 80 * S, m + 42 * S), "Office of Containment Review", font=font("timesi.ttf", 15), fill=ink)
    d.line((m, m + 80 * S, pw - m, m + 80 * S), fill=ink, width=2 * S)
    d.text((pw - m, m + 90 * S), "COURT ORDER 4471-E", font=font("courbd.ttf", 15), fill=ink, anchor="ra")

    d.text((pw / 2, m + 128 * S), "ORDER OF EXECUTION", font=font("timesbd.ttf", 38), fill=ink, anchor="ma")

    body = [
        "The subject of Court Order 4471 is sentenced to death for the crimes of which the subject stands convicted.",
        "During the assessment of Unit \"Theseus\" the subject was exposed to classified material. To prevent the "
        "leak of sensitive information, the sentence is to be carried out without delay.",
        "A last meal has been provided.",
    ]
    f = font("cour.ttf", 17)
    y = m + 196 * S
    for para in body:
        for ln in wrap(d, para, f, pw - 2 * m):
            d.text((m, y), ln, font=f, fill=ink); y += 24 * S
        y += 14 * S

    # signature and stamp
    y = ph - m - 74 * S
    d.line((m, y + 40 * S, m + 210 * S, y + 40 * S), fill=ink, width=S)
    d.text((m, y + 46 * S), "Presiding Officer, AAD", font=font("timesi.ttf", 14), fill=ink)
    pts, x0 = [], m + 10 * S
    for i in range(60):   # a scrawl
        t = i / 59
        pts.append((x0 + t * 180 * S, y + 30 * S - math.sin(t * 19) * 12 * S * (1 - t * 0.5) - t * 10 * S))
    d.line(pts, fill=(30, 34, 70), width=2 * S, joint="curve")

    stamp = Image.new("RGBA", (250 * S, 90 * S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stamp)
    sd.rectangle((4 * S, 4 * S, 246 * S, 86 * S), outline=red + (215,), width=5 * S)
    sd.text((125 * S, 45 * S), "APPROVED", font=font("impact.ttf", 46), fill=red + (215,), anchor="mm")
    sp = stamp.load()
    for _ in range(2600):   # worn ink
        x, y2 = rng.randrange(stamp.width), rng.randrange(stamp.height)
        if sp[x, y2][3]: sp[x, y2] = (0, 0, 0, 0)
    stamp = stamp.rotate(14, expand=True, resample=Image.BICUBIC)
    im.paste(stamp, (pw - m - stamp.width + 14 * S, ph - m - stamp.height + 18 * S), stamp)
    return im


def photo(doc):
    """The order on a dark steel table, shot from above under a hard lamp."""
    bg = Image.new("RGB", (W, H), (34, 36, 37))
    px = bg.load()
    for _ in range(60000):
        x, y = rng.randrange(W), rng.randrange(H)
        c = rng.randint(-8, 8)
        r, g, b = px[x, y]; px[x, y] = (r + c, g + c, b + c)
    doc = doc.convert("RGBA").rotate(-3.5, expand=True, resample=Image.BICUBIC)
    shadow = Image.new("RGBA", doc.size, (0, 0, 0, 0))
    shadow.paste((0, 0, 0, 170), (0, 0) + doc.size, doc.split()[3])
    shadow = shadow.filter(ImageFilter.GaussianBlur(14 * S))
    scale = (H * 1.02) / doc.height
    doc = doc.resize((int(doc.width * scale), int(doc.height * scale)), Image.LANCZOS)
    shadow = shadow.resize(doc.size, Image.LANCZOS)
    x, y = (W - doc.width) // 2, (H - doc.height) // 2 + 4 * S
    bg.paste(shadow, (x + 12 * S, y + 16 * S), shadow)
    bg.paste(doc, (x, y), doc)
    # the lamp: bright in the middle, falling off to the corners, a little warm
    light = Image.new("L", (W, H), 0)
    ImageDraw.Draw(light).ellipse((-W * 0.15, -H * 0.25, W * 1.1, H * 1.15), fill=255)
    light = light.filter(ImageFilter.GaussianBlur(160 * S))
    dark = Image.new("RGB", (W, H), (0, 0, 0))
    bg = Image.composite(bg, Image.blend(dark, bg, 0.35), light)
    warm = Image.new("RGB", (W, H), (255, 236, 205))
    bg = Image.blend(bg, Image.composite(warm, bg, light.point(lambda v: v // 6)), 0.5)
    return bg.resize((640, 480), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1, 60, 2))


def main():
    os.makedirs(OUT, exist_ok=True); os.makedirs(TMP, exist_ok=True)
    img = photo(paper())
    png = os.path.join(ROOT, "Logs", "vxr_execution_order.png")   # for checking; not an asset
    img.save(png)
    mp4 = os.path.join(OUT, "EXECUTION_CourtOrder.mp4")
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-loop", "1", "-i", png, "-t", "4",
                    "-vf", "fps=30,noise=alls=5:allf=t,format=yuv420p", "-c:v", "libx264", "-crf", "20",
                    "-profile:v", "baseline", "-an", "-movflags", "+faststart", mp4], check=True)
    print("wrote", mp4)


if __name__ == "__main__":
    main()
