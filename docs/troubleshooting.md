# Troubleshooting & gotchas

Things that went wrong while building this project, and the fixes — useful if you change the tools.

## Lighting / rendering

| Symptom | Cause | Fix |
|---|---|---|
| Realtime lights blotchy; cookies and shadows do nothing | URP `Additional Lights` was **Per Vertex**. In `LightRenderingMode`, `1 = PerPixel`, `2 = PerVertex`. | Set to Per Pixel (the lighting tool uses the enum, not a number). |
| Realtime shadows never appear beyond a couple of metres | The template's **shadow distance was 2.5 m**. | 15 m. |
| A mesh never casts a shadow | Its material uses **URP/Unlit**, which has no ShadowCaster pass. | Use a Lit material (even for shadow-only objects). |
| Glass blocks the truck light | Transparent Lit materials still have a ShadowCaster pass. | `_CastShadows = 0` **and** disable the ShadowCaster pass (URP re-derives the pass from `_CastShadows`). |
| Light leaks through solid walls | No realtime caster blocked it. | The car-side wall pieces are on the truck light's shadow layer; window openings are alpha cut-outs. |
| Distant buildings flicker | VR camera near 0.01 / far 1000 → poor depth precision. | 0.05 / 150. |
| Building walls missing or black from some angles | Single-sided faces pointing inward. | `export_street.py` adds flipped back faces. |
| Building faces overlap/flicker after decimation | Collapse decimation on the buildings. | Don't decimate the buildings. |
| Dust invisible / black | Lit particle shading on camera-facing quads lit from behind. | Custom `VXR/DustScatter` shader. |
| The hall end isn't black | Ambient light. | Ambient stays black; only lights add light. |

## Editor scripting

| Symptom | Cause | Fix |
|---|---|---|
| `MissingComponentException` right after "adding" a component | `GetComponent<T>() ?? AddComponent<T>()` — Unity objects override `==`, so `??` never adds. | Explicit `if (c == null) c = AddComponent<T>()` (`GetOrAdd<T>` helper). |
| Batch command exits immediately / can't open project | The Unity Editor has the project open. | Close Unity first. |
| Street objects not found by name | Blender export renames objects (`Plane.010` → `Plane.034`). | Find by material (`car` for the truck). |
| Records tip over at start | Record sleeves had colliders removed; records were resting on them. | `RecordRest`: kinematic until first grabbed. |

## Project

- **Git LFS required** — without it, models/textures check out as small pointer files.
- The Quest is on the **"Low"** quality level → URP asset **Performance URP Config**. Edit that one, not
  "Quality URP Config".
- `Assets/Scenes/New Lighting Settings.lighting` is an unused, uncommitted leftover; safe to delete.
