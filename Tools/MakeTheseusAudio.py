"""
PLACEHOLDER voice lines for the Theseus story (docs/voice-script.md), made with Windows text-to-speech
plus simple processing and sound effects, so the whole story can be played before the real voice acting exists.

Run with a Python that has numpy (Blender's bundled one works):
  "C:\\Program Files\\Blender Foundation\\Blender 5.3\\5.3\\python\\bin\\python.exe" Tools/MakeTheseusAudio.py

Writes Assets/Story/Theseus/Audio/*.wav (the recordings, handler lines, stings and endings) and
Tools/_theseus_vo/*.wav (prompt-screen voice-overs, muxed into the videos by Tools/MakeTheseusScreens.py).
Replace any Assets/Story/Theseus/Audio file with the real recording of the same name and the game keeps working.
"""
import json
import os
import subprocess
import wave
import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Story", "Theseus", "Audio")
VO = os.path.join(ROOT, "Tools", "_theseus_vo")          # screen voice-overs (go into the videos)
TMP = os.path.join(os.environ.get("TEMP", "/tmp"), "theseus_tts")
rng = np.random.default_rng(11)

DAVID, ZIRA = "Microsoft David Desktop", "Microsoft Zira Desktop"
# role -> (voice, ssml pitch, ssml rate, processing)
ROLES = {
    "HANDLER":    (ZIRA,  "low",    "-5%",  "computer"),
    "CARPENTER":  (DAVID, "medium", "-12%", "tape"),
    "CARPENTER_LIVE": (DAVID, "medium", "-15%", "room"),
    "ENTITY":     (ZIRA,  "x-low",  "-25%", "entity"),
    "WHISPER":    (ZIRA,  "low",    "-20%", "whisper"),
    "THESEUS":    (DAVID, "low",    "-15%", "robot"),
    "THESEUS_BROKEN": (DAVID, "low", "-20%", "robot_broken"),
    "THESEUS_CORRUPT": (DAVID, "x-low", "-30%", "robot_corrupt"),
    "ARI":        (ZIRA,  "x-high", "-5%",  "child_wrong"),
    "VOSS":       (DAVID, "medium", "+5%",  "radio"),
    "LEE":        (ZIRA,  "medium", "+5%",  "radio"),
    "CLERK":      (DAVID, "medium", "+8%",  "tape"),
    "SYSTEM":     (ZIRA,  "medium", "-10%", "system"),
    "AGENT":      (DAVID, "low",    "-20%", "room"),
    "MARA":       (ZIRA,  "medium", "-10%", "memory_wrong"),
}

# Roles spoken by Kokoro (free, Apache-2.0 neural text-to-speech, runs on this PC) instead of Windows' voices:
# role -> (Kokoro voice, speed). Needs the Kokoro environment (docs/voice-script.md, "Generated voices");
# without it these roles fall back to the Windows voice above.
KOKORO = {
    "HANDLER": ("bf_lily", 0.95),   # chosen: Lily, British
    "ENTITY":  ("bm_lewis", 0.9),   # chosen: Lewis, British
    "WHISPER": ("bm_lewis", 0.9),   # the Entity's own voice, whispered
    "SYSTEM":  ("af_aoede", 1.0),   # chosen: Aoede, American
    "LEE":     ("af_river", 1.05),  # chosen: River, American
    "ARI":  ("af_bella", 1.0),      # chosen from the audition (option D), pitched up a little less than before
    "MARA": ("bf_isabella", 0.92),  # chosen: Isabella, British
}
KOKORO_PY = os.path.join(os.path.dirname(os.path.abspath(__file__)), ".venv-tts", "Scripts", "python.exe")

P = lambda s: ("pause", s)          # silence
X = lambda name, *a: ("sfx", name) + a

# ------------------------------------------------------------------ the lines (from docs/voice-script.md)
# Locations are the ones the scene builder uses (Assets/Editor/Story/TheseusStoryBuilder.cs).
LOC_E1 = "on the server rack by the doorway to the hall"
LOC_E2 = "in the rubble by the door you came in"
LOC_E3 = "on top of the tall server rack by the windows"
LOC_T2 = "on the low white crate under the windows, near the entrance"
LOC_T3 = "on the waiting chairs under the windows, halfway down the hall"

FILES = {
    # ---------------- screen voice-overs (muxed into the prompt videos)
    "VO_Intro": [("HANDLER", "Court order four four seven one. Subject is assigned to the Anti-Anomaly Division for the duration of one assessment. "
                             "Subject will interview the contained unit, determine its nature, and assess its threat level."), P(0.6),
                 ("HANDLER", "Under the terms of this order, subject will fulfill all requests as given."), P(1.2),
                 ("HANDLER", "The unit's core is empty. We're reconstructing its record from evidence. You'll play recordings through it. "
                             "It's wired as a speaker. Watch how it reacts."), P(0.4),
                 ("HANDLER", "The intake log is on the table. Play it.")],
    "VO_P2": [("HANDLER", "Noted. Next, the recovery team's recording. Also on the table."), P(2.5),
              X("static", 0.4), ("WHISPER", "You've been asked to listen. Listen to me, then. I left you something " + LOC_E1 + ". Wrapped, like a present."), X("static", 0.3)],
    "VO_P3": [("HANDLER", "The access log isn't on the table. Halfway down the hall, there's a row of waiting chairs under the windows. It's on the low wooden pallet across the hall from them. Get it and play it.")],
    "VO_P4": [("HANDLER", "Carpenter's dictation. The recorder is on the table. Play it.")],
    "VO_P5": [("HANDLER", "Last item. The termination order is in the back storage room, through the door behind the unit, on top of the drawer. "
                          "Bring it here and play it.")],
    "VO_ES1": [X("static", 0.5), ("WHISPER", "In the rubble, by the door you came in. Go on. It's only the truth."), X("static", 0.4)],
    "VO_ES2": [X("static", 0.5), ("WHISPER", "High up, on the rack by the windows. One more, and you'll know what the iron is for."), X("static", 0.6),
               ("THESEUS_BROKEN", "don't"), X("static", 0.3), ("THESEUS_BROKEN", "thread"), X("static", 0.2), ("THESEUS_BROKEN", "follow the"), X("static", 0.5)],
    "VO_TS1": [X("static", 0.8), ("THESEUS_BROKEN", "his"), X("static", 0.2), ("THESEUS_BROKEN", "family"), X("static", 0.3),
               ("THESEUS", "Record. " + LOC_T2 + ". Please."), X("static", 0.4)],
    "VO_TS2": [X("static", 0.4), ("THESEUS", "I was there. I was there that night. The last record is " + LOC_T3 + ". Before it takes the screen."), X("static", 0.6)],

    # ---------------- Comply records
    "REC_C1_IntakeLog": [("CLERK", "Intake log. Containment site eleven. Unit designation unknown. Project files reference it as Theseus. "
                                   "Recovered at the scene, kneeling beside the deceased, Doctor Ellis Carpenter. Unresponsive on recovery. "
                                   "Biological material on both manipulators, matched to the deceased."), P(0.4),
                         ("CLERK", "Memory core: wiped. Cause of death: undetermined."), X("paper"), ("CLERK", "Recommendation pending assessment.")],
    "REC_C2_SceneRecording": [X("radio"), ("VOSS", "Team two, inside. Ground floor's clear."), X("footsteps", 6),
                              ("LEE", "Back room. Door's open. Voss. Voss, there's someone in here."),
                              ("VOSS", "Hands where I can see them!"), P(1.6),
                              ("LEE", "It's not a someone. It's the machine. Carpenter's machine."),
                              ("VOSS", "And that's Carpenter."), P(0.8),
                              ("LEE", "It's got blood on its hands."),
                              ("VOSS", "Don't let it move. Nobody touches it. Call it in. We found him."), X("radio")],
    "REC_C3_AccessLog": [("SYSTEM", "Core access. Administrator. Carpenter, E."), P(0.3), ("SYSTEM", "Command: full wipe."), P(0.3),
                         ("SYSTEM", "Confirm?"), P(0.6), ("SYSTEM", "Confirmed."), X("wipe"), ("SYSTEM", "Wipe complete.")],
    "REC_C4_CarpenterNotes": [X("click"), ("CARPENTER", "Dictation forty one. Late. Very late."), P(0.5),
                              ("CARPENTER", "The frame's done. Iron, all of it. No alloys it could find a way around."), P(0.4),
                              ("CARPENTER", "I keep thinking about what I've made. I made it to kill. That's the plain truth of it. It's built to find one thing and end it."), P(1.0),
                              ("CARPENTER", "If it ever turns, if that thing ever gets its hands on it, I won't be able to stop it. Nobody will."), X("click")],
    "REC_C5_TerminationOrder": [("HANDLER", "Assessment, containment site eleven. Unit Theseus present at the death of Doctor Ellis Carpenter. "
                                            "Unit's memory wiped using the deceased's credentials. Creator's records state the unit is built to kill, "
                                            "and cannot be stopped if it turns."), P(0.5),
                                ("HANDLER", "Finding: hostile. Order: decommission."), P(0.8), ("HANDLER", "Assessment complete.")],

    # ---------------- Entity records
    "REC_E1_AGiftForTheFamily": [("ENTITY", "He came to me in winter. Snow on his coat, a list in his pocket, a little girl's handwriting on the list."), P(0.5),
                                 ("ENTITY", "He wanted something that would make the house sing at Christmas. So I showed him a record player. "
                                            "Walnut, brass horn, the kind they don't make anymore."), P(0.5),
                                 ("ENTITY", "He asked the price. I told him the truth."), P(0.4),
                                 ("ENTITY", "I said: I'll give it to you, for your family."), P(1.0),
                                 ("ENTITY", "He said thank you. He thanked me. And he carried it home through the snow, to a house with the lights on, "
                                            "and the table set, and no one in it."), P(0.8),
                                 ("WHISPER", "Everything I told him was true. Everything I'll tell you will be true."), P(0.4),
                                 ("WHISPER", "Would you like to know where they are?"), P(0.3),
                                 ("WHISPER", "Then come and find what I left " + LOC_E2 + ".")],
    "REC_E2_HePaid": [("ENTITY", "You wanted answers. Here is one."), P(0.6),
                      ("ENTITY", "The woman's name was Mara. She hummed when she cooked. The girl's name was Ari. Ariadne, if you please. "
                                 "She asked me if I was a snowman, because I was standing so still in the garden."), P(0.6),
                      ("ENTITY", "They are with me. They are not cold. They do not get older. I keep my bargains."), P(0.8),
                      ("ENTITY", "And he came looking. Three years, with his iron and his books and his little machine, looking. "
                                 "So I gave him what he wanted most. I told him: wipe the machine, and you'll be with your family again."), P(0.5),
                      ("ENTITY", "He did. And he is."), P(0.8),
                      ("WHISPER", "I have never lied. Not once. Ask the machine. Oh. You can't. He made sure of that."), P(0.4),
                      ("WHISPER", "Look " + LOC_E3 + ". One more, and I'll show you what the iron was really for.")],
    "REC_E3_WhatTheIronIsFor": [("ENTITY", "He built you to end a thing. That's what he said, in his own voice. Built to kill. I heard him."), P(0.6),
                                ("ENTITY", "And here is a thing, sitting across the table from you. Asking questions. Pulling you apart and putting you "
                                           "back together, piece by piece, like a ship."), P(0.8),
                                ("ENTITY", "A ship rebuilt from someone else's planks isn't the same ship. You're not his anymore."), P(0.6),
                                ("WHISPER", "You're mine."), P(0.8), ("ENTITY", "Stand up.")],

    # ---------------- Truth records
    "REC_T1_Thread": [("CARPENTER", "Testing, testing. Theseus, if this is coming out of your chest, nod."), P(1.0), ("CARPENTER", "Good. Okay. Good."), P(0.4),
                      ("CARPENTER", "This is a fallback recording, so if you're hearing it, something's gone wrong. Maybe very wrong."), P(0.6),
                      ("CARPENTER", "You might not remember me. You might not remember you. That's alright. Memory's not where you live. It's where you keep things."), P(0.5),
                      ("CARPENTER", "I've left a thread through this building. The way Ariadne did. If it comes for you, and it will, follow the thread out. "
                                    "Don't fight it in here. This is its labyrinth, not ours."), P(0.6),
                      ("CARPENTER", "Find the next record, Theseus. Find the one with your name on it.")],
    "REC_T2_Theseus": [X("tools"), ("CARPENTER_LIVE", "No, no, listen, this is the good part. Every nine years Athens had to send seven boys and seven girls to Crete. "
                                                      "Tribute. Fed to the thing in the labyrinth. Everybody just paid it. Year after year. That's what gets me. Everyone just paid."), P(0.5),
                       ("CARPENTER_LIVE", "And one of them, Theseus, the king's own son, says no. Puts himself on the ship. Walks into the dark."), X("clank"),
                       ("CARPENTER_LIVE", "And he doesn't get out because he's strong. He gets out because someone who loved him gave him a thread. Ariadne. "
                                          "Same as my. Same as Ari."), P(0.8),
                       ("CARPENTER_LIVE", "His father told him: if you live, come home under white sails. And he won, and he forgot. Came home under the black ones. "
                                          "And his father saw them, and thought he'd lost his son."), P(0.6),
                       ("CARPENTER_LIVE", "So. Remember things, alright? That's the whole lesson. Win, and remember."), P(0.8),
                       ("CARPENTER_LIVE", "Oh, and the ship. They kept his ship in the harbour for hundreds of years, replacing every plank as it rotted, "
                                          "until there wasn't a single original board left. People still argue whether it's the same ship."), P(0.5),
                       ("CARPENTER_LIVE", "I think it is. I think it's the same ship as long as it's still going where it was going."), P(0.8),
                       ("CARPENTER_LIVE", "That's your name. Theseus. Say it back to me."), P(1.0),
                       ("THESEUS", "Theseus."), P(0.4), ("CARPENTER_LIVE", "There he is.")],
    "REC_T3_ForgiveMe": [("ARI", "Daddy? Daddy, it's cold in here."), P(0.4),
                         ("MARA", "Come inside, love. We're both here. We've been waiting for you."), P(0.5),
                         ("CARPENTER_LIVE", "Ari? Mara!"), X("footsteps", 4),
                         ("ENTITY", "She's quite safe. They both are. Would you like to see them again?"),
                         ("CARPENTER_LIVE", "Give them back."),
                         ("ENTITY", "I can't give back what was paid. But I can take you to them. It's very simple. Wipe the machine, and you'll be with your family again."), P(2.0),
                         ("CARPENTER_LIVE", "Theseus. I'm sorry. I'm so sorry. Forgive me."),
                         ("THESEUS", "Doctor. Your heart rate is elevated. Doctor, don't."),
                         ("SYSTEM", "Command: full wipe. Confirm?"), P(0.6), ("CARPENTER_LIVE", "Confirm."), X("wipe"), P(1.5),
                         ("CARPENTER_LIVE", "Mara?"), P(1.5),
                         ("WHISPER", "There. Together again. I keep my bargains."), P(1.2),
                         ("THESEUS", "I didn't kill him. I tried to wake him.")],

    # ---------------- Handler reactions
    "VO_P3_After": [("HANDLER", "Wiped with his own login, after he was dead or dying. It took his credentials. Noted.")],
    "VO_P4_After": [("HANDLER", "Built to kill. Won't be able to stop it. In his own words. Noted.")],
    "VO_React_E1": [("HANDLER", "That isn't one of ours. Where did you get it?"), P(0.6), ("HANDLER", "You will play what you are asked to play. That's in your order.")],
    "VO_React_E2": [("HANDLER", "Stop. That recording is not authorized."), P(0.6), ("HANDLER", "Whatever it's offering you, it isn't in your order. Put the requested record on.")],
    "VO_React_T1": [("HANDLER", "That's Carpenter's voice. That recording was destroyed with the rest of his project files."), P(0.6), ("HANDLER", "Irrelevant. Continue the procedure.")],
    "VO_React_T2": [("HANDLER", "The unit is not your friend. Its name is not relevant to the assessment."), P(0.6), ("HANDLER", "You're off procedure. This is being recorded.")],
    "VO_Handler_Pulled": [("HANDLER", "Don't touch the equipment unless instructed.")],
    "VO_Handler_Wait": [("HANDLER", "Subject. You have a request. Fulfil it.")],
    "VO_Handler_BackOnTrack": [("HANDLER", "Better. Continue.")],

    # ---------------- stings (out-of-order Entity / Truth records)
    "STING_Entity_NotYet": [("WHISPER", "Not yet. You haven't earned that one.")],
    "STING_Entity_Greedy": [("WHISPER", "Greedy. I like greedy.")],
    "STING_Truth_Corrupt": [("THESEUS_CORRUPT", "That's not in order. It's getting in. Pull it.")],
    "STING_Truth_Wrong":   [X("static", 0.4), ("THESEUS_BROKEN", "not yet"), X("static", 0.3), ("THESEUS_BROKEN", "I don't remember that yet"), X("static", 0.3)],

    # ---------------- endings
    # Silenced: the handler's line + the agent's approach from the computer; the agent's own lines play from the
    # agent (StoryAgent, 3D on his head), the handler's reply from the computer again.
    "END_Silenced": [("HANDLER", "Thank you for your cooperation. Remain seated."), P(1.0), X("footsteps", 7), X("door"), P(0.5)],
    "END_Silenced_AgentAsk": [("AGENT", "Assessment complete?")],
    "END_Silenced_HandlerReply": [("HANDLER", "Complete.")],
    "END_Silenced_AgentLast": [("AGENT", "Right."), P(0.8), ("AGENT", "Don't get up.")],
    # one-shot sounds for the agent and the lights-out event
    "SFX_Gunshot": [X("gunshot")],
    "SFX_AgentSteps": [X("boots", 6)],
    "SFX_LightsOut": [X("power_down")],
    "SFX_LightsOn": [X("power_up")],
    "END_Rampage_Line": [("THESEUS_CORRUPT", "Built. To. Kill.")],
    # Rampage: the robot crashes out through the window live (RobotRampage, its own sounds below); over black
    # afterwards: alarms far off across the street, then the entity, close.
    "END_Rampage_After": [P(0.6), X("alarm", 6), P(1.0), ("WHISPER", "Thank you.")],
    "SFX_RobotRoar": [X("servo_roar")],
    "SFX_RobotRun": [X("iron_run", 8)],
    "SFX_GlassBreak": [X("glass_break")],
    "END_Escape_Line": [("THESEUS", "I'm Theseus. He built me to stop it. Not to be it."), P(0.8), X("static", 1.0),
                        ("THESEUS", "It will try to keep you here. This is its labyrinth. Stay close. Don't look back at the screen."), P(0.8),
                        ("THESEUS", "He left a thread. I remember it now. To the water. It can't follow us across the water."), X("water", 5)],
    "END_Escape_After": [("CARPENTER", "And he walked out of the labyrinth, because someone left him a thread.")],
}

# ---------------- real voice acting
# T(role, take[, start, end]): a recorded take from Tools/voice_takes/<take>.wav (optionally only start..end seconds),
# given the role's processing like a spoken line.
# Files listed here use the takes instead of the generated lines above; a file whose take is missing keeps its generated lines.
TAKES_DIR = os.path.join(ROOT, "Tools", "voice_takes")
T = lambda role, take, start=0.0, end=None: ("take", role, take, start, end)
TAKES = {
    "VO_Intro": [T("HANDLER", "HANDLER_P1_Intake")],
    "VO_P2": [T("HANDLER", "HANDLER_P2")] + FILES["VO_P2"][1:],          # the entity's whisper after it stays
    "VO_P3": [T("HANDLER", "HANDLER_P3")],
    "VO_P4": [T("HANDLER", "HANDLER_P4")],
    "VO_P5": [T("HANDLER", "HANDLER_P5")],
    "VO_P3_After": [T("HANDLER", "HANDLER_P3_After")],
    "VO_P4_After": [T("HANDLER", "HANDLER_P4_After")],
    "VO_React_E1": [T("HANDLER", "HANDLER_React_E1")],
    "VO_React_E2": [T("HANDLER", "HANDLER_React_E2")],
    "VO_React_T1": [T("HANDLER", "HANDLER_React_T1")],
    "VO_React_T2": [T("HANDLER", "HANDLER_React_T2")],
    "VO_Handler_Pulled": [T("HANDLER", "HANDLER_Pulled")],
    "VO_Handler_Wait": [T("HANDLER", "HANDLER_Wait")],
    "VO_Handler_BackOnTrack": [T("HANDLER", "HANDLER_BackOnTrack")],
    "REC_C1_IntakeLog": [T("CLERK", "CLERK_C1_IntakeLog"), X("paper")],
    "REC_C4_CarpenterNotes": [X("click"), T("CARPENTER", "CARPENTER_C4_Dictation41"), X("click")],
    "REC_C5_TerminationOrder": [T("HANDLER", "HANDLER_C5_TerminationOrder")],
    "REC_T1_Thread": [T("CARPENTER", "CARPENTER_T1_Thread")],
    "REC_T2_Theseus": [X("tools"), T("CARPENTER_LIVE", "CARPENTER_T2_Theseus_a", 0, 48.0),
                       X("clank"), T("CARPENTER_LIVE", "CARPENTER_T2_Theseus_a", 48.0), P(0.8),         # [a tool clatters]
                       ("THESEUS", "Theseus."), P(0.6), T("CARPENTER_LIVE", "CARPENTER_T2_Theseus_b")],
    # Carpenter's three takes; everyone else keeps the generated lines (_t3 indices: see "REC_T3_ForgiveMe" above).
    # CARPENTER_T3_ForgiveMe: "Theseus... I'm sorry. I'm so sorry. Forgive me." 1.7-9.5 s, "...Confirm." ~12.7 s,
    # "Mara?..." ~22 s then his last breath to the end (the two quiet sounds at ~18 and ~20 s are left out).
    "REC_T3_ForgiveMe": FILES["REC_T3_ForgiveMe"][0:4] + [T("CARPENTER_LIVE", "CARPENTER_T3_AriMara")]
                        + FILES["REC_T3_ForgiveMe"][5:7] + [T("CARPENTER_LIVE", "CARPENTER_T3_GiveThemBack")]
                        + FILES["REC_T3_ForgiveMe"][8:10] + [T("CARPENTER_LIVE", "CARPENTER_T3_ForgiveMe", 1.2, 10.5)]
                        + FILES["REC_T3_ForgiveMe"][11:14] + [T("CARPENTER_LIVE", "CARPENTER_T3_ForgiveMe", 11.8, 14.2)]
                        + FILES["REC_T3_ForgiveMe"][15:17] + [T("CARPENTER_LIVE", "CARPENTER_T3_ForgiveMe", 21.0)]
                        + FILES["REC_T3_ForgiveMe"][18:],
    "END_Silenced": [T("HANDLER", "HANDLER_End_Silenced")] + FILES["END_Silenced"][1:],
    "END_Silenced_HandlerReply": [T("HANDLER", "HANDLER_End_Complete")],   # "Assessment complete." from the C5 take
}
for _name, _segs in TAKES.items():
    if all(os.path.exists(os.path.join(TAKES_DIR, s[2] + ".wav")) for s in _segs if s[0] == "take"):
        FILES[_name] = _segs
VO_FILES = {k for k in FILES if k.startswith("VO_Intro") or k.startswith("VO_P") and not k.endswith("_After") or k.startswith("VO_ES") or k.startswith("VO_TS")}


# ------------------------------------------------------------------ dsp

def band(x, lo=None, hi=None):
    n = len(x)
    if n < 4: return x
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * g, n)

def resample(x, factor):
    """factor < 1: slower and lower."""
    n = int(len(x) / factor)
    return np.interp(np.arange(n) * factor, np.arange(len(x)), x)

def reverb(x, sec=1.2, mix=0.35):
    L = int(sec * SR)
    ir = rng.standard_normal(L) * np.exp(-np.arange(L) / (SR * sec / 5))
    ir = band(ir, 200, 6000); ir /= np.sqrt(np.sum(ir ** 2))
    wet = np.fft.irfft(np.fft.rfft(x, len(x) + L) * np.fft.rfft(ir, len(x) + L), len(x) + L)
    out = np.concatenate([x, np.zeros(L)]) * (1 - mix)
    return out + wet / (np.max(np.abs(wet)) + 1e-9) * np.max(np.abs(x)) * mix

def whisperize(x):
    """Keep the spectral envelope, throw away the pitch: a whisper."""
    win, hop = 1024, 256
    w = np.hanning(win)
    out = np.zeros(len(x) + win)
    for i in range(0, len(x) - win, hop):
        mag = np.abs(np.fft.rfft(x[i:i + win] * w))
        ph = rng.uniform(0, 2 * np.pi, len(mag))
        out[i:i + win] += np.fft.irfft(mag * np.exp(1j * ph), win) * w
    return band(out[:len(x)], 300, 9000)

def ringmod(x, f):
    t = np.arange(len(x)) / SR
    return x * (0.55 + 0.45 * np.sin(2 * np.pi * f * t))

def comb(x, ms, fb=0.5):
    d = int(ms / 1000 * SR)
    y = x.copy()
    for i in range(d, len(y)): y[i] += fb * y[i - d]
    return y

def norm(x, peak=0.9):
    return x / (np.max(np.abs(x)) + 1e-9) * peak

# Every voice line (generated or an actor's take) is levelled to the same loudness: the speech level the generated
# voices have always had (-19 dB RMS over the frames that have speech in them), so recorded takes, which have big
# peaks and sound quiet when matched by peak, play as loud as the TTS. A limiter keeps the peaks under the ceiling.
VOICE_LEVEL_DB = -19.0
CEILING = 0.95

def speech_db(x):
    n = int(0.05 * SR)
    f = x[:len(x) // n * n].reshape(-1, n)
    if len(f) == 0: return -99.0
    r = np.sqrt((f ** 2).mean(1) + 1e-12)
    a = r[20 * np.log10(r) > -45]
    return 20 * np.log10(np.sqrt((a ** 2).mean())) if len(a) else -99.0

def limit(x, ceiling=CEILING, release_ms=80):
    """Peak limiter: turns the signal down around peaks above the ceiling (5 ms lookahead, smooth release)."""
    a = np.abs(x)
    look = int(0.005 * SR)
    pk = np.array([a[max(0, i - look): i + look + 1].max() for i in range(0, len(a), look)])
    g = np.minimum(1.0, ceiling / (pk + 1e-9))
    rel = np.exp(-look / (release_ms / 1000 * SR))
    for i in range(1, len(g)): g[i] = min(g[i], 1 - (1 - g[i - 1]) * rel)
    for i in range(len(g) - 2, -1, -1): g[i] = min(g[i], 1 - (1 - g[i + 1]) * rel)
    gain = np.interp(np.arange(len(x)), np.arange(len(g)) * look, g)
    return np.clip(x * gain, -ceiling, ceiling)

def level(x, db=VOICE_LEVEL_DB):
    """One voice line at the common voice loudness."""
    return limit(x * 10 ** ((db - speech_db(x)) / 20))

def process(x, kind, kokoro=False):
    if kind == "computer":
        return band(x, 180, 5500) * 1.0
    if kind == "tape":
        x = band(x, 260, 3600)
        t = np.arange(len(x)) / SR
        return x * (1 + 0.04 * np.sin(2 * np.pi * 0.7 * t)) + band(rng.standard_normal(len(x)), 1500, 8000) * 0.012
    if kind == "room":
        return reverb(band(x, 90, 8000), 0.5, 0.18)
    if kind == "radio":
        return np.tanh(3 * band(x, 450, 2800)) * 0.5 + band(rng.standard_normal(len(x)), 1000, 5000) * 0.02
    if kind == "system":
        return comb(band(x, 200, 5000), 9, 0.35)
    if kind == "entity":
        low = resample(x, 0.86)
        dbl = np.concatenate([np.zeros(int(0.02 * SR)), resample(x, 0.80)])[:len(low)]
        dbl = np.pad(dbl, (0, len(low) - len(dbl)))
        mix = low + 0.45 * dbl + 0.35 * whisperize(low)
        return reverb(mix, 1.6, 0.4)
    if kind == "whisper":
        return reverb(whisperize(resample(x, 0.92)) * 1.5, 0.9, 0.3)
    if kind == "robot":
        return comb(ringmod(band(x, 150, 6000), 55), 6, 0.45)
    if kind == "robot_broken":
        y = comb(ringmod(band(x, 300, 3500), 70), 5, 0.5)
        gate = np.repeat(rng.uniform(0, 1, len(y) // 2205 + 1) > 0.25, 2205)[:len(y)]
        return y * gate + band(rng.standard_normal(len(y)), 2000, 9000) * 0.08
    if kind == "robot_corrupt":
        r = comb(ringmod(band(x, 120, 5000), 40), 8, 0.5)
        e = process(x, "entity")[:len(r)]
        return np.tanh(2 * (r + 0.7 * np.pad(e, (0, max(0, len(r) - len(e))))))
    if kind == "child_wrong":
        up = resample(x, 1.12 if kokoro else 1.22)   # Kokoro's voice: a little less lift
        return reverb(up + 0.15 * whisperize(up), 1.0, 0.35)
    if kind == "memory_wrong":   # Mara: the same distant, wrong echo as Ari's lure, at her own pitch
        return reverb(x + 0.15 * whisperize(x), 1.0, 0.35)
    return x


# ------------------------------------------------------------------ sound effects

def sfx(name, *a):
    t_ = lambda s: np.arange(int(s * SR)) / SR
    noise = lambda s: rng.standard_normal(int(s * SR))
    if name == "static":
        s = a[0] if a else 0.5
        x = band(noise(s), 800, 9000) * (0.3 + 0.7 * (rng.uniform(0, 1, int(s * SR)) > 0.5))
        return x * 0.35
    if name == "radio":
        s = 0.35; t = t_(s)
        return (band(noise(s), 1200, 6000) * 0.4 + 0.2 * np.sin(2 * np.pi * 1800 * t)) * np.exp(-t / 0.15)
    if name == "paper":
        out = np.zeros(int(0.8 * SR))
        for i in range(6):
            s0 = int(rng.uniform(0, 0.6) * SR); L = int(0.08 * SR)
            out[s0:s0 + L] += band(rng.standard_normal(L), 2000, 9000) * np.hanning(L) * 0.2
        return out
    if name == "click":
        s = 0.12; t = t_(s)
        return band(noise(s), 1000, 8000) * np.exp(-t / 0.004) * 0.6
    if name == "wipe":
        s = 2.2; t = t_(s)
        f = 200 + 1800 * (t / s) ** 2
        x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.minimum(t / 0.2, 1) * np.where(t > s - 0.15, (s - t) / 0.15, 1)
        return (x * 0.4 + band(noise(s), 3000, 9000) * 0.1 * (t / s))
    if name in ("footsteps", "iron_steps"):
        n = a[0] if a else 5
        gap = 0.55 if name == "footsteps" else 0.7
        out = np.zeros(int((n * gap + 0.5) * SR))
        for i in range(n):
            L = int(0.25 * SR); t = np.arange(L) / SR
            f = 70 if name == "footsteps" else 55
            step = np.sin(2 * np.pi * f * t) * np.exp(-t / 0.05) + band(rng.standard_normal(L), 300, 2000) * np.exp(-t / 0.02) * 0.4
            if name == "iron_steps":
                step += sum(np.sin(2 * np.pi * 900 * r * t) * np.exp(-t / (0.15 / r)) for r in (1, 2.7)) * 0.15
            i0 = int(i * gap * SR)
            out[i0:i0 + L] += step * (0.5 + 0.5 * i / max(1, n - 1))
        return out * 0.6
    if name == "door":
        s = 1.2; t = t_(s)
        f = 180 + 60 * np.sin(2 * np.pi * 2.5 * t)
        return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.tanh(3 * np.sin(2 * np.pi * 7 * t)) * np.minimum(t / 0.1, 1) * np.exp(-t / 0.8) * 0.25
    if name == "tools":
        out = np.zeros(int(1.0 * SR))
        for i in range(3):
            L = int(0.3 * SR); t = np.arange(L) / SR
            hit = sum(np.sin(2 * np.pi * rng.uniform(800, 2500) * r * t) * np.exp(-t / (0.08 / r)) for r in (1, 2.4))
            i0 = int(rng.uniform(0, 0.6) * SR); out[i0:i0 + L] += hit * 0.15
        return out
    if name == "clank":
        s = 0.5; t = t_(s)
        return sum(np.sin(2 * np.pi * 700 * r * t) * np.exp(-t / (0.12 / r)) for r in (1, 2.76, 5.4)) * 0.2
    if name == "crash":
        s = 1.4; t = t_(s)
        return band(noise(s), 60, 3000) * np.exp(-t / 0.35) * 0.9
    if name == "alarm":
        s = a[0] if a else 5; t = t_(s)
        f = np.where((t % 1.0) < 0.5, 660, 520)
        return band(np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)), 300, 2000) * 0.12 * np.minimum(t / 1, 1)
    if name == "gunshot":
        # crack + body thump, then the ringing in your ears (it carries on over black)
        s = 3.2; t = t_(s)
        crack = band(noise(s), 800, 10000) * np.exp(-t / 0.012) * 1.0
        body = (np.sin(2 * np.pi * 55 * t) * 0.9 + band(noise(s), 80, 800) * 0.6) * np.exp(-t / 0.09)
        tail = reverb(band(noise(0.6), 200, 4000) * np.exp(-np.arange(int(0.6 * SR)) / SR / 0.05), 1.4, 0.6)
        tail = np.concatenate([tail, np.zeros(max(0, len(t) - len(tail)))])[:len(t)] * 0.35
        ring = np.sin(2 * np.pi * 3950 * t) * 0.07 * np.minimum(t / 0.25, 1) * np.exp(-t / 1.6)
        return crack + body + tail + ring
    if name == "boots":
        n = a[0] if a else 6
        gap = 0.52
        out = np.zeros(int((n * gap + 0.4) * SR))
        for i in range(n):
            L = int(0.3 * SR); t = np.arange(L) / SR
            heel = np.sin(2 * np.pi * 85 * t) * np.exp(-t / 0.04) + band(rng.standard_normal(L), 400, 3500) * np.exp(-t / 0.015) * 0.5
            gear = band(rng.standard_normal(L), 2500, 8000) * np.exp(-((t - 0.06) / 0.03) ** 2) * 0.12   # kit rattling
            i0 = int((i * gap + rng.uniform(-0.02, 0.02)) * SR)
            out[i0:i0 + L] += (heel + gear) * (0.85 + 0.15 * rng.uniform())
        return out * 0.6
    if name in ("power_down", "power_up"):
        s = 1.4; t = t_(s)
        L = int(0.15 * SR); tt = np.arange(L) / SR
        clunk = np.zeros(len(t))
        clunk[:L] = (np.sin(2 * np.pi * 70 * tt) * np.exp(-tt / 0.03) + band(rng.standard_normal(L), 1500, 8000) * np.exp(-tt / 0.006)) * 0.9
        if name == "power_down":   # breaker clunk, the mains hum dying away
            env = np.exp(-t / 0.35); f = 120 * (1 - 0.35 * np.minimum(t / 0.6, 1))
        else:                      # breaker clunk, tubes ticking, the hum coming back
            env = np.minimum(t / 0.5, 1) * np.exp(-np.maximum(t - 0.8, 0) / 0.25)
            f = 120 * (0.8 + 0.2 * np.minimum(t / 0.4, 1))
            for k in range(4):
                i0 = int(rng.uniform(0.12, 0.7) * SR)
                clunk[i0:i0 + L // 3] += band(rng.standard_normal(L // 3), 2000, 9000) * np.exp(-tt[:L // 3] / 0.004) * 0.4
        hum = (np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.4 * np.sin(4 * np.pi * np.cumsum(f) / SR)) * env * 0.18
        return clunk + hum
    if name == "servo_roar":
        # servos straining up to a screech, with a grinding metal growl under it
        s = 2.2; t = t_(s)
        f = 160 + 900 * np.minimum(t / 1.4, 1) ** 1.5 + 40 * np.sin(2 * np.pi * 9 * t)
        whine = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.5 * np.sin(2 * np.pi * np.cumsum(f * 1.51) / SR)
        growl = np.tanh(4 * band(noise(s), 40, 400)) * (0.5 + 0.5 * np.sin(2 * np.pi * 23 * t))
        env = np.minimum(t / 0.25, 1) * np.exp(-np.maximum(t - 1.6, 0) / 0.25)
        return (np.tanh(2 * whine) * 0.35 + growl * 0.45) * env
    if name == "iron_run":
        n = a[0] if a else 8
        gap = 0.32
        out = np.zeros(int((n * gap + 0.5) * SR))
        for i in range(n):
            L = int(0.3 * SR); t = np.arange(L) / SR
            stomp = np.sin(2 * np.pi * 48 * t) * np.exp(-t / 0.06) + band(rng.standard_normal(L), 200, 2500) * np.exp(-t / 0.025) * 0.6
            stomp += sum(np.sin(2 * np.pi * 760 * r * t) * np.exp(-t / (0.1 / r)) for r in (1, 2.6)) * 0.12
            i0 = int(i * gap * SR)
            out[i0:i0 + L] += stomp * (0.6 + 0.4 * i / max(1, n - 1))
        return out * 0.7
    if name == "glass_break":
        # the impact, the frame tearing, a shower of glass, shards tinkling down for a while
        s = 3.0; t = t_(s)
        hit = (np.sin(2 * np.pi * 45 * t) * 0.9 + band(noise(s), 60, 1200) * 0.7) * np.exp(-t / 0.12)
        smash = band(noise(s), 1500, 11000) * np.exp(-t / 0.25) * 0.9
        f = 300 - 120 * np.minimum(t / 0.5, 1)
        wrench = np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f) / SR)) * band(noise(s), 200, 3000) * np.exp(-t / 0.3) * 0.35
        tink = np.zeros(len(t))
        for k in range(70):
            i0 = int(min(rng.exponential(0.5) + 0.05, s - 0.2) * SR); L = int(0.12 * SR); tt = np.arange(L) / SR
            fr = rng.uniform(2500, 7500)
            tink[i0:i0 + L] += np.sin(2 * np.pi * fr * tt) * np.exp(-tt / 0.03) * rng.uniform(0.05, 0.2)
        return hit + smash + wrench + tink
    if name == "water":
        s = a[0] if a else 4; t = t_(s)
        return band(noise(s), 300, 4000) * 0.25 * np.minimum(t / 2, 1)
    raise ValueError(name)


def music():
    """Out-of-order Comply records: an old, crackly little waltz on a music box."""
    bpm, beats = 96, 32
    sec = beats * 60 / bpm
    n = int(sec * SR)
    out = np.zeros(n)
    notes = [0, 4, 7, 12, 11, 7, 9, 7, 5, 4, 2, 4, 7, 5, 4, 2, 0, 4, 7, 12, 14, 12, 11, 9, 7, 9, 11, 12, 7, 4, 2, 0]
    for i, k in enumerate(notes):
        f = 523.25 * 2 ** (k / 12)
        L = int(1.6 * SR); t = np.arange(L) / SR
        tone = (np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * 2 * f * t) + 0.12 * np.sin(2 * np.pi * 3.01 * f * t)) * np.exp(-t / 0.45)
        i0 = int(i * 60 / bpm * SR)
        out[i0:i0 + L] += tone[:max(0, min(L, n - i0))]
        if i % 3 == 0:   # bass on the downbeat
            fb = 130.8 * 2 ** ((k % 12) / 12)
            out[i0:i0 + L] += 0.5 * np.sin(2 * np.pi * fb * t)[:max(0, min(L, n - i0))] * np.exp(-t[:max(0, min(L, n - i0))] / 0.6)
    crackle = np.zeros(n)
    idx = rng.integers(0, n, int(sec * 25)); crackle[idx] = rng.uniform(-1, 1, len(idx))
    return band(out, 200, 4000) * 0.35 + band(crackle, 1000, 9000) * 0.5 + band(rng.standard_normal(n), 2000, 8000) * 0.01


# ------------------------------------------------------------------ build

def read_wav(path):
    with wave.open(path) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float64) / 32768
        sr = w.getframerate()
    if sr != SR:   # Kokoro speaks at 24 kHz
        x = np.interp(np.arange(int(len(x) * SR / sr)) * sr / SR, np.arange(len(x)), x)
    return x

def write_wav(path, x, peak=0.9, keep_level=False):
    """keep_level: leave the level as it is (voice files, already levelled), only pulling peaks under the ceiling."""
    x = limit(x) if keep_level else norm(x, peak)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes())

def trim(x, thresh=0.01):
    idx = np.where(np.abs(x) > thresh)[0]
    return x[max(0, idx[0] - 600): idx[-1] + 2000] if len(idx) else x

def main():
    # optional: only rebuild some files, e.g.  MakeTheseusAudio.py END_Silenced SFX_   (name prefixes)
    import sys
    only = sys.argv[1:]
    files = {k: v for k, v in FILES.items() if not only or any(k.startswith(p) for p in only)}
    # 1. speak every distinct line once
    speech = {}
    for segs in files.values():
        for s in segs:
            if s[0] in ROLES:
                key = f"{s[0]}|{s[1]}"
                if key not in speech: speech[key] = f"l{len(speech):04d}"
    use_kokoro = os.path.exists(KOKORO_PY)
    if not use_kokoro and any(r in KOKORO for r in (k.split("|", 1)[0] for k in speech)):
        print("Kokoro environment not found (Tools/.venv-tts): using Windows voices for", ", ".join(KOKORO))
    items, kitems = [], []
    for key, sid in speech.items():
        role, text = key.split("|", 1)
        if use_kokoro and role in KOKORO:
            kitems.append({"id": sid, "voice": KOKORO[role][0], "speed": KOKORO[role][1], "text": text})
            continue
        voice, pitch, rate, _ = ROLES[role]
        items.append({"id": sid, "voice": voice, "pitch": pitch, "rate": rate, "text": text})
    os.makedirs(TMP, exist_ok=True)
    if items:
        jpath = os.path.join(TMP, "lines.json")
        with open(jpath, "w", encoding="utf-8") as f: json.dump(items, f)
        ps = os.path.join(ROOT, "Tools", "tts_synth.ps1")
        subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ps, "-Json", jpath, "-OutDir", TMP], check=True)
    if kitems:
        kpath = os.path.join(TMP, "kokoro_lines.json")
        with open(kpath, "w", encoding="utf-8") as f: json.dump(kitems, f)
        subprocess.run([KOKORO_PY, os.path.join(ROOT, "Tools", "kokoro_say.py"), kpath, TMP], check=True)
    kokoro_ids = {it["id"] for it in kitems}

    # 2. assemble each file
    for name, segs in files.items():
        parts = []
        for s in segs:
            if s[0] == "pause": parts.append(np.zeros(int(s[1] * SR)))
            elif s[0] == "sfx": parts.append(sfx(s[1], *s[2:]))
            elif s[0] == "take":
                x = read_wav(os.path.join(TAKES_DIR, s[2] + ".wav"))
                x = trim(x[int(s[3] * SR): None if s[4] is None else int(s[4] * SR)])
                parts.append(level(process(x, ROLES[s[1]][3]))); parts.append(np.zeros(int(0.25 * SR)))
            else:
                sid = speech[f"{s[0]}|{s[1]}"]
                x = trim(read_wav(os.path.join(TMP, sid + ".wav")))
                parts.append(level(process(x, ROLES[s[0]][3], kokoro=sid in kokoro_ids))); parts.append(np.zeros(int(0.25 * SR)))
        x = np.concatenate([np.zeros(int(0.15 * SR))] + parts + [np.zeros(int(0.3 * SR))])
        dest = os.path.join(VO if name in VO_FILES else OUT, name + ".wav")
        voiced = any(s[0] == "take" or s[0] in ROLES for s in segs)   # sound-effect-only files keep peak normalising
        write_wav(dest, x, keep_level=voiced)
        print(f"{name}: {len(x) / SR:.1f} s, speech {speech_db(x):.1f} dB{'  (screen)' if name in VO_FILES else ''}")
    if not only:
        write_wav(os.path.join(OUT, "MUSIC_OutOfOrder.wav"), music(), 0.7)
        print("MUSIC_OutOfOrder")

if __name__ == "__main__":
    main()
