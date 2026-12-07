# VXR finalProject

A night-time VR horror scene for **Meta Quest**: an abandoned hallway that leads to a back room where a figure sits
across a table from you. A flickering light behind them reveals their silhouette; a truck's headlights sweep through
the windows from the street outside; dust drifts through the light. Records on the table can be played on the
record player, and each one triggers something in the scene.

- **Engine:** Unity 6000.3.25f1 (Unity 6.3 LTS), URP, OpenXR + XR Interaction Toolkit 3.5
- **Target:** Android / Meta Quest (Quest 3 recommended), 72 fps
- **Scene:** `Assets/Scenes/Hallway.unity` (the only scene in the build)
- **Source art:** built in Blender, exported with the scripts in `BlenderSource/`

## Quick start

1. Install Unity **6000.3.25f1** with the **Android Build Support** module (incl. OpenJDK and Android SDK/NDK).
2. Clone with Git LFS (models, textures and lightmaps are stored in LFS):
   ```
   git lfs install
   git clone https://github.com/JohnBullDog/VXR-finalProject.git
   ```
3. Open the project from Unity Hub, then open `Assets/Scenes/Hallway.unity`.
4. Press **Play** with the XR Device Simulator, or build to a Quest: **VXR > Build And Run On Quest**
   (or **File > Build Profiles > Android > Build And Run**; headset connected over USB, developer mode on).

The build target, player settings and OpenXR (Meta Quest feature group, Touch controller profiles) are already set.
If anything looks off, run **VXR > Configure For Quest**.

## Controls (in the headset)

| Action | Control |
|---|---|
| Teleport | push the thumbstick forward, aim at the floor, release |
| Move / turn | thumbsticks (continuous move, snap turn) |
| Pick up a record | grip button while touching or pointing at it |
| Play a record | drop it onto the turntable (it snaps on and spins) |
| Computer screen | point at it and press the trigger: off → video 1 → video 2 → off |

If you fall under the map or leave the building, you're put back at the hall entrance.

## Documentation

| Guide | What's in it |
|---|---|
| [Scene overview](docs/scene-overview.md) | What's in the scene and where it lives in the hierarchy |
| [VXR editor tools](docs/editor-tools.md) | The **VXR** menu, what each step does, rebuilding the scene, batch mode |
| [Blender pipeline](docs/blender-pipeline.md) | Exporting the hallway and the street from Blender |
| [Lighting & atmosphere](docs/lighting-and-atmosphere.md) | Baked lighting, the flicker, the passing truck, moonlight, fog, dust, sky |
| [Records & events](docs/records-and-events.md) | How the record player works and how to add your own records/events |
| [Video screen](docs/video-screen.md) | The desk computer's screen: playing, adding videos, scripting it |
| [Quest performance](docs/quest-performance.md) | Budgets, settings, what to turn off if the frame rate dips |
| [Troubleshooting](docs/troubleshooting.md) | Known gotchas and how they were solved |

## Use of generative AI

This course permits generative AI with attribution (CSE 4433/6433 syllabus, *AI Policy: Permitted in This Course with Attribution*).

> The author acknowledges the use of Claude (Anthropic) in the preparation of this assignment for writing and debugging
> Unity C# scripts and editor tools, Blender export scripts, project documentation, and converting the author's story
> into the voice script (`docs/voice-script.md`).
>
> The author also acknowledges the use of Kokoro, an open-source AI text-to-speech model, to generate placeholder and
> remaining voice lines (`Tools/kokoro_say.py`, `Tools/MakeTheseusAudio.py`).

Where AI was used is also recorded in the commit history: commits made with Claude end with a
`Co-Authored-By: Claude` line (`git log --grep="Co-Authored-By: Claude"`). The game concept, story, level design and
direction are the author's own. Teammates who used AI tools in their own contributions should add their own statement here.

## Repository layout

```
Assets/
  Scenes/Hallway.unity           the scene (+ Hallway/ lightmaps, reflection probes)
  Scripts/                       runtime behaviour (flicker, passing car, kill box, records)
  Editor/                        VXR menu tools that build/configure the scene
  Environment/Hallway/           hallway FBX, textures, generated materials, light data
  Environment/Street/            street scene FBX + textures
  Environment/FX/                dust shader/material, night sky, particle textures
  Settings/                      URP and project configuration (Quest profile: "Performance URP Config")
BlenderSource/                   Blender export scripts (hallway + street)
docs/                            this documentation
```

Large binaries (`*.fbx`, `*.png`, `*.jpg`, `*.exr`, `*.blend`, ...) are tracked with Git LFS (see `.gitattributes`).
Third-party models and textures in this repo keep their original licenses; the repository is private.
