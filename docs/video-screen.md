# Video screen (desk computer)

The old BM86 portable computer on the desk has a working screen.

- **Use it:** point a controller at the screen and press the trigger (select). Each press steps
  **off → clip 1 → clip 2 → … → off**. Clips loop while on.
- **Sound** comes from the computer (3D audio, audible within ~12 m).
- **Off** = a dead, near-black CRT.

## Adding videos

Drop `.mp4` (H.264 + AAC), `.mov` or `.webm` files into `Assets/Videos/`, then run **VXR > Set Up Computer Screen**
(or **Set Up Baked Lighting**). Clips play in file-name order — prefix them `01_`, `02_`, ... to control it.

Quest tips: H.264 baseline/main, ≤ 1280×720 (the screen is ~26 cm wide, 640×400 is plenty), 24–30 fps, mono audio.
`.mp4` files are stored with Git LFS.

The two included clips were generated with ffmpeg as placeholders:
- `01_Static.mp4` — TV static with hiss,
- `02_Message.mp4` — dark screen, "HELLO" / "I CAN SEE YOU" flickering in, low hum.

## Controlling it from other things

`VideoScreen` (on `Computer Screen`) has public methods you can call from any UnityEvent — e.g. a record's
**On Play** / **On Stop** (see [records & events](records-and-events.md)):

| Method | Does |
|---|---|
| `PlayClip(int)` | plays clip *n* (0-based) |
| `Next()` | off → first clip → next → … → off |
| `TogglePause()` | pause / resume |
| `TurnOff()` | stop and switch the screen off |

Fields: `loop`, `playOnStart` / `startClip`, `offColor`.

## How it's built

`HallwayVideo.cs` places a quad just in front of the BM86's screen (measured centre/normal/size constants at the top
of the file), with an unlit material showing `Assets/Videos/ComputerScreen.renderTexture` (512×320). A `VideoPlayer`
renders into it; an `AudioSource` plays the clip's sound; an `XRSimpleInteractable` + `BoxCollider` make it
selectable. The screen is unlit, so it glows in the dark room but doesn't light its surroundings.
