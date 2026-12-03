# Records & events

Pick a record up, drop it on the turntable, and it snaps on, spins at 33⅓ rpm and fires its **On Play** event.
Take it off (or swap in another) and its **On Stop** event fires.

## The records

| Record | Where it starts | Tint | Effect while playing |
|---|---|---|---|
| Silence | on the turntable | — | nothing |
| Flicker Surge | crate by the bench | amber | flicker light 2.5× faster, 1.8× brighter |
| Call the Car | crate | blue | the truck drives past right away |
| The Reveal | crate | green | flicker light held on: the figure's silhouette stays visible |
| Blood Moon | on a box | red | moonlight and sky turn red |

## How it works

| Piece | Script | Role |
|---|---|---|
| Each record | `XRGrabInteractable`, `Rigidbody`, `BoxCollider`, `RecordData`, `RecordRest` | Grabbable; `RecordData` holds the title and the On Play / On Stop events. `RecordRest` keeps it exactly in place (kinematic) until first picked up, then it's normal physics. |
| `Record Player Socket` | `RecordSocketInteractor` | Snap socket on the platter that only accepts objects with `RecordData`. Shows a ghost preview on hover. |
| `Record Player Socket` | `RecordPlayer` | Spins the seated record and invokes its events. Also has player-level events: `On Record Started (string title)`, `On Record Stopped`. |
| `Record Effects` | `RecordEffects` | The example effects (`FlickerSurgeStart/Stop`, `CallCar`, `LightsOutBlink`, `LightsOutStart/Stop`, `RevealStart/Stop`, `BloodMoonStart/Stop`). |

Records use light probes (not lightmaps) so they look right wherever they're put.

## Adding your own event

Easiest — in the Inspector:
1. Select a record (e.g. `Hallway/Record_Crate_Upper/Vinyl_Record`).
2. In **Record Data**, click **+** under **On Play** (and **On Stop** to undo it).
3. Drag in any object and pick a method — e.g. an `AudioSource` → `Play()` / `Stop()`, a `GameObject` →
   `SetActive`, an `Animator` → `SetTrigger`.

In code — add a public method to `Assets/Scripts/Records/RecordEffects.cs` and wire it in the Inspector, or in
`Assets/Editor/HallwayRecords.cs` (the `Records` table: object name, title, description, tint, play/stop method) so
it survives **VXR > Set Up Records**.

> Note: **VXR > Set Up Records** (and **Set Up Baked Lighting**, which calls it) rewires the events from the table
> in `HallwayRecords.cs`. Inspector-only wiring on the five built-in records is replaced when it runs — add your
> entries to the table, or wire extra listeners on the `RecordPlayer`'s `On Record Started` event instead.

## Adding another record

Any mesh can be a record: add it to the `Records` table in `HallwayRecords.cs` by object name and run
**VXR > Set Up Records**. The tool makes it grabbable, fits a collider, finds the disc's face so it lies flat on
the platter, and wires its events.

## Testing

`VXR.EditorTools.HallwayRecords.TestBatch` (batch mode) plays each record through the `RecordPlayer`, checks the
effect turns on and resets, and runs 3 s of physics to check the records stay put. Results:
`Logs/vxr_records_test.txt`. Grabbing/snapping itself needs Play mode (XR Device Simulator) or a headset.
