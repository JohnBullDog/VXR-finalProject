"""Speaks lines with Kokoro (free, Apache-2.0 text-to-speech that runs on this PC) for MakeTheseusAudio.py.

Run with the Kokoro environment's Python (Tools/.venv-tts, see docs/voice-script.md):
    Tools/.venv-tts/Scripts/python.exe Tools/kokoro_say.py lines.json out_dir
lines.json: [{"id": "l0001", "voice": "af_nicole", "speed": 0.9, "text": "..."}, ...]
Writes out_dir/<id>.wav (mono, 24 kHz, 16-bit). The model downloads once into Tools/_kokoro_cache.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
os.environ.setdefault("HF_HOME", os.path.join(HERE, "_kokoro_cache"))

import numpy as np
import soundfile as sf
from kokoro import KPipeline

SR = 24000


def main():
    items = json.load(open(sys.argv[1], encoding="utf-8"))
    out = sys.argv[2]
    os.makedirs(out, exist_ok=True)
    pipes = {}
    for it in items:
        voice = it["voice"]
        lang = voice[0]                     # a = American English, b = British English
        if lang not in pipes:
            pipes[lang] = KPipeline(lang_code=lang, repo_id="hexgrad/Kokoro-82M")
        chunks = [a for _, _, a in pipes[lang](it["text"], voice=voice, speed=float(it.get("speed", 1.0)))]
        audio = np.concatenate([np.asarray(c, dtype=np.float32) for c in chunks]) if chunks else np.zeros(SR // 4, np.float32)
        sf.write(os.path.join(out, it["id"] + ".wav"), audio, SR, subtype="PCM_16")
        print(f"{it['id']} {voice}: {len(audio) / SR:.1f} s", flush=True)


if __name__ == "__main__":
    main()
