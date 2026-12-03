"""Sounds for the Skeleton Stalker (Assets/Audio/Scene/Stalker_*.wav), made from scratch with numpy:
  Stalker_Heartbeat.wav  one heartbeat (lub-dub); the game plays it faster and faster
  Stalker_Vanish.wav     the flashlight sends it away: a metallic swell sucked backwards into nothing
Run with Blender's Python (it has numpy):
  "C:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" Tools/MakeStalkerAudio.py
"""
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from MakeTheseusAudio import SR, reverb, write_wav  # noqa: E402

OUT = os.path.join(HERE, "..", "Assets", "Audio", "Scene")
rng = np.random.default_rng(7)


def lowpass(x, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def thump(freq0, freq1, dur, amp):
    t = np.arange(int(dur * SR)) / SR
    f = freq1 + (freq0 - freq1) * np.exp(-t * 25)
    phase = 2 * np.pi * np.cumsum(f) / SR
    env = (1 - np.exp(-t * 400)) * np.exp(-t * 18)
    body = np.sin(phase) * env
    click = lowpass(rng.standard_normal(len(t)), 300) * np.exp(-t * 90) * 0.6
    return amp * (body + click)


def heartbeat():
    x = np.zeros(int(0.62 * SR))
    lub = thump(95, 48, 0.3, 1.0)
    dub = thump(110, 58, 0.25, 0.7)
    x[:len(lub)] += lub
    s = int(0.23 * SR)
    x[s:s + len(dub)] += dub
    x = lowpass(x, 180) * 3.0     # chest-muffled, felt more than heard
    return x


def vanish():
    dur = 1.4
    t = np.arange(int(dur * SR)) / SR
    ring = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t * d)
               for f, a, d in [(311, 0.5, 2.5), (737, 0.35, 3.5), (1193, 0.25, 4.5), (1871, 0.18, 6), (2953, 0.1, 8)])
    hiss = lowpass(rng.standard_normal(len(t)), 2500) * np.exp(-t * 3) * 0.35
    rattle = np.sign(np.sin(2 * np.pi * 31 * t)) * lowpass(rng.standard_normal(len(t)), 900) * np.exp(-t * 7) * 0.25
    x = reverb(ring + hiss + rattle, 1.6, 0.5)[: int(1.8 * SR)]
    x = x[::-1]                                   # swells up, then cut dead: sucked away
    fade = np.ones(len(x)); n = int(0.012 * SR); fade[-n:] = np.linspace(1, 0, n)
    return x * fade


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, x in [("Stalker_Heartbeat", heartbeat()), ("Stalker_Vanish", vanish())]:
        path = os.path.join(OUT, name + ".wav")
        write_wav(path, x)
        print(f"{name}: {len(x) / SR:.2f} s")


if __name__ == "__main__":
    main()
