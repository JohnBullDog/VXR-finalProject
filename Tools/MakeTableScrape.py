"""Writes Assets/Audio/Scene/Table_Scrape.wav: a heavy wooden table dragged across a concrete floor
(the Escape ending, when the robot shoves the table out of the doorway).

Run with Blender's Python (it has numpy):
  "C:/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" Tools/MakeTableScrape.py
"""
import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Audio", "Scene", "Table_Scrape.wav")


def lowpass(x, a):
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += a * (v - acc)
        y[i] = acc
    return y


def bandpass(x, lo, hi):
    return lowpass(x, hi) - lowpass(x, lo)


def main():
    rng = np.random.default_rng(7)
    dur = 1.9
    n = int(RATE * dur)
    t = np.arange(n) / RATE

    # the drag: a shove (fast start), slowing to a stop, with the legs catching on the floor (stick-slip judder)
    speed = np.clip(np.sin(np.pi * np.clip(t / 1.6, 0, 1)) ** 0.6, 0, 1) * (t < 1.6)
    judder = 0.6 + 0.4 * (np.sin(2 * np.pi * (23 + 9 * speed) * t + 2 * np.sin(2 * np.pi * 3.1 * t)) > 0.2)
    noise = rng.standard_normal(n)
    grind = bandpass(noise, 0.02, 0.18) * 1.2            # gritty mid scrape
    rumble = lowpass(noise, 0.004) * 9.0                  # the floor and the table body
    squeal = np.sin(2 * np.pi * (340 + 60 * np.sin(2 * np.pi * 1.3 * t)) * t) * 0.08 * speed ** 2
    sig = (grind * judder + rumble + squeal) * speed

    # a thud as it stops against the wall
    k = int(1.55 * RATE)
    thud_t = np.arange(n - k) / RATE
    thud = np.sin(2 * np.pi * 70 * thud_t) * np.exp(-thud_t * 14) * 0.9 + lowpass(rng.standard_normal(n - k), 0.05) * np.exp(-thud_t * 25) * 2
    sig[k:] += thud

    sig /= np.max(np.abs(sig)) + 1e-9
    sig *= 0.85
    fade = np.minimum(1, np.minimum(t / 0.01, (dur - t) / 0.05))
    sig *= fade
    data = (sig * 32767).astype(np.int16)
    with wave.open(os.path.abspath(OUT), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())
    print("wrote", os.path.abspath(OUT), f"{dur:.2f} s")


if __name__ == "__main__":
    main()
