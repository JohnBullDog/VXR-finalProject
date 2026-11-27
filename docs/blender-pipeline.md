# Blender pipeline

Two Blender files feed the project. Neither `.blend` is in this repository; the export scripts are.

## Hallway — `BlenderSource/export_for_unity.py`

Source: `Asset.blend` (the hallway, back room, props, vines, wires, record player...).

Run in Blender (Scripting tab, or through the Blender MCP add-on):
```python
exec(open(r"<project>/BlenderSource/export_for_unity.py").read())
```

Writes to `Assets/Environment/Hallway/`:

| File | Contents |
|---|---|
| `Hallway.fbx` (+ `Hallway.fbm/` textures) | The static environment, modifiers applied. Vine leaves are thinned to 35% and the cable tubes decimated for Quest (export-only modifiers; the .blend isn't changed). |
| `FX_PassingLight.fbx` | (legacy) keyframed car-light rig — the car is now script-driven. |
| `FX_Silhouette.fbx` | The pedestrian silhouette animation (loops). |
| `hallway_lights.json` | Light list (type, color, power, size) keyed by marker name. |
| `flicker_Area.002.json` | Per-frame energy of the flickering light (one loop). |

Markers exported as empties: `LM_<light>` + `LM_<light>_Aim` (light position/direction) and `PLAYER_START` +
`PLAYER_START_Aim` (spawn point/facing). Blender (x, y, z) imports as Unity (x, z, y).

## Street — `BlenderSource/export_street.py`

Source: `AureedBuilding.blend` (BackStreet). The original is ~9M triangles, almost all grass particles. In the
.blend, these were added (non-destructive):

- `VXR_Grass_LOD` decimate on the three grass clump objects (1,596 → 94 tris each),
- `VXR_density` vertex group on the `WATER` emitter: grass density fades away from the window side,
- particle counts at 40% (original stored as `VXR_orig_count` on each particle settings block).

The export script then:
- applies modifiers, merges grass instances into ~45 chunk meshes (one per clump type per 8 m cell),
- adds a **flipped back side** to every building mesh (many faces point inward; Unity culls back faces),
- skips the sky dome, downscales textures over 2048 px (the 102 MB poster BMP becomes a 0.5 MB JPG),
- writes `Assets/Environment/Street/Street.fbx` (+ `Street.fbm/`).

Notes:
- Don't decimate the buildings (it created overlapping/degenerate faces that flickered).
- Exported object names get Blender's numeric suffixes (e.g. `Plane.034`), so Unity code finds things by
  **material** (the truck = material `car`), not by name.
- In Unity, **VXR > Place Street Outside** turns the street −90° so the main road runs along the window wall.
  Only the road side is kept active (~32k tris); the grass lot and buildings behind the hallway are disabled.
