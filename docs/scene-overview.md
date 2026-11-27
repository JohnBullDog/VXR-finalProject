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
