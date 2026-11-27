# Lighting & atmosphere

Quest can't afford lots of realtime lights or shadows, so almost everything is **baked**; only two lights are
realtime.

## Lights

| Light | Mode | Notes |
|---|---|---|
| Hall / back-room area lights (`Light_Area.00x_Baked`) | Baked | Soft shadows, bounce, AO. Strength: `AreaIntensityPerWatt` in `HallwayLighting.cs`. |
| Table spot (`Light_Area.001_TableSpot`) | Baked | Narrow spot on the **player's half** of the table only. `TableLightTarget`, `TableSpotAngle`, `TableSpotIntensity`. |
| Flicker (`Light_Area.002_Flicker`) | Realtime, no shadows | Downward spot behind the figure; plays the Blender flicker curve (`FlickerLight`). `FlickerPeakIntensity`, `FlickerAim`. |
| Truck headlight (`FX_PassingLight/PassingSpot`) | Realtime, 512 px hard shadow | Driven by `PassingLightLoop` (below). |
| Moonlight (street only) | Realtime directional, no shadows | Lights only rendering layer 4 (the street). `MoonIntensity`, `MoonColor` in `HallwayStreet.cs`. |

Ambient light is **black** (the night world), so unlit areas — like the hall end behind the player — stay fully dark.

The figure (`Character_Placeholder`) receives **no baked light** on purpose: it's only seen when the flicker or the
truck light hits it.

## The passing truck (`PassingLightLoop`)

On `FX_PassingLight`. The street's kei truck is cloned onto it with its headlight at the front bumper.

| Field | Default | |
|---|---|---|
| `speed` | 6 m/s | ~7.7 s per pass along the near lane of the road |
| `minPause` / `maxPause` | 2 / 10 s | random wait between passes (new value each time) |
| `peakIntensity` | 55 | fades in/out near the ends of the road |
| `castShadows` | on | turn off if the frame rate dips |
| `beamDirection` | forward + toward the windows | |

`DriveNow()` starts a pass immediately (used by the "Call the Car" record).

### What casts the truck light's shadows

Only hand-picked objects, via URP **custom shadow layers** (rendering layer 5 = `Light Layer 5`):
- the car-side wall pieces, pillars and window sections (so light only gets in through the window openings),
- the window frames (real geometry; the window wall textures are alpha cut-outs),
- the figure, the pedestrian silhouette and tree branches outside,
- the table and the items on it.

Glass panes never cast shadows. List: `AddCarShadowCasters` in `HallwayLighting.cs`.

## Windows

The window-wall textures have the openings in their alpha, so the window materials (`Cutout_Window_*`) use alpha
clipping: the openings are real holes. The glass (`Fixed_Glass*`) uses the original grime maps rebuilt as a dirty,
semi-transparent film (`TexturesExtra/Glass_Grime.png`, `Glass_01_Grime.png`).

## Atmosphere

- **Fog:** exponential², near-black, density `0.04` (`FogDensity` in `HallwayAtmosphere.cs`).
- **Dust:** falling from the ceiling over every floor area, plus denser columns under each lamp. Uses the custom
  `VXR/DustScatter` shader: specks glow in any light they pass through (lamps, flicker, truck), additive, invisible in
  darkness. Tweak on `Environment/FX/Dust.mat` (`Realtime Light Scale`, `Baked Light Scale`).
- **Floor fog wisps:** ~30 large faint patches; the most GPU-expensive effect — disable `Atmosphere/Floor Fog *`
  first if needed.
- **Night sky:** generated panoramic skybox (`Environment/FX/night_sky.png`), moon placed where the moonlight comes
  from. Background only (doesn't light the scene). **VXR > Regenerate Night Sky**.

## Baking

**VXR > Bake Lighting** (or Window > Rendering > Lighting > Generate). Settings asset:
`Assets/Scenes/Hallway_Lighting.lighting` — Progressive GPU, 10 texels/unit, 2048 max, non-directional, AO.
Bakes take ~20 s–2 min on an RTX 3080.
