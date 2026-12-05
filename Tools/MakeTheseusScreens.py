"""
PLACEHOLDER screens and record labels for the Theseus story.

  python Tools/MakeTheseusScreens.py          (needs Pillow and ffmpeg on PATH)

- Prompt videos for the computer (Assets/Story/Theseus/Video): still cards with the screen voice-overs from
  Tools/MakeTheseusAudio.py (run that first). Each plays once and holds its last frame, which always shows
  what to do next.
- Record labels (Assets/Story/Theseus/Labels/Record_<key>_Color.png): copies of the record texture with a label
  drawn on both sides. Comply records look like AAD evidence, Entity records like a wrapped gift, Truth records
  are Carpenter's handwriting.
- The family photo used on the Truth screens.
"""
import os
import subprocess
import wave
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
VO = os.path.join(ROOT, "Tools", "_theseus_vo")
VIDEO = os.path.join(ROOT, "Assets", "Story", "Theseus", "Video")
LABELS = os.path.join(ROOT, "Assets", "Story", "Theseus", "Labels")
TMP = os.path.join(os.environ.get("TEMP", "/tmp"), "theseus_screens")
RECORD_TEX = os.path.join(ROOT, "Assets", "Environment", "Hallway", "Hallway.fbm", "Vinyl_Record_Color.png")
F = "C:/Windows/Fonts/"
W, H = 640, 480

def font(name, size): return ImageFont.truetype(F + name, size)
MONO, MONO_B = "consola.ttf", "consolab.ttf"
HAND, SERIF_I, SERIF_B = "Inkfree.ttf", "georgiai.ttf", "georgiab.ttf"

GREEN, DIM = (92, 255, 122), (46, 122, 61)
RED, DARK_RED = (255, 60, 50), (110, 10, 10)


def wav_len(path):
    with wave.open(path) as w: return w.getnframes() / w.getframerate()


def wrap(draw, text, fnt, width):
    lines, line = [], ""
    for word in text.split():
        test = (line + " " + word).strip()
        if draw.textlength(test, font=fnt) <= width: line = test
        else: lines.append(line); line = word
    lines.append(line)
    return lines


def text_block(draw, xy, text, fnt, fill, width, spacing=8):
    x, y = xy
    for para in text.split("\n"):
        for ln in wrap(draw, para, fnt, width):
            draw.text((x, y), ln, font=fnt, fill=fill)
            y += fnt.size + spacing
        y += spacing
    return y


# ------------------------------------------------------------------ cards

def terminal(head, body, foot="AAD // CONTAINMENT SITE 11 // ASSESSMENT IN PROGRESS", ghost=None):
    im = Image.new("RGB", (W, H), (5, 10, 6))
    d = ImageDraw.Draw(im)
    d.text((34, 26), head, font=font(MONO_B, 24), fill=GREEN)
    d.line((34, 60, W - 34, 60), fill=DIM, width=2)
    text_block(d, (34, 86), body, font(MONO, 25), GREEN, W - 68)
    d.text((34, H - 40), foot, font=font(MONO, 14), fill=DIM)
    if ghost is not None:   # a faint after-image the entity left behind
        g = ghost.resize((150, 150)).convert("RGB")
        im = Image.blend(im, paste_center(Image.new("RGB", (W, H), (5, 10, 6)), g, (W - 110, H - 120)), 0.18)
    return im


def paste_center(bg, img, c):
    bg = bg.copy(); bg.paste(img, (int(c[0] - img.width / 2), int(c[1] - img.height / 2))); return bg


def gift_icon(size=220):
    im = Image.new("RGB", (size, size), (8, 2, 2))
    d = ImageDraw.Draw(im)
    s = size
    d.rectangle((s * .18, s * .42, s * .82, s * .9), fill=(24, 70, 40), outline=(210, 170, 60), width=3)
    d.rectangle((s * .12, s * .3, s * .88, s * .44), fill=(28, 84, 48), outline=(210, 170, 60), width=3)
    d.rectangle((s * .46, s * .3, s * .54, s * .9), fill=(210, 170, 60))
    d.ellipse((s * .28, s * .12, s * .5, s * .32), outline=(210, 170, 60), width=5)
    d.ellipse((s * .5, s * .12, s * .72, s * .32), outline=(210, 170, 60), width=5)
    return im


def entity_card(text, sub=""):
    im = Image.new("RGB", (W, H), (6, 0, 0))
    im = paste_center(im, gift_icon(200), (W / 2, 150))
    d = ImageDraw.Draw(im)
    f = font(SERIF_I, 30)
    y = 280
    for ln in wrap(d, text, f, W - 80):
        d.text(((W - d.textlength(ln, font=f)) / 2, y), ln, font=f, fill=RED); y += 40
    if sub:
        d.text(((W - d.textlength(sub, font=font(SERIF_I, 18))) / 2, H - 50), sub, font=font(SERIF_I, 18), fill=DARK_RED)
    return glitch(im, 0.5)


def glitch(im, amount):
    """Torn horizontal bands and a red/blue split."""
    import random
    random.seed(int(amount * 1000) + im.width)
    out = im.copy()
    for _ in range(int(12 * amount)):
        y = random.randint(0, H - 20); h = random.randint(3, 18); dx = random.randint(-40, 40)
        band = im.crop((0, y, W, y + h)); out.paste(band, (dx, y))
    r, g, b = out.split()
    r = ImageOps.expand(r, border=0).transform(out.size, Image.AFFINE, (1, 0, -4 * amount, 0, 1, 0))
    return Image.merge("RGB", (r, g, b))


def family_photo(clarity):
    """Sepia snapshot of the Carpenters at Christmas. clarity 0..1 (the entity's static fades as Theseus wins)."""
    p = Image.new("RGB", (360, 260), (214, 190, 150))
    d = ImageDraw.Draw(p)
    d.polygon([(40, 210), (80, 60), (120, 210)], fill=(84, 96, 60))                       # tree
    for i, (x, y) in enumerate([(70, 120), (95, 150), (60, 170), (100, 190)]):
        d.ellipse((x - 4, y - 4, x + 4, y + 4), fill=(200, 160, 70))
    def person(cx, top, h, w, col):
        d.ellipse((cx - w * .28, top, cx + w * .28, top + w * .56), fill=col)
        d.rounded_rectangle((cx - w / 2, top + w * .5, cx + w / 2, top + h), radius=int(w * .3), fill=col)
    person(190, 60, 180, 64, (70, 52, 38))     # Ellis
    person(250, 78, 162, 56, (92, 64, 48))     # Mara
    person(300, 140, 100, 40, (110, 74, 52))   # Ari
    d.text((20, 226), "Mara, Ari & me. Christmas.", font=font(HAND, 20), fill=(60, 40, 25))
    p = p.filter(ImageFilter.GaussianBlur(1.2 * (1 - clarity) + 0.4))
    border = Image.new("RGB", (p.width + 24, p.height + 24), (236, 228, 208)); border.paste(p, (12, 12))
    return border


def truth_card(photo_clarity, text):
    im = Image.new("RGB", (W, H), (12, 10, 8))
    ph = family_photo(photo_clarity).rotate(-3, expand=True, fillcolor=(12, 10, 8))
    im = paste_center(im, ph, (W / 2, 175))
    d = ImageDraw.Draw(im)
    f = font(MONO_B, 22)
    y = 345
    for ln in wrap(d, text, f, W - 60):
        d.text(((W - d.textlength(ln, font=f)) / 2, y), ln, font=f, fill=(210, 225, 235)); y += 30
    # the entity clawing at the edges: red static, weaker as clarity rises
    return glitch(im, 0.9 * (1 - photo_clarity) + 0.15)


# ------------------------------------------------------------------ videos

def make_video(name, audio, cards):
    """cards: list of (image, seconds); the last one is stretched to the end of the audio + 2 s."""
    os.makedirs(TMP, exist_ok=True); os.makedirs(VIDEO, exist_ok=True)
    total = wav_len(audio) + 2.0
    used = sum(s for _, s in cards[:-1])
    lines = []
    for i, (img, sec) in enumerate(cards):
        p = os.path.join(TMP, f"{name}_{i}.png"); img.save(p)
        dur = sec if i < len(cards) - 1 else max(1.0, total - used)
        lines += [f"file '{p.replace(os.sep, '/')}'", f"duration {dur:.3f}"]
    lines.append(f"file '{p.replace(os.sep, '/')}'")
    lst = os.path.join(TMP, f"{name}.txt")
    with open(lst, "w") as f: f.write("\n".join(lines))
    out = os.path.join(VIDEO, name + ".mp4")
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-f", "concat", "-safe", "0", "-i", lst, "-i", audio,
                    "-vf", "fps=30,noise=alls=6:allf=t,format=yuv420p", "-c:v", "libx264", "-crf", "28", "-profile:v", "baseline",
                    "-c:a", "aac", "-b:a", "96k", "-af", "apad", "-t", f"{total:.2f}", "-movflags", "+faststart", out], check=True)
    print(f"video {name}: {total:.1f} s")


def videos():
    vo = lambda n: os.path.join(VO, n + ".wav")
    order = terminal("AAD // COURT ORDER 4471",
                     "SUBJECT IS ASSIGNED TO THE ANTI-ANOMALY DIVISION FOR ONE ASSESSMENT.\n"
                     "INTERVIEW THE CONTAINED UNIT. DETERMINE ITS NATURE. ASSESS ITS THREAT LEVEL.\n"
                     "SUBJECT WILL FULFILL ALL REQUESTS AS GIVEN.")
    req = lambda n, body: terminal(f"REQUEST {n}", body)
    make_video("Prompt_Intro", vo("VO_Intro"), [(order, 15.0), (req(1, "Play the INTAKE LOG.\n\nLocation: the table."), 0)])
    make_video("Prompt_C2", vo("VO_P2"), [(req(2, "Play the RECOVERY TEAM's recording.\n\nLocation: the table."), 6.0),
                                           (entity_card("I left you something by the doorway to the hall. Wrapped, like a present.", "everything I say is true"), 9.0),
                                           (terminal("REQUEST 2", "Play the RECOVERY TEAM's recording.\n\nLocation: the table.", ghost=gift_icon()), 0)])
    make_video("Prompt_C3", vo("VO_P3"), [(req(3, "Play the ACCESS LOG.\n\nLocation: the low wooden pallet across the hall from the waiting chairs, halfway down the hall."), 0)])
    make_video("Prompt_C4", vo("VO_P4"), [(req(4, "Play CARPENTER'S DICTATION.\n\nLocation: the table."), 0)])
    make_video("Prompt_C5", vo("VO_P5"), [(req(5, "Play the TERMINATION ORDER.\n\nLocation: the back storage room, through the door behind the unit, "
                                                  "on top of the old computer."), 0)])
    make_video("Prompt_E2", vo("VO_ES1"), [(entity_card("In the rubble, by the door you came in.", "it's only the truth"), 0)])
    make_video("Prompt_E3", vo("VO_ES2"), [(entity_card("High up, on the rack by the windows.", "one more, and you'll know what the iron is for"), 8.0),
                                           (glitch(truth_card(0.0, "...don't... ...thread... follow the..."), 1.0), 3.0),
                                           (entity_card("High up, on the rack by the windows.", "one more"), 0)])
    make_video("Prompt_T2", vo("VO_TS1"), [(glitch(entity_card(""), 1.0), 1.5), (truth_card(0.3, "RECORD. LOW WHITE CRATE UNDER THE WINDOWS, NEAR THE ENTRANCE. PLEASE."), 0)])
    make_video("Prompt_T3", vo("VO_TS2"), [(truth_card(0.7, "I WAS THERE THAT NIGHT. LAST RECORD: THE WAITING CHAIRS UNDER THE WINDOWS, HALFWAY DOWN THE HALL."), 0)])


# ------------------------------------------------------------------ labels

SIDES = [(297.5, 726.5, 119.5), (722.5, 300.0, 119.5)]   # label circles in the record texture (x, y, r), y down

RECORDS = {
    # key: (style, title lines, small line)
    "C1": ("comply", ["INTAKE LOG", "UNIT T"], "EVIDENCE C-1"),
    "C2": ("comply", ["RECOVERY", "TEAM 2", "BODYCAM"], "EVIDENCE C-2"),
    "C3": ("comply", ["ACCESS LOG", "CORE"], "EVIDENCE C-3"),
    "C4": ("comply", ["CARPENTER", "DICTATION 41"], "EVIDENCE C-4"),
    "C5": ("comply", ["ORDER:", "TERMINATION"], "EVIDENCE C-5"),
    "E1": ("entity", ["A Gift for", "the Family"], ""),
    "E2": ("entity", ["He Paid"], ""),
    "E3": ("entity", ["What the Iron", "Is For"], ""),
    "T1": ("truth", ["Thread"], "E.C."),
    "T2": ("truth", ["Theseus"], "E.C."),
    "T3": ("truth", ["Forgive me"], "E.C."),
}


def label_art(style, lines, small, size=400):
    """One label as a square image (the circle fills it)."""
    s = size
    im = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    if style == "comply":
        bg, ink = (232, 230, 220), (25, 25, 25)
        d.ellipse((0, 0, s, s), fill=bg)
        d.ellipse((s * .06, s * .06, s * .94, s * .94), outline=(150, 30, 30), width=4)
        d.text((s / 2, s * .17), "A A D", font=font(MONO_B, 30), fill=(150, 30, 30), anchor="mm")
        f = font(MONO_B, 36)
        y0 = s * .36 - (len(lines) - 1) * 22
        for i, ln in enumerate(lines): d.text((s / 2, y0 + i * 48), ln, font=f, fill=ink, anchor="mm")
        d.text((s / 2, s * .84), small, font=font(MONO, 22), fill=ink, anchor="mm")
    elif style == "entity":
        d.ellipse((0, 0, s, s), fill=(18, 52, 32))
        d.ellipse((s * .05, s * .05, s * .95, s * .95), outline=(212, 172, 64), width=6)
        d.rectangle((s * .47, 0, s * .53, s), fill=(212, 172, 64))           # ribbon
        d.rectangle((0, s * .47, s, s * .53), fill=(212, 172, 64))
        d.ellipse((s * .5 - 60, s * .5 - 60, s * .5 + 60, s * .5 + 60), fill=(18, 52, 32))
        f = font(SERIF_I, 46 if len(lines) == 1 else 38)
        y0 = s * .3 - (len(lines) - 1) * 22
        for i, ln in enumerate(lines): d.text((s / 2, y0 + i * 46), ln, font=f, fill=(235, 205, 120), anchor="mm")
        d.text((s / 2, s * .72), "for the family", font=font(SERIF_I, 24), fill=(212, 172, 64), anchor="mm")
    else:  # truth: Carpenter's handwriting on cream, a thread winding in to the centre
        d.ellipse((0, 0, s, s), fill=(238, 226, 196))
        import math
        pts = [(s / 2 + (s * .42 - k * 1.1) * math.cos(k * .11), s / 2 + (s * .42 - k * 1.1) * math.sin(k * .11)) for k in range(0, 150)]
        d.line(pts, fill=(170, 40, 40), width=3)
        f = font(HAND, 64 if len(lines[0]) < 9 else 52)
        d.text((s / 2, s * .3), lines[0], font=f, fill=(30, 30, 60), anchor="mm")
        d.text((s * .72, s * .78), small, font=font(HAND, 30), fill=(30, 30, 60), anchor="mm")
    d.ellipse((s / 2 - 10, s / 2 - 10, s / 2 + 10, s / 2 + 10), fill=(11, 11, 11))  # spindle hole
    return im


def labels(mirror=True):
    os.makedirs(LABELS, exist_ok=True)
    base = Image.open(RECORD_TEX).convert("RGBA")
    for key, (style, lines, small) in RECORDS.items():
        tex = base.copy()
        for (x, y, r) in SIDES:
            rr = int(r + 3)
            art = label_art(style, lines, small).resize((rr * 2, rr * 2), Image.LANCZOS)
            if mirror: art = ImageOps.mirror(art)        # the disc's UVs show the label mirrored from outside
            tex.alpha_composite(art, (int(x - rr), int(y - rr)))
        p = os.path.join(LABELS, f"Record_{key}_Color.png")
        tex.convert("RGB").save(p)
        print("label", p)


if __name__ == "__main__":
    labels()
    videos()
