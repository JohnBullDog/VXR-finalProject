# Building the story

The story is a graph of **steps**. You edit it in the **Story Graph** window, with no code involved.

**The loop:** the computer plays a prompt video → the player puts a record on the turntable → the record locks in place and the robot plays that record's recording → the story moves on:

- **Right record:** the next prompt plays.
- **Wrong record:** jumpscare, then game over.
- **End of a branch:** the robot plays a final line, then the screen fades to black and stays there.

A prompt can have several right records, and each one can lead to a different branch.

> **The game's story (Theseus) uses track mode instead of the graph.** See [Track stories](#track-stories-the-theseus-story) below.
> The graph still works for other stories: the Story Director plays the graph only when its **Track Story** field is empty.

## Track stories (the Theseus story)

`Assets/Story/Theseus/Theseus Story.asset` tells the story as three **tracks** of records running side by side:

| Track | Records | Out of order | Ending |
|---|---|---|---|
| **Comply** (the handler's requests) | C1–C5 | plays music, nothing happens | Silenced |
| **Entity** | E1–E3 (E3 is locked in once it's on) | jumpscare (pull it in time to escape) | Rampage |
| **Truth** | T1–T3 (T1 is safe any time) | jumpscare (pull it in time to escape) | Escape |

- Playing the **next** record of any track moves that track on. The screen then shows that step's **Next Prompt** video,
  and the handler can react (**Handler Reaction**). The first track to finish plays its ending.
- A record already played just replays. A record that isn't in the story plays harmlessly.
- Every record is out in the building from the start; the later Entity/Truth ones are traps until their turn.
- The script is `docs/voice-script.md`. The story, records and placement are built by
  **VXR > Story > Theseus > Build Theseus Story In Open Scene** (safe to run again; it rebuilds the records and the asset).

**Placeholder media.** Everything audible and on screen is a placeholder made from the script:
- `Tools/MakeTheseusAudio.py`: text-to-speech voices (run with Blender's Python, which has numpy) into
  `Assets/Story/Theseus/Audio`, and screen voice-overs into `Tools/_theseus_vo`.
- `Tools/MakeTheseusScreens.py`: prompt videos (`Assets/Story/Theseus/Video`) and record labels (`Labels`). Needs Pillow and ffmpeg.

**Swapping in the real voice acting:** save the recording over the placeholder with the **same file name**
(e.g. `Audio/REC_T2_Theseus.wav`). Prompt videos work the same way (`Video/Prompt_C3.mp4`). No rebuild needed.

## First-time setup (once per scene)

1. Open the Hallway scene.
2. **VXR > Story > Set Up Story In Open Scene**. This:
   - switches off the old demo records,
   - creates the **Story Director**, which connects the turntable, the computer screen, the robot dummy and the screen fade,
   - creates `Assets/Story/Main Story` with an example step.
3. Save the scene.

## Opening the story

Double-click `Assets/Story/Main Story`, or use **VXR > Story > Story Graph Editor**.

- **Add a step:** right-click the canvas, or use the **+ Prompt / + Jumpscare / + Ending** buttons.
- **Connect steps:** drag from an output on the right side of a step to the **In** on the left side of another step.
- **Delete a step or connection:** select it and press Delete.
- Undo (Ctrl+Z) works for everything.
- **Check story** lists anything that's missing or broken. Click a line to jump to that step.
- In **Play mode**, the step that's running has a yellow outline.

## The steps

| Step | What it does | What you fill in |
|---|---|---|
| **Start** | The story begins here when the scene loads. | Delay in seconds. Connect **Begin** to the first prompt. |
| **Prompt** | The computer loops a video until a record is put on. | The prompt video (put your hint or context in the video). Then one **choice** per record that matters at this step. |
| **Jumpscare** | The robot lunges at the player, then fade to black: game over. | Optional sound and robot animation. |
| **Ending** | The robot plays a final line, then fade to black, and the game stays there. | The final line recording. |

### Choices (on a Prompt)

Click **+ Add choice** and fill in:

- **Record:** which record picks this choice.
- **Recording override** (optional): play a different recording than the record's usual one, for this prompt only.
- **Robot animation** (optional): an Animator trigger name.

Each choice gets its own output on the right side of the step. Connect it to where the story goes next:

- **Right answer:** connect it to the next Prompt.
- **Several right answers:** give each one its own next Prompt to make branches, or connect them all to the same Prompt.
- **Wrong answer:** connect it to a Jumpscare, or leave it unconnected. **An unconnected output counts as wrong.**

**Other records** handles any record the prompt doesn't list:

- Leave it unconnected for a jumpscare.
- Connect it back to the same prompt to play the recording and keep waiting.
- Or connect it anywhere else.

## Records

Each record has two parts:

1. **A Story Record asset**, which holds the title and the recording of a past event. Create one with right-click > Create > VXR Story > Record, or let the next step make it for you.
2. **The record model in the scene.** Place the model wherever you like, select it, then **GameObject > VXR > Make Story Record**. This makes it grabbable and playable, and creates its Story Record in `Assets/Story/Records`.

Then on the model's **Record Data**:

- **Story:** which Story Record it is.
- **Always Available:**
  - Ticked: it's in the scene from the start and can be played at any time.
  - Unticked: it stays hidden until a prompt that lists it starts, and then it stays out.

Set the record's recording on its **Story Record asset**, not on the model.

## The robot

The robot is the rigged Mixamo model in `Assets/Characters/Robot` (the old dummy, `Hallway/Character_Placeholder`, is still in the scene but switched off). **VXR > Story > Replace Dummy With Robot Model** sets it up, and you can run it again to rebuild it:

- `Robot.fbx`: the model (Humanoid). `Robot.mat`: URP Lit with the robot's textures (2048 for Quest).
- `Animations/Robot_StandUp.fbx`: its first frame is the **Seated** pose (idle and talking).
- `Animations/Robot_ChokeLift.fbx`: **ChokeLift**, the jumpscare.
- `Robot.controller`: the states **Seated**, **Talk** and **Jumpscare**, with the triggers **Talk**, **Idle** and **Jumpscare**.

For the jumpscare, the robot appears about an arm's length in front of the player (**Animated Stop Distance**), grabs them by the throat and lifts. **Animated Jumpscare Seconds** is how long it plays before the Jumpscare step's hold and fade start.

To add another Mixamo animation: copy the FBX into `Animations/`, set its Rig to **Humanoid**, add a state for it in `Robot.controller` with a trigger, and type that trigger into a choice or record. (Running the menu item again rebuilds `Robot.controller`, so add states after your last run, or add them to `RobotModelSetup.cs`.) Choices and records can name their own trigger, for a different animation per recording.

Recordings play from the robot's **Voice** audio source, which is attached to its head bone.

## Restart and Continue

When the screen has faded to black, a menu appears in front of the player. To press a button, point a controller at it and pull the trigger.

- **After a jumpscare (game over):**
  - **Restart** starts the story again from the beginning (the scene reloads).
  - **Continue** fades back in and repeats the prompt the player got wrong.
- **After an ending:** only **Restart**.

The menu is the **Story End Menu** object in the scene, a normal world-space Canvas. You can restyle it however you like, as long as it keeps its Restart and Continue buttons assigned on the **Story End Menu** component. That component also has the title texts and how far in front of the player the menu appears. While the menu is showing, only the menu and the player's hands/controllers are drawn, on black.

## Story Director settings

On the **Story Director** object:

- **Default jumpscare sound:** used when a Jumpscare step has no sound. While it's empty, a generated placeholder noise plays.
- **Screen off while robot talks.**
- **Events** to hook extra effects (lights, sounds) onto a step starting, game over, or an ending.

## Testing without audio or video

Missing recordings make the robot wait 3 seconds in silence, and a prompt with no video leaves the screen off. That means you can lay out and play through the whole story before the recordings and videos exist. **Check story** lists everything that's still missing.
