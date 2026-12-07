"""
PLACEHOLDER orientation video for the cell TV (the first scene): the AAD handler briefs subject D-4471 on the
procedure, which is the game's controls told in-world. One card per section, timed to that section's line.

    python Tools/MakeCellOrientation.py        (needs numpy, Pillow, ffmpeg; Kokoro in Tools/.venv-tts for the
                                                handler's chosen voice, else Windows text-to-speech)

Writes Tools/_cell_vo/ORIENT_*.wav and one clip per section, Assets/Story/Cell/Video/ORIENT_*.mp4 (VXR > Cell > Build
Cell Scene puts them on the TV, which waits for the movement choice after ORIENT_2_Movement). Same voice, processing and screen style as the Theseus prompts (MakeTheseusAudio / MakeTheseusScreens).
The script is also in docs/voice-script.md ("Cell orientation").
"""
import os
import sys
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import MakeTheseusAudio as ta      # noqa: E402
import MakeTheseusScreens as ts    # noqa: E402

ROOT = os.path.join(HERE, "..")
VO = os.path.join(HERE, "_cell_vo")
VIDEO = os.path.join(ROOT, "Assets", "Story", "Cell", "Video")
P = ta.P
FOOT = "AAD // SUBJECT ORIENTATION // D-4471"

# (file, card heading, card text, handler lines). Card text is what the subject must remember; the voice is the lore.
SECTIONS = [
    ("ORIENT_1_Subject", "AAD // SUBJECT ORIENTATION",
     "DESIGNATION: D-4471\nSTATUS: ON LOAN UNDER COURT ORDER 4471\n\nSENTENCE SUSPENDED FOR ONE ASSESSMENT.\n"
     "COOPERATION IS NOT OPTIONAL.\n\nATTEND TO THIS BRIEFING.",
     [("HANDLER", "Good morning, D, four four seven one."), P(0.5),
      ("HANDLER", "You are on loan to the Anti-Anomaly Division under court order four four seven one. "
                  "For the duration of one assessment, your sentence is suspended. Your cooperation is not."), P(0.5),
      ("HANDLER", "This briefing covers the procedure. Pay attention. Subjects who don't, don't usually get a second assessment.")]),

    ("ORIENT_2_Movement", "1 // MOVEMENT",
     "TELEPORT: thumbstick forward, aim at the floor, release.\nSMOOTH: the left thumbstick walks you.\n"
     "COMFORT VIGNETTE: narrows your view while you move.\n\nCHOOSE BELOW TO CONTINUE.\n"
     "Change it later: MENU button > Movement.",
     [("HANDLER", "On site, you go where you're sent. There are two ways to get there."), P(0.4),
      ("HANDLER", "Teleport. Push the thumbstick forward, aim at the floor, and let go to step there."), P(0.4),
      ("HANDLER", "Or walk. The left stick moves you smoothly. If walking turns your stomach, switch on the comfort vignette. "
                  "It narrows your view while you move."), P(0.4),
      ("HANDLER", "Choose one on the panel below the screen. Both can be changed later, from the pause menu.")]),

    ("ORIENT_2b_Noted", "1 // MOVEMENT",
     "MOVEMENT SET.\n\nStay inside the site.\nSubjects who wander are retrieved.",
     [("HANDLER", "Noted."), P(0.4),
      ("HANDLER", "Stay inside the building. Subjects who wander off are retrieved, and put back where they started.")]),

    ("ORIENT_3_Seat", "2 // THE INTERVIEW SEAT",
     "In the back room, a bench faces the unit across a table.\n\nTO SIT: point at the bench and PULL THE TRIGGER, "
     "or teleport onto it.\n\nThe record player ONLY works while you are seated.\nWalk away and you stand up.",
     [("HANDLER", "In the back room there is a table. The unit sits on one side of it. There's a bench on the other. That's yours."), P(0.4),
      ("HANDLER", "Point at the bench and pull the trigger to sit. The equipment on the table only works for a seated subject. "
                  "Stand up, and it stops taking records.")]),

    ("ORIENT_4_Flashlight", "3 // ISSUED EQUIPMENT: FLASHLIGHT",
     "On the table, in front of the record player.\n\nGRIP: pick it up.\nTRIGGER: on / off.\n\n"
     "Let go and it clips to your chest, still lit.\nSite power is unreliable. Keep it on.",
     [("HANDLER", "You are issued one flashlight. It's on the table, in front of the record player."), P(0.3),
      ("HANDLER", "Squeeze the grip to pick it up. Pull the trigger to switch it on. If you let go, it clips to your chest. "
                  "You can't lose it, so don't try."), P(0.5),
      ("HANDLER", "Power on site is unreliable. If something moves in the dark, put the light on it, and keep it there.")]),

    ("ORIENT_5_Records", "4 // EVIDENCE RECORDINGS",
     "Evidence is stored on records.\n\nGRIP: pick a record up.\nWHILE SEATED: drop it on the TURNTABLE.\n"
     "It plays through the unit.\nLift it off to stop it.\n\nWATCH HOW THE UNIT REACTS.",
     [("HANDLER", "The evidence has been transferred to records. Squeeze the grip to pick one up."), P(0.3),
      ("HANDLER", "Sit down, and drop it on the turntable. It locks in and plays. The unit is wired as the speaker, "
                  "so you'll hear the recording through it."), P(0.4),
      ("HANDLER", "Watch how it reacts. That is the assessment. Lift the record off to stop it.")]),

    ("ORIENT_6_Requests", "5 // REQUESTS",
     "Instructions arrive on the computer in the back room.\n\nPlay what you are asked to play.\n"
     "Recordings the Division did not issue are not evidence.\n\nNON-COMPLIANCE WILL BE RECORDED.",
     [("HANDLER", "Your instructions will come through the computer in the back room. Play what you're asked to play, "
                  "when you're asked to play it."), P(0.4),
      ("HANDLER", "If you find a recording the Division didn't issue, it isn't evidence. Leave it where it is."), P(0.5),
      ("HANDLER", "Non-compliance will be recorded.")]),

    ("ORIENT_7_Proceed", "ORIENTATION COMPLETE",
     "MENU BUTTON (left controller): pause and settings.\n\n\nWhen you are ready, press CONTINUE.\n\n"
     "Proceed to the back room. Sit. Wait for instructions.",
     [("HANDLER", "That's the procedure. When you're ready, press continue. You'll be taken to the site."), P(0.4),
      ("HANDLER", "Go to the back room, sit down, and wait for instructions."), P(0.6),
      ("HANDLER", "Try not to keep it waiting.")]),
]


def main():
    # 1. the handler's lines, one file per section (MakeTheseusAudio's voices and processing)
    ta.FILES = {name: lines for name, _, _, lines in SECTIONS}
    ta.VO_FILES = set(ta.FILES)
    ta.VO = VO
    ta.TMP = os.path.join(os.environ.get("TEMP", "/tmp"), "cell_tts")
    argv, sys.argv = sys.argv, [sys.argv[0], "ORIENT_"]    # only these files, and not the Theseus music
    try:
        ta.main()
    finally:
        sys.argv = argv

    # 2. one clip per section (the TV plays them in order and waits for the movement choice after ORIENT_2)
    ts.TMP = os.path.join(os.environ.get("TEMP", "/tmp"), "cell_screens")
    os.makedirs(ts.TMP, exist_ok=True); os.makedirs(VIDEO, exist_ok=True)
    for f in os.listdir(VIDEO):   # the old single video
        if f.startswith("Orientation.mp4"): os.remove(os.path.join(VIDEO, f))
    for name, head, body, _ in SECTIONS:
        clip(name, os.path.join(VO, name + ".wav"), ts.terminal(head, body, foot=FOOT))


def clip(name, audio, card, tail=0.8):
    """One still card for the length of the audio + tail seconds."""
    total = ts.wav_len(audio) + tail
    png = os.path.join(ts.TMP, name + ".png"); card.save(png)
    out = os.path.join(VIDEO, name + ".mp4")
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-loop", "1", "-i", png, "-i", audio,
                    "-vf", "fps=30,noise=alls=6:allf=t,format=yuv420p", "-c:v", "libx264", "-crf", "28", "-profile:v", "baseline",
                    "-c:a", "aac", "-b:a", "96k", "-af", "apad", "-t", f"{total:.2f}", "-movflags", "+faststart", out], check=True)
    print(f"clip {name}: {total:.1f} s")


if __name__ == "__main__":
    main()
