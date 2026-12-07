"""Sound for the back-room mannequin (CreepyMannequin):
  SFX_MannequinFall.wav  - a hollow plastic body hitting the floor: a thud, a limb clacking, a small bounce, a rattle
Writes Assets/Story/BackRoom/Audio. Run: python Tools/MakeMannequinAudio.py
"""
import os
import wave
import numpy as np

SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Story", "BackRoom", "Audio")
rng = np.random.default_rng(7)


def t_(sec):
    return np.arange(int(sec * SR)) / SR


def lowpass(x, a):
    y = np.zeros_like(x); acc = 0.0
    for i, v in enumerate(x):
        acc += a * (v - acc); y[i] = acc
    return y


def knock(freqs, decay, amp, sec=0.5):
    """A hollow plastic knock: a few damped resonances plus a click of noise."""
    t = t_(sec)
    body = sum(np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / (decay * (1 - 0.15 * k))) / (k + 1)
               for k, f in enumerate(freqs))
    click = rng.normal(0, 1, len(t)) * np.exp(-t / 0.004)
    return amp * (body + 0.6 * click)


def place(out, x, at):
    i = int(at * SR)
    out[i:i + len(x)] += x[:max(0, len(out) - i)]


def fall():
    out = np.zeros(int(1.6 * SR))
    t = t_(0.6)
    thud = np.sin(2 * np.pi * (70 + 40 * np.exp(-t / 0.03)) * t) * np.exp(-t / 0.09)   # torso on concrete
    place(out, 0.9 * thud + knock([180, 410, 760], 0.07, 0.55, 0.6), 0.05)
    place(out, knock([520, 1150, 1900], 0.05, 0.45), 0.13)      # an arm clacks down
    place(out, knock([300, 690, 1300], 0.06, 0.35), 0.21)       # the head
    place(out, knock([240, 560, 1000], 0.05, 0.22), 0.42)       # a small bounce
    place(out, knock([610, 1400], 0.03, 0.12), 0.58)
    rattle = rng.normal(0, 1, int(0.5 * SR)) * np.exp(-t_(0.5) / 0.12) * 0.05      # settling
    place(out, lowpass(rattle, 0.25), 0.62)
    return out


def write(name, x, peak=0.9):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    os.makedirs(OUT, exist_ok=True)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())
    print(name, f"{len(x) / SR:.1f} s")


if __name__ == "__main__":
    write("SFX_MannequinFall", fall())
