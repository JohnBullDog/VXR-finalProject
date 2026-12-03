# Scene overview

`Assets/Scenes/Hallway.unity` — top-level objects in the hierarchy:

| Object | What it is |
|---|---|
| **Hallway** | The environment from Blender (`Environment/Hallway/Hallway.fbx`): hall, back room, props, vines, wires, the figure (`Character_Placeholder`), table, records, record player. Static, lightmapped, mesh colliders. Also contains marker empties `LM_*` (light positions) and `PLAYER_START`. |
| **Lights** | Baked area lights, the baked table spot (`Light_Area.001_TableSpot`, lights only the player's side of the table) and the realtime flicker spot (`Light_Area.002_Flicker`, behind the figure). |
| **FX** | `FX_Silhouette` (pedestrian silhouette animation) and `FX_PassingLight` (the truck + headlight that drives past). |
| **Complete XR Origin Set Up Variant** | The player rig from the VR template (camera, controllers, teleport/move/turn). Starts at the hall entrance facing down the hall. |
| **Street** | The street outside the windows (`Environment/Street/Street.fbx`): road, curb, apartment block across the road. Pieces that would sit behind the hallway are disabled. |
| **Moonlight (street only)** | Faint directional light that lights only the street (rendering layer 4). |
| **Light Probes / Reflection Probes** | Baked probes for moving objects and reflections. |
| **Atmosphere** | Dust emitters (ceiling, lamp columns) and low floor-fog wisps. |
| **Record Player Socket** | Snap socket on the turntable platter + `RecordPlayer` (spins records, fires their events). |
| **Record Effects** | Example effects the records trigger. |
| **Computer Screen** (child of `Hallway/BM86_Portable.001`) | Video screen on the desk computer: `VideoScreen` + VideoPlayer → render texture, 3D audio, point & select to step through the clips. See [video screen](video-screen.md). |
| **Kill Box** | `OutOfBoundsGuard`: respawns the player at the start if they fall under the map or leave the building. |
| **Quest Performance** | Sets foveated rendering and the 72 fps target at runtime. |
| **Robot** | The rigged Mixamo robot in the dummy's chair (`Assets/Characters/Robot`, set up by **VXR > Story > Replace Dummy With Robot Model**). Seated idle/talk; Superhuman Choke Lift for the jumpscare. Servo sounds on its chest, voice on its head. |
| **Theseus Records** | The story's 11 records (Comply 1–5, Entity 1–3, Truth 1–3), placed where the script says they are. Built by **VXR > Story > Theseus > Build Theseus Story In Open Scene**; the Story Director plays `Assets/Story/Theseus/Theseus Story.asset`. See `Assets/Story/HOW TO BUILD THE STORY.md` and `docs/voice-script.md`. |
| **Flashlight** | Lies on the table, at the front edge by the record player. Grip to pick it up (held by the handle, beam forward), trigger to switch it on/off. It can't be lost: once picked up, letting go puts it in a holster on the player's chest (still on, shining the way they face); grab it from there again. Its **Holster Anchor** field can later point at an IK body's chest. Realtime spot light with soft shadows (turn **Cast Shadows** off on it if the frame rate dips). Built by **VXR > Props > Add Flashlight**; the model is a placeholder made of primitives. Its `Grip Attach` child is the handle pose, ready to be a hand target for a future IK body. |
| **Bench Seat** | Makes the bench at the table a seat: point at it and press the trigger (or step up to it) to sit; teleport or walk away to stand. The view drops to seated eye height whatever the player's real height. The record player only takes or gives back records while seated. `Hips` / `Eye Point` and the seat's On Sat / On Stood events are the hooks for a future IK body. Built by **VXR > Props > Add Bench Seat**. |
| **AAD Agent** | The SWAT agent who silences the player in the **Silenced** (comply) ending (`Assets/Characters/Agent`; `StoryAgent`). Hidden until that ending: the lights blink out and he's down the hall behind the player, then nearer, then he walks up beside the table (Rifle Walk To Stop), asks the handler "Assessment complete?", raises his rifle (IK) and shoots; cut to black. His night-vision goggles glow in the dark. Spawn spots are `AAD Agent Points` (move them to change where he appears). Built by **VXR > Story > Set Up Agent And Lights Out** (run it again after changing anything in `Characters/Agent`). |
| **Lights Out** | The power-cut event (`LightsOut`): blinks the lights out so characters can move or appear unseen. See [lighting & atmosphere](lighting-and-atmosphere.md#lights-out). |
| **Robot Rampage** | The **Rampage** (Entity) ending. After "Built. To. Kill." the robot stands, roars while the lights stutter, runs past the player (between the table and the boxes) and crashes out through the left column of the window wall beside it, drops to the street and is heard running off; then the alarms over black. `RobotRampage` (the run path is `Robot Rampage/Rampage Path`), `WindowBreak` swaps `Window_02.001` for its damaged copy (`Environment/FX/Window_Broken.asset`: that column's glass and bars knocked out, jagged shards left in the frame), bursts the glass (`Glass Out`, `Glass In` which stays on the floor, `Dust`) and makes the rain at that window louder. Animations (`Characters/Robot/Animations`): **Roar** = Mixamo "Mutant Roaring", **Run** = the running strides of "Standing Jump Running To Run Forward" (frames 36–57, one looping cycle, about 4.5 m/s; set in `RobotModelSetup.Ranges`), **Leap** = "Unarmed Jump Running", started 0.2 s in and played at 1.5x so it takes off from the run; its feet clear the sill by 16–27 cm. Swap a clip by replacing its file and running **VXR > Story > Rebuild Robot Animations**; a missing one is skipped (it keeps its standing pose). Built by **VXR > Story > Set Up Robot Rampage** (run it again after moving the robot or furniture). |
| **Scene Audio** | Built by **VXR > Audio > Set Up Scene Audio** (run it again to rebuild): rain at the window-wall windows, fluorescent hum at each overhead light (`LightHum`; the flicker light buzzes and crackles with its flicker), very quiet city ambience out on the street. The truck's engine is on `FX_PassingLight/Engine Audio` and plays only while it drives. Sounds are in `Assets/Audio/Scene`, generated by `Tools/MakeSceneAudio.py`; replace any file with a recording of the same name. |
| **Settings Menu** | The pause menu (`SettingsMenu`). Press **Menu** on the left controller (Escape on a keyboard) to open or close it: the game freezes (time, sound, the computer video) and the menu shows on black. It has **Sound Effects**, **Voices** and **Music** volume sliders and the **Firefly hints** switch (off by default). Settings are saved between sessions (`GameSettings`, PlayerPrefs). Every AudioSource has a `SoundVolume` saying which slider it follows (voices: robot, agent, computer; the rest are effects); the robot's speaker switches to Music for out-of-order record music. The hums and the truck engine follow the Effects slider in code. Built by **VXR > Settings > Add Settings Menu**; run it again after **Set Up Scene Audio** or adding sounds, so new sources get a slider. |
| **Firefly Hints** | When the player hasn't played a record for 90 s (Story Director > **Firefly Hint Seconds**), fireflies drift in and circle the next record of **every** track that isn't finished, so all the ways forward show, whichever track the player is on. Each track has its own swarm (`Firefly Hints/Fireflies - Comply`, `- Entity`, `- Truth`) with a slight tint: Comply warm gold, Entity ember orange, Truth cool mint (`FireflyHint.color`; defaults in `FireflySetup.TrackTint`). A swarm scatters while its record is held; all scatter when a record goes on, and the wait starts over (picking up any record also restarts it). Only when **Firefly hints** is on in the Settings Menu. `FireflyHint` + the `VXR/Firefly` glow shader (`Environment/FX/Firefly.mat`) and a faint tinted point light per swarm. Built by **VXR > Story > Add Firefly Hint** (run it again after adding or renaming tracks). |

## The story beats

- **Entrance (start):** the end of the hall behind you is pitch black. Ahead, pools of light down the hall.
- **The table:** a narrow baked spot lights only *your* side of the table. The figure across from you gets no baked
  light at all — it's only revealed by:
  - the **flicker** behind it (silhouette against the lit door/wall), and
  - the **truck's headlights** sweeping through the windows (window-bar shadows, the figure's shadow on the wall).
- **Outside:** a road right outside the windows, an apartment block across it, a moonlit night sky. A kei truck
  drives past every few seconds (random 2–10 s gap).
- **Records:** play them on the turntable to change the scene (see [records & events](records-and-events.md)).

## Coordinates

Unity world space: the hall runs along **+Z** (entrance z ≈ 1, back room z ≈ 20–27), the window wall is at
**x ≈ −4.6** with the street beyond it (−X), the hall floor is at **y = −1.0**, ceiling y ≈ 2.65.
