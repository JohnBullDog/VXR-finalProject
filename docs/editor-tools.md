# VXR editor tools

All scene building is scripted (`Assets/Editor/`), so the scene can be rebuilt after changing the Blender source or
a setting. Everything is under the **VXR** menu.

| Menu item | Script | What it does |
|---|---|---|
| **Set Up Hallway Scene** | `HallwaySetup.cs` | Builds `Hallway.unity` from scratch: instantiates the hallway FBX, colliders, teleport floors, material fixes, the silhouette FX, the XR rig at `PLAYER_START`, then runs the lighting setup. **Replaces the scene** — manual edits in the scene are lost. |
| **Configure For Quest** | `HallwaySetup.cs` | Android target, IL2CPP/ARM64, API 32+, Vulkan, Linear, ASTC; OpenXR loader + Meta Quest feature + Touch controller profiles. |
| **Set Up Baked Lighting** | `HallwayLighting.cs` | Static flags, lights, light/reflection probes, Quest URP settings, window cut-outs + dirty glass, the passing truck, car-light shadow casters, kill box, fog & dust, records. Does not bake. |
| **Bake Lighting** | `HallwayLighting.cs` | Bakes lightmaps (Progressive GPU; ~20 s–2 min). |
| **Set Up Fog And Dust** | `HallwayAtmosphere.cs` | Fog settings, dust emitters, floor fog wisps. |
| **Place Street Outside** | `HallwayStreet.cs` | Places `Street.fbx` with the road along the window wall, hides pieces behind the hallway, adds the moonlight and night sky, sets the VR camera clip range. |
| **Regenerate Night Sky** | `NightSky.cs` | Re-generates the night-sky texture (stars, milky way, moon matching the moonlight). |
| **Set Up Records** | `HallwayRecords.cs` | Makes the records grabbable, builds the turntable socket, wires each record's events. |
| **Set Up Computer Screen** | `HallwayVideo.cs` | Builds the video screen on the desk computer and loads every clip in `Assets/Videos/`. Also run by **Set Up Baked Lighting**. |
| **Render Preview Images** | `HallwayPreview.cs` | Renders still previews to `Logs/vxr_preview_*.png` (hall, bench, window, truck, sky). |
| **Settings > Add Settings Menu** | `SettingsSetup.cs` | Adds the pause / settings menu (volume sliders, Firefly hints) and gives every AudioSource a `SoundVolume` (which slider it follows). Keeps existing settings; run again after adding sounds. A menu built before the current worn-down tech look is rebuilt. Batch: `VXR.EditorTools.SettingsSetup.Batch` (does both Hallway and Cell). |
| **Settings > Preview Pause Menu** | `PausePreview.cs` | Renders the pause menu (`Logs/vxr_pause_preview.png`, plus `_hover.png` with a switch pointed at) and the game over and ending screens (`Logs/vxr_end_preview_*.png`) in a scratch scene; changes no scene. Both menus share the worn-down tech look in `WornUI.cs`: textures in `Assets/Resources/WornUI`, made by `Tools/MakeWornUI.py` (9-slice borders set by `WornUIImport.cs`). Batch: `VXR.EditorTools.PausePreview.Batch`. |
| **Story > Add Firefly Hint** | `Story/FireflySetup.cs` | Adds the firefly swarm and its material and wires it to the Story Director. Batch: `VXR.EditorTools.Story.FireflySetup.Batch`. |
| **Story > Set Up Robot Rampage** | `Story/RampageSetup.cs` | The Rampage ending's break-out: damaged window mesh, glass particles, the robot's run path (grid search for a clear route), its sounds, and the ending set to use it. Batch: `VXR.EditorTools.Story.RampageSetup.Batch`. |
| **Story > Set Up Escape Table** | `Story/EscapeWaySetup.cs` | The Escape ending's way out: where the robot shoves the table barricading the side hallway (`Table_01 (1)`) to (along the wall, whichever side is clear, else back into the room), its walk from the desk (the rampage's path finding), where it stands after, the scrape sound, Static Batching off the table, and Robot Clears The Way on the Escape ending. Run it again after moving the table or furniture. Batch: `VXR.EditorTools.Story.EscapeWaySetup.Batch`. |
| **Story > Set Up Skeleton Stalker** | `Story/StalkerSetup.cs` | The skeleton robot that stalks the player: imports `SkeletonRobot.fbx` as a Humanoid (its 20-bone rig mapped by hand, arms raised to a T-pose for the avatar), the jumpscare clip, materials and animator; puts the `SkeletonStalker` in the scene with its sounds, the vision cones on the Main Camera and the floor points it may appear at. Run again after moving furniture (keeps its tuning). Batch: `VXR.EditorTools.StalkerSetup.Batch`. |
| **Story > Check Stalker Spots** | `Story/StalkerSpotCheck.cs` | Sits the player at the record-player bench looking at the robot and asks the stalker for spots 200 times at each approach distance, then runs 30 appearances in a row. It logs which spots come up and how often one repeats. The stalker never reuses any of its last 4 spots (`rememberSpots`, within `sameSpotRadius` 1.2 m) if anywhere else will do. In a room too small for the wanted distance it picks at random among the farthest good spots. Batch: `VXR.EditorTools.Story.StalkerSpotCheck.Batch`. |
| **Story > Swap Robot Mesh** | `Story/RobotMeshSwap.cs` | Shows the modified robot model (`Characters/Robot/clanker (1).fbx`, from the `bot-replacement` branch) in place of the desk robot's mesh in the Hallway without changing anything about how it plays: the original robot keeps its Animator, animations, IK and script references with its own mesh hidden, and the new model copies its pose every frame (`RetargetedMesh`). Materials as on that branch. **Undo Swap** puts the old mesh back; **Check Swapped Robot Mesh** (`Story/RobotMeshCheck.cs`) plays the Hallway and photographs it seated, standing and running (`Logs/vxr_robotmesh_*.png`). Batch: `VXR.EditorTools.RobotMeshSwap.Batch`. |
| **Story > Dress Back Room** | `Story/BackRoomSetup.cs` | Furnishes the back storage room under "Back Room Dressing". The handler's Request 5 line puts the termination order (C5) on a drawer there, so the downloaded nightstand (`Environment/BackRoom/Drawer`) stands against the back wall facing the glass door, with C5 on top. The oversized old computer is shrunk to the interview-table computer's size and set on a desk (a copy of the interview table) with a stool. Everything else is copies of the Hallway's own props: server racks, crates and a pallet, a tall wooden box, wall electric boxes, cobwebs and floor debris (debris that would land on other props is skipped). It also hangs the teammate's three decorations (glTF models from `com.unity.cloud.gltfast`) where they had them in SampleScene: the fish-bone plaque on the left wall, the fish trophy on the desk and the robot raptor head by the drawer. It also places the **mannequin** (`Environment/BackRoom/Mannequin`, one figure from the downloaded set; script `CreepyMannequin`; fall sound from `Tools/MakeMannequinAudio.py`) just inside the glass door, beside the way in. The first time you walk within about 1.2 m it topples over toward you with a clatter. It stays down until you've seen it lying there and looked away, and gets up only if its standing pose would also be out of sight. It never falls again. While you're in the room with it, each time you look at it and then look away it has a 50% chance to reappear at a random clear spot in the room that you can't see, at least 1.5 m from you, turned toward you, without a sound. "Seen" means in the eye cones with a clear line of sight, and the glass door counts as clear. Looking at it from the hall doesn't move it, so it's still by the door when you walk in. **Story > Check Back Room Mannequin** (`Story/MannequinCheck.cs`) play-tests all of that (`Logs/vxr_mannequin_*.png`). Run it again to rebuild. Batch: `VXR.EditorTools.BackRoomSetup.Batch` (it also bakes the lighting; `VXR_BAKE=0` skips the bake). `PhotoBatch` writes `Logs/vxr_backroom_*.png`. |
| **Cell > Add Gun-Free Epilogue** | `CellEpilogue.cs` | The gun-free Silenced ending (the *guns triggering?* content option, `GameSettings.AvoidGuns`, asked in the cell briefing and in the pause menu): adds the last meal on the cell desk (hidden until then), where the player stands, the execution order clip for the TV (`Tools/MakeExecutionOrder.py`) and the content question panel, without rebuilding the cell. With the option on, the agent never shows his pistol; after his walk-up the hallway fades to the cell, then the Silenced ending screen. **Story > Test Gun-Free Silenced Ending** (`Story/GunFreeEndingTest.cs`) plays it and photographs it (`Logs/vxr_gunfree_*.png`). Batch: `VXR.EditorTools.CellSetup.EpilogueBatch`. |

## Typical workflows

**Changed something in Blender (hallway):**
1. In Blender, run `BlenderSource/export_for_unity.py` (see [Blender pipeline](blender-pipeline.md)).
2. **VXR > Set Up Hallway Scene** (or, if only materials/lights changed, **Set Up Baked Lighting**).
3. **VXR > Place Street Outside**, then **VXR > Bake Lighting**.

**Changed the street in Blender:** run `BlenderSource/export_street.py`; Unity reimports `Street.fbx` and the scene
updates in place. Run **Place Street Outside** if objects were added/removed.

**Tweaked a lighting constant** (top of `HallwayLighting.cs`): **Set Up Baked Lighting**, then **Bake Lighting**.

## Batch mode (no Editor window)

Unity must be **closed** (a project can only be open once). Example:

```
"C:\Program Files\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -batchmode -projectPath . -buildTarget Android ^
  -executeMethod VXR.EditorTools.HallwayLighting.SetupAndBakeBatch -logFile Logs/bake.log
```

| Entry point | Does | Report |
|---|---|---|
| `VXR.EditorTools.HallwaySetup.RunAllBatch` | Configure for Quest + set up the scene | `Logs/vxr_setup_report.json` |
| `VXR.EditorTools.HallwayStreet.PlaceBatch` | Place the street | `Logs/vxr_street_report.txt` |
| `VXR.EditorTools.HallwayLighting.SetupAndBakeBatch` | Lighting setup + bake | `Logs/vxr_lighting_report.txt` |
| `VXR.EditorTools.HallwayPreview.CaptureBatch` | Preview renders (needs graphics: no `-nographics`) | `Logs/vxr_preview_*.png` |
| `VXR.EditorTools.HallwayLighting.KillBoxTestBatch` | Drops the rig out of bounds, checks the respawn | `Logs/vxr_killbox_test.txt` |
| `VXR.EditorTools.HallwayRecords.TestBatch` | Plays every record, checks its effect; 3 s physics settle test | `Logs/vxr_records_test.txt` |

Recommended order for a full rebuild: `RunAllBatch` → `PlaceBatch` → `SetupAndBakeBatch`.

`Logs/` is git-ignored.
