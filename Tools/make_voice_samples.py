"""Voice audition: for each female role, a few Kokoro voices read one of that role's own lines, with the role's usual
processing (computer speaker, entity, radio...). One WAV per role in Tools/_voice_samples, each candidate announced
("Option A") so they can be compared. Run with the Kokoro environment:
    Tools/.venv-tts/Scripts/python.exe Tools/make_voice_samples.py
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np
import MakeTheseusAudio as M

OUT = os.path.join(HERE, "_voice_samples")
TMP = os.path.join(OUT, "_raw")
ANNOUNCER = "am_michael"

# role -> (line, [(voice, speed, description)])
ROLES = {
    "HANDLER": ("Court order four four seven one. Subject is assigned to the Anti-Anomaly Division. The intake log is on the table. Play it.",
                [("bf_emma", 1.0, "Emma, British"), ("af_sarah", 1.0, "Sarah, American"),
                 ("af_kore", 0.95, "Kore, American"), ("bf_isabella", 1.0, "Isabella, British")]),
    "ENTITY": ("He came to me in winter. Snow on his coat, a list in his pocket, a little girl's handwriting on the list.",
               [("am_onyx", 0.9, "Onyx, American"), ("bm_george", 0.9, "George, British"),
                ("bm_lewis", 0.9, "Lewis, British"), ("am_fenrir", 0.9, "Fenrir, American")]),
    "WHISPER": ("In the rubble, by the door you came in. Go on. It's only the truth.",
                [("af_nicole", 0.9, "Nicole, American"), ("af_sky", 0.9, "Sky, American"),
                 ("bf_lily", 0.9, "Lily, British"), ("af_heart", 0.9, "Heart, American")]),
    "SYSTEM": ("Core access. Administrator. Carpenter, E. Command: full wipe. Confirm?",
               [("af_aoede", 1.0, "Aoede, American"), ("af_alloy", 1.0, "Alloy, American"),
                ("bf_alice", 1.0, "Alice, British"), ("af_kore", 1.0, "Kore, American")]),
    "LEE": ("Back room. Door's open. Voss. Voss, there's someone in here.",
            [("af_jessica", 1.05, "Jessica, American"), ("af_nova", 1.05, "Nova, American"),
             ("bf_isabella", 1.05, "Isabella, British"), ("af_river", 1.05, "River, American")]),
    "ARI": ("Daddy? Daddy, it's cold in here.",
            [("af_sky", 1.0, "Sky, American"), ("af_heart", 1.0, "Heart, American"),
             ("bf_lily", 1.0, "Lily, British"), ("af_bella", 1.0, "Bella, American")]),
}


def load24(path):
    import wave
    with wave.open(path) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32768
        sr = w.getframerate()
    n = int(len(x) * M.SR / sr)
    return np.interp(np.arange(n) * sr / M.SR, np.arange(len(x)), x)


def main():
    os.makedirs(TMP, exist_ok=True)
    only = [a.upper() for a in sys.argv[1:]]          # optional: just these roles
    roles = {r: v for r, v in ROLES.items() if not only or r in only}
    items = []
    for role, (line, cands) in roles.items():
        for k, (voice, speed, desc) in enumerate(cands):
            items.append({"id": f"{role}_{k}", "voice": voice, "speed": speed, "text": line})
            items.append({"id": f"{role}_{k}_ann", "voice": ANNOUNCER, "speed": 1.0, "text": f"Option {'ABCD'[k]}. {desc}."})
    jpath = os.path.join(TMP, "lines.json")
    json.dump(items, open(jpath, "w", encoding="utf-8"))
    subprocess.run([sys.executable, os.path.join(HERE, "kokoro_say.py"), jpath, TMP], check=True)

    kind = {r: M.ROLES[r][3] for r in roles}
    for role, (line, cands) in roles.items():
        parts = []
        for k in range(len(cands)):
            ann = M.norm(M.trim(load24(os.path.join(TMP, f"{role}_{k}_ann.wav"))), 0.6)
            x = M.trim(load24(os.path.join(TMP, f"{role}_{k}.wav")))
            parts += [ann, np.zeros(int(0.5 * M.SR)), M.norm(M.process(x, kind[role], kokoro=True), 0.8), np.zeros(int(1.2 * M.SR))]
        dest = os.path.join(OUT, f"{role}_samples.wav")
        M.write_wav(dest, np.concatenate(parts))
        print(dest)


if __name__ == "__main__":
    main()
