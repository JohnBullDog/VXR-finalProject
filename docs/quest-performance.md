# Quest performance

Target: a steady **72 fps** on Quest 3 (Quest 2 may need the cuts below).

## Budget

| Part | Triangles |
|---|---|
| Hallway (after export reductions: vines 35%, wires decimated) | ~705k |
| Street (visible road side) | ~32k |
| **Total** | **~740k** (comfortable on Quest 3; around the limit for Quest 2) |

Draw calls are kept down by static batching of the hallway and merging the street grass into chunks.

## Rendering settings (URP profile "Performance URP Config", Android quality level)

- HDR off, MSAA 4×, render scale 1.0, no depth/opaque textures
- Main-light shadows off; additional-light shadows on (512 px, only the truck light uses them)
- Additional lights **per pixel** (per-vertex would disable cookies/shadows and look blotchy)
- Rendering layers on (used for the street-only moonlight and the truck's shadow casters)
- Shadow distance 15 m
- VR camera clip range 0.05–150 m (depth precision for the distant buildings)
- OpenXR: Meta Quest support, foveated rendering; `QuestPerformance` sets foveation 0.6 and 72 fps

## If the frame rate dips — cut in this order

1. `Atmosphere/Floor Fog *` — disable (large transparent quads = fill-rate cost).
2. `FX_PassingLight` → **Passing Light Loop** → `Cast Shadows` off.
3. Dust: lower `DustPerSquareMetrePerSecond` / `LampDustPerSecond` in `HallwayAtmosphere.cs`.
4. Vines: lower `LEAF_KEEP` in `BlenderSource/export_for_unity.py` and re-export.
5. Foveation: raise `foveationLevel` on `Quest Performance` (up to 1.0).

## Measuring

Use the **OVR Metrics Tool** (Meta Quest Developer Hub) in the headset, or the Unity Profiler connected to the
device over USB (Development Build + Autoconnect Profiler).
