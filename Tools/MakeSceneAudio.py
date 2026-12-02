"""
Synthesizes the hallway's ambient and robot sounds into Assets/Audio/Scene (mono 44.1 kHz WAVs).

Run with any Python that has numpy (Blender's bundled one works):
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" Tools/MakeSceneAudio.py

Every sound is procedural, so there are no licences to track. Swap any file for a recording with the same
name and the scene keeps working.
"""
import os
import wave
import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio", "Scene")
rng = np.random.default_rng(7)


# ------------------------------------------------------------------ helpers

def band(x, lo=None, hi=None):
    """Zero-phase band-pass by FFT (soft 1-pole-ish skirts so it doesn't ring)."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    X = np.fft.rfft(x)
    g = np.ones_like(f)
    if lo:
        g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi:
        g *= 1 / np.sqrt(1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, n)


def noise(sec):
    return rng.standard_normal(int(sec * SR))


def env(n, a, d, sustain_end=None):
    """Attack (s) then exponential decay with time constant d (s)."""
    t = np.arange(n) / SR
    e = np.minimum(t / max(a, 1e-4), 1.0) * np.exp(-np.maximum(t - a, 0) / d)
    return e


def smooth_random(sec, rate, lo=0.0, hi=1.0):
    """Slowly wandering control signal between lo and hi (rate = changes per second)."""
    n = int(sec * SR)
    k = max(2, int(sec * rate) + 2)
    pts = rng.uniform(lo, hi, k)
    xs = np.linspace(0, n, k)
    return np.interp(np.arange(n), xs, pts)


def loopify(x, xfade=1.0):
    """Make x loop seamlessly by crossfading its tail into its head."""
    m = int(xfade * SR)
    head, body, tail = x[:m], x[m:-m] if m else x, x[-m:]
    w = np.linspace(0, 1, m)
    return np.concatenate([body, tail * (1 - w) + head * w])


def norm(x, peak):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def write(name, x, peak=0.9):
    x = norm(x, peak)
    os.makedirs(OUT, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print(f"{name}: {len(x) / SR:.1f} s")


def place(buf, clip, at):
    i = int(at * SR)
    j = min(len(buf), i + len(clip))
    if i < len(buf):
        buf[i:j] += clip[: j - i]


# ------------------------------------------------------------------ 1. rain against the windows

def rain():
    sec = 32
    n = int(sec * SR)
    wash = band(noise(sec), 400, 7000) * 0.35 * smooth_random(sec, 0.3, 0.7, 1.0)   # steady rain hiss
    body = band(noise(sec), 80, 500) * 0.25                                          # low rumble on the glass
    drops = np.zeros(n)
    for _ in range(int(sec * 140)):                                                 # droplets tapping the panes
        f = rng.uniform(1800, 6500)
        L = int(rng.uniform(0.006, 0.025) * SR)
        t = np.arange(L) / SR
        tap = np.sin(2 * np.pi * f * t) * np.exp(-t / rng.uniform(0.002, 0.008)) + rng.standard_normal(L) * np.exp(-t / 0.0015) * 0.6
        place(drops, tap * rng.uniform(0.05, 0.5) ** 2, rng.uniform(0, sec))
    gutter = np.zeros(n)                                                             # heavier drips from the frame
    for _ in range(int(sec * 1.5)):
        L = int(0.09 * SR)
        t = np.arange(L) / SR
        f0 = rng.uniform(500, 900)
        drip = np.sin(2 * np.pi * (f0 * t + 3000 * t * t)) * np.exp(-t / 0.025)
        place(gutter, drip * rng.uniform(0.2, 0.5), rng.uniform(0, sec))
    write("Rain_Window_Loop.wav", loopify(wash + body + drops * 1.4 + gutter * 0.5, 1.5), 0.8)


# ------------------------------------------------------------------ 2. overhead lights

def light_hum():
    sec = 12
    t = np.arange(int(sec * SR)) / SR
    hum = sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) for f, a in
              [(120, 1.0), (240, 0.55), (360, 0.3), (480, 0.18), (600, 0.12), (840, 0.06)])
    # ballast buzz: clipped 120 Hz with a gritty edge, wandering slightly
    buzz = np.tanh(6 * np.sin(2 * np.pi * 120 * t)) * band(noise(sec), 2000, 9000) * 0.25
    buzz *= smooth_random(sec, 0.8, 0.4, 1.0)
    write("Light_Hum_Loop.wav", loopify(hum * 0.5 + buzz + band(noise(sec), 3000, 8000) * 0.02, 1.0), 0.7)


def light_tick():
    # the tube catching / dropping out: a short electrical crackle
    sec = 0.18
    n = int(sec * SR)
    x = band(noise(sec), 1500, 12000) * env(n, 0.001, 0.025)
    t = np.arange(n) / SR
    x += np.tanh(8 * np.sin(2 * np.pi * 120 * t)) * env(n, 0.002, 0.04) * 0.5
    write("Light_Tick.wav", x, 0.8)


# ------------------------------------------------------------------ 3. distant city

def city():
    sec = 45
    n = int(sec * SR)
    rumble = band(np.cumsum(noise(sec)) * 0.02, 25, 220)                              # brown-noise city bed
    rumble *= smooth_random(sec, 0.15, 0.6, 1.0)
    traffic = np.zeros(n)
    for _ in range(9):                                                               # far-off cars swelling past
        d = rng.uniform(5, 10)
        m = int(d * SR)
        w = np.sin(np.linspace(0, np.pi, m)) ** 2
        car = band(noise(d), 120, 900) * w
        place(traffic, car * rng.uniform(0.3, 0.7), rng.uniform(0, sec - d))
    horn = np.zeros(n)
    for at in (11.0, 31.5):                                                          # a distant horn, twice
        d = rng.uniform(0.4, 0.8)
        t = np.arange(int(d * SR)) / SR
        f = rng.uniform(330, 420)
        h = (np.sign(np.sin(2 * np.pi * f * t)) + np.sign(np.sin(2 * np.pi * f * 1.26 * t))) * np.minimum(t / 0.03, 1) * np.minimum((d - t) / 0.1, 1)
        place(horn, band(h, 200, 1500) * 0.12, at)
    t = np.arange(int(9 * SR)) / SR                                                  # a very far siren
    siren = np.sin(2 * np.pi * np.cumsum(650 + 200 * np.sin(2 * np.pi * 0.25 * t)) / SR)
    siren *= np.sin(np.linspace(0, np.pi, len(t))) ** 2
    place(horn, band(siren, 300, 1400) * 0.05, 20)
    write("City_Ambience_Loop.wav", loopify(band(rumble + traffic * 0.6 + horn, None, 2500), 2.0), 0.7)


# ------------------------------------------------------------------ 4. robot

def servo(dur, f0, f1, grit=0.4):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = np.interp(t, [0, dur * 0.2, dur * 0.8, dur], [f0 * 0.7, f0, f1, f1 * 0.8])
    ph = 2 * np.pi * np.cumsum(f) / SR
    whine = np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.25 * np.sin(3.01 * ph)
    gears = np.sign(np.sin(ph * 0.125)) * band(noise(dur), 1500, 6000) * grit        # gear teeth chatter
    shape = np.minimum(t / 0.03, 1) * np.minimum((dur - t) / 0.06, 1)
    return (whine * 0.6 + gears) * shape


def clank(dur=0.35, f=None):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = f or rng.uniform(700, 1100)
    ring = sum(np.sin(2 * np.pi * f * r * t) * np.exp(-t / (0.12 / r)) for r in (1, 2.76, 5.4, 8.9))
    hit = band(noise(dur), 800, 9000) * np.exp(-t / 0.006)
    return ring * 0.3 + hit


def robot():
    write("Robot_Servo_1.wav", servo(0.45, 520, 780))
    write("Robot_Servo_2.wav", servo(0.7, 900, 600, 0.5))
    write("Robot_Servo_3.wav", np.concatenate([servo(0.25, 700, 950), np.zeros(int(0.05 * SR)), servo(0.3, 950, 650)]))
    c = clank(0.3, 1400) * 0.4
    s = servo(0.4, 400, 560, 0.6)
    s[: len(c)] += c
    write("Robot_Servo_4.wav", s)
    write("Robot_Clank.wav", clank(0.5))

    # jumpscare: relay slam -> overdriven servo scream rising -> metallic shriek, ~1.8 s
    sec = 1.8
    n = int(sec * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    place(out, clank(0.6, 600) * 1.2, 0.0)
    f = np.interp(t, [0, 0.15, 0.6, 1.8], [300, 1500, 2300, 1900])
    ph = 2 * np.pi * np.cumsum(f) / SR
    scream = np.tanh(4 * (np.sin(ph) + 0.6 * np.sin(1.5 * ph) + 0.4 * np.sin(2.02 * ph)))
    scream *= np.minimum(t / 0.05, 1) * np.exp(-np.maximum(t - 0.9, 0) / 0.45)
    shriek = band(noise(sec), 2500, 9000) * np.minimum(t / 0.1, 1) * np.exp(-t / 0.7)
    growl = np.tanh(5 * np.sin(2 * np.pi * 55 * t)) * band(noise(sec), 60, 400) * np.exp(-t / 0.8) * 2
    out += scream * 0.8 + shriek * 0.6 + growl * 0.5
    write("Robot_Jumpscare.wav", out, 0.98)


# ------------------------------------------------------------------ 5. the passing truck

def car():
    # small engine idling along + wet-road tyre hiss. The AudioSource rides on the truck (3D + doppler),
    # so distance, panning and the pitch drop as it passes come from Unity.
    sec = 10
    t = np.arange(int(sec * SR)) / SR
    rpm = 1 + 0.03 * smooth_random(sec, 0.7, -1, 1)
    fire = 46 * rpm                                                                 # firing frequency (Hz)
    ph = 2 * np.pi * np.cumsum(fire) / SR
    engine = sum(a * np.sin(k * ph + rng.uniform(0, 6)) for k, a in [(0.5, 0.5), (1, 1.0), (2, 0.6), (3, 0.35), (4, 0.2), (6, 0.1)])
    engine = np.tanh(1.8 * engine) * (1 + 0.25 * np.sin(ph * 0.5))
    exhaust = band(noise(sec), 60, 300) * 0.5
    tyres = band(noise(sec), 700, 6000) * 0.55 * smooth_random(sec, 0.5, 0.8, 1.0)   # wet tarmac hiss
    write("Car_Pass_Loop.wav", loopify(band(engine, 30, 2000) * 0.6 + exhaust + tyres, 1.0), 0.85)


# ------------------------------------------------------------------ 6. record pulled off mid-recording

def record_scratch():
    # needle dragged across the groove + the voice signal dropping out in a burst of static
    sec = 0.9
    n = int(sec * SR)
    t = np.arange(n) / SR
    speed = np.interp(t, [0, 0.08, 0.25, 0.5, 0.9], [1.0, -2.2, 1.6, 0.2, 0.0])
    ph = np.cumsum(np.abs(speed)) / SR
    groove = band(noise(sec), 300, 5000) * (0.4 + 0.6 * np.abs(np.sin(2 * np.pi * 9 * ph)))
    zip_ = np.sin(2 * np.pi * np.cumsum(900 * np.abs(speed) + 120) / SR) * 0.5
    x = (groove + zip_) * np.abs(speed).clip(0, 1.5) * np.exp(-t / 0.35)
    static = band(noise(sec), 2000, 10000) * np.exp(-np.maximum(t - 0.25, 0) / 0.15) * (t > 0.2) * 0.5
    write("Record_Scratch.wav", x + static, 0.85)


# ------------------------------------------------------------------ 7. flashlight switch

def flashlight_clicks():
    # a stiff plastic slide switch: a sharp tick plus a little body resonance; "off" is lower and duller
    for name, f, bright in (("Flashlight_On.wav", 2600, 1.0), ("Flashlight_Off.wav", 1900, 0.7)):
        sec = 0.12
        n = int(sec * SR)
        t = np.arange(n) / SR
        tick = band(noise(sec), 1500, 10000) * np.exp(-t / 0.0025) * bright
        body = np.sin(2 * np.pi * f * t) * np.exp(-t / 0.012) * 0.35 + np.sin(2 * np.pi * 420 * t) * np.exp(-t / 0.02) * 0.25
        write(name, tick + body, 0.8)


if __name__ == "__main__":
    rain(); light_hum(); light_tick(); city(); robot(); car(); record_scratch(); flashlight_clicks()
