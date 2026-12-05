# The Theseus Case: voice script

First draft for iterating on. Lines are written to be read aloud. **[Brackets]** are directions, not spoken.
Each recording has a **file name**, so the audio maps straight onto the records and story steps in Unity
(`Assets/Story/...`). Locations match where `VXR > Story > Theseus > Build Theseus Story` puts each record in the scene.

## Cast

| Role | Who they are | Direction |
|---|---|---|
| **HANDLER** | A member of the AAD project team, speaking to you over the computer. | Flat, procedural, uncaring. Reads you instructions like a checklist. You are equipment. Never raises their voice; gets *colder*, not louder. |
| **DR. CARPENTER** | The researcher. Built Theseus. Dead. | Warm, tired, wry; a teacher who talks too much when he's excited. Under it all, grief he keeps on a short leash. |
| **THE ENTITY** | The fae. Never named in game: just "it". | Gentle, courteous, amused, *very* close to the mic. Never lies: every line is literally true. Unhurried, like it has all the time there is. Can be layered/processed later. |
| **THESEUS** | The robot. | Speaks rarely and briefly. Starts broken (fragments, static), ends clear and steady. Process through the record player: thin and boxy at first, fuller by the end. |
| **ARI** | Carpenter's daughter (about 8). | One or two lines only, in a memory. |
| **MARA** | Carpenter's wife. | One line, in a memory (Truth 3), like Ari's: the entity's lure, warm but wrong. |
| **AGENT VOSS / AGENT LEE** | The AAD recovery team. | Professional, tense, radio-compressed. |
| **AAD CLERK** | Reads the intake log. | Bored administrative voice. |
| **AGENT (ending)** | The one sent to silence you. | Calm. Almost polite. |

---

## Intro: court order

`VO_Intro_CourtOrder` (HANDLER, over the loading screen; or on-screen text only)

> HANDLER: Court order four-four-seven-one. Subject is assigned to the Anti-Anomaly Division for the duration of one assessment. Subject will interview the contained unit, determine its nature, and assess its threat level.
> [beat]
> Under the terms of this order, subject will fulfill all requests as given.
> [beat]
> Proceed to the back room.

---

## Prompt 1: Intake

`VO_P1_Handler` (prompt video)

> HANDLER: The unit's core is empty. We're reconstructing its record from evidence. You'll play recordings through it; it's wired as a speaker. Watch how it reacts.
> The intake log is on the table. Play it.

### Comply 1: "INTAKE LOG — UNIT T"
`REC_C1_IntakeLog` (AAD CLERK)

> CLERK: Intake log. Containment site eleven. Unit designation: unknown; project files reference it as "Theseus". Recovered at the scene, kneeling beside the deceased, Doctor Ellis Carpenter. Unresponsive on recovery. Biological material on both manipulators, matched to the deceased.
> Memory core: wiped. Cause of death: undetermined.
> [paper shuffle]
> Recommendation pending assessment.

---

## Prompt 2: The scene

`VO_P2_Handler`

> HANDLER: Noted. Next, the recovery team's recording. Also on the table.

### Comply 2: "RECOVERY — TEAM 2 BODYCAM"
`REC_C2_SceneRecording` (AGENT VOSS, AGENT LEE; radio-compressed, footsteps, flashlight clicks)

> VOSS: Team two, inside. Ground floor's clear.
> LEE: Back room. Door's open. Voss... Voss, there's someone in here.
> VOSS: Hands where I can see them!
> [silence]
> LEE: It's not a someone. It's the machine. Carpenter's machine.
> VOSS: And that's Carpenter.
> [beat]
> LEE: It's got blood on its hands.
> VOSS: Don't let it move. Nobody touches it. Call it in: we found him.

### Entity glitch hint (end of Prompt 2's video, a few frames)
`VO_P2_EntityWhisper` (ENTITY, a whisper under the static)

> ENTITY: You've been asked to listen. Listen to me, then. I left you something on the server rack by the doorway to the hall. Wrapped, like a present.

---

## Prompt 3: The branch

`VO_P3_Handler`

> HANDLER: The access log isn't on the table. Halfway down the hall, there's a row of waiting chairs under the windows. It's on the low wooden pallet across the hall from them. Get it and play it.

### Comply 3: "ACCESS LOG — CORE"
`REC_C3_AccessLog` (synthetic system voice; or HANDLER reading it)

> SYSTEM: Core access. Administrator. Carpenter, E.
> Command: full wipe.
> Confirm? ... Confirmed.
> Wipe complete.

`VO_P3_Handler_After` (HANDLER, after Comply 3)

> HANDLER: Wiped with his own login, after he was dead or dying. It took his credentials. Noted.

### Entity 1: "A GIFT FOR THE FAMILY" (passed on the way to Comply 3)
`REC_E1_AGiftForTheFamily` (ENTITY; soft, delighted, like telling a bedtime story)

> ENTITY: He came to me in winter. Snow on his coat, a list in his pocket, a little girl's handwriting on the list.
> He wanted something that would make the house sing at Christmas. So I showed him a record player: walnut, brass horn, the kind they don't make anymore.
> He asked the price. I told him the truth.
> I said: "I'll give it to you, for your family."
> [beat, amused]
> He said thank you. He *thanked* me. And he carried it home through the snow to a house with the lights on and the table set and no one in it.
> [closer]
> Everything I told him was true. Everything I'll tell you will be true.
> Would you like to know where they are?
> Then come and find what I left in the rubble by the door you came in.

`VO_Handler_React_E1` (HANDLER, after Entity 1)

> HANDLER: That isn't one of ours. Where did you get it?
> [beat]
> You will play what you are asked to play. That's in your order.

---

## Comply route

### Prompt 4
`VO_P4_Handler`

> HANDLER: Carpenter's dictation. The recorder's on the table. Play it.

#### Comply 4: "CARPENTER — DICTATION 41"
`REC_C4_CarpenterNotes` (CARPENTER, dictaphone, tired, late at night)

> CARPENTER: Dictation forty-one. Late. Very late.
> The frame's done. Iron, all of it. No alloys it could find a way around.
> I keep thinking about what I've made. I made it to kill. That's the plain truth of it. It's built to find one thing and end it.
> [long breath]
> If it ever turns, if that thing ever gets its hands on it, I won't be able to stop it. Nobody will.
> [click]

`VO_P4_Handler_After` (HANDLER)

> HANDLER: "Built to kill. Won't be able to stop it." In his own words. Noted.

### Prompt 5
`VO_P5_Handler`

> HANDLER: Last item. The termination order is in the back storage room, through the door behind the unit, on top of the old computer. Bring it here and play it.

#### Comply 5: "ORDER — TERMINATION"
`REC_C5_TerminationOrder` (HANDLER, reading formally)

> HANDLER: Assessment, containment site eleven. Unit "Theseus" present at the death of Doctor Ellis Carpenter. Unit's memory wiped using the deceased's credentials. Creator's records state the unit is built to kill and cannot be stopped if it turns.
> Finding: hostile. Order: decommission.
> [beat]
> Assessment complete.

### Ending: Silenced
`END_Silenced` (HANDLER and the footsteps, from the computer), `END_Silenced_AgentAsk` / `END_Silenced_AgentLast` (AGENT, from the agent himself), `END_Silenced_HandlerReply` (HANDLER). The agent comes up the hall behind you in the blinks of the lights, then walks up beside the table.

> HANDLER: Thank you for your cooperation. Remain seated.
> [the screen goes dark. Footsteps in the hall, unhurried. A door.]
> AGENT: Assessment complete?
> HANDLER [through the computer, far away]: Complete.
> AGENT: Right.
> [to you, quietly, almost kind]: Don't get up.
> [black]

---

## Entity route

### Entity 2: "HE PAID"
`REC_E2_HePaid` (ENTITY; slower, warmer, the darkest one)

> ENTITY: You wanted answers. Here is one.
> The woman's name was Mara. She hummed when she cooked. The girl's name was Ari. Ariadne, if you please. She asked me if I was a snowman, because I was standing so still in the garden.
> They are with me. They are not cold. They do not get older. I keep my bargains.
> [beat]
> And he came looking. Three years with his iron and his books and his little machine, looking. So I gave him what he wanted most. I told him: "Wipe the machine, and you'll be with your family again."
> He did. And he is.
> [whisper]
> I have never lied. Not once. Ask the machine. Oh... you can't. He made sure of that.
> Look on top of the tall server rack by the windows. One more, and I'll show you what the iron was really for.

`VO_Handler_React_E2` (HANDLER)

> HANDLER: Stop. That recording is not authorized.
> [beat]
> Whatever it's offering you, it isn't in your order. Put the requested record on.

`VO_E2_TheseusBreakthrough` (THESEUS: a few words fighting through the static at the end of Entity 2; the first hint of the good ending)

> THESEUS: [static] ...don't... [static] ...thread... [static] ...follow the... [cut off]

### Entity 3: "WHAT THE IRON IS FOR" (locked in)
`REC_E3_WhatTheIronIsFor` (ENTITY; gentle, final)

> ENTITY: He built you to end a thing. That's what he said, in his own voice: built to kill. I heard him.
> And here is a thing, sitting across the table from you. Asking questions. Pulling you apart and putting you back together, piece by piece, like a ship.
> [beat]
> A ship rebuilt from someone else's planks isn't the same ship. You're not his anymore.
> You're mine.
> Stand up.

### Ending: Rampage
`VO_End_Rampage` (THESEUS corrupted, then sound design)

> THESEUS [the entity's cadence in its voice]: Built. To. Kill.
> [the choke lift]
> [it roars (servos screaming), the lights stutter; it runs past you and crashes out through the window: `SFX_RobotRoar`, `SFX_RobotRun`, `SFX_GlassBreak`, played live in the room]
> [it drops to the street and runs off; rain through the broken window]
> [black (`END_Rampage_After`). Far away: alarms, then quiet.]
> ENTITY [very close, pleased]: Thank you.

---

## Truth route

### Truth 1: "THREAD" (passed on the way to Comply 5; safe to play any time)
`REC_T1_Thread` (CARPENTER, recorded earlier, a test of the record-player link; calm, a little sheepish)

> CARPENTER: Testing, testing. Theseus, if this is coming out of your chest, nod. [beat] Good. Okay. Good.
> This is a fallback recording, so if you're hearing it, something's gone wrong. Maybe very wrong.
> [beat]
> You might not remember me. You might not remember you. That's alright. Memory's not where you live. It's where you keep things.
> I've left a thread through this building. The way Ariadne did. If it comes for you, and it will, follow the thread out. Don't fight it in here. This is its labyrinth, not ours.
> [beat, lighter]
> Find the next record, Theseus. Find the one with your name on it.

`VO_Handler_React_T1` (HANDLER)

> HANDLER: ...That's Carpenter's voice. That recording was destroyed with the rest of his project files.
> [beat]
> Irrelevant. Continue the procedure.

`VO_T1_TheseusScreen` (THESEUS, over the family photo on the screen as it wrestles the screen back from the entity)

> THESEUS: [static] ...his... family... [clearer] Record. On the low white crate under the windows, near the entrance. Please.

### Truth 2: "THESEUS"
`REC_T2_Theseus` (CARPENTER at the workbench; tools, a radio playing quietly; he's excited, rambling, happy for once)

> CARPENTER: ...no, no, listen, this is the good part. Every nine years Athens had to send seven boys and seven girls to Crete. Tribute. Fed to the thing in the labyrinth. Everybody just *paid* it. Year after year. That's what gets me. Everyone just paid.
> And one of them, Theseus, the king's own son, says no. Puts himself on the ship. Walks into the dark.
> [a tool clatters]
> And he doesn't get out because he's strong. He gets out because someone who loved him gave him a thread. Ariadne. Same as my... same as Ari.
> [quieter]
> His father told him: if you live, come home under white sails. And he won, and he forgot. Came home under the black ones. And his father saw them and thought he'd lost his son.
> So. Remember things, alright? That's the whole lesson. Win, and remember.
> [beat]
> Oh, and the ship. They kept his ship in the harbour for hundreds of years, replacing every plank as it rotted, until there wasn't a single original board left. People still argue whether it's the same ship.
> [warm]
> I think it is. I think it's the same ship as long as it's still going where it was going.
> [beat]
> That's your name. Theseus. Say it back to me.
> THESEUS [new, small, first time]: ...Theseus.
> CARPENTER [laughing, choked up]: There he is.

`VO_Handler_React_T2` (HANDLER)

> HANDLER: The unit is not your friend. Its name is not relevant to the assessment.
> [beat, colder]
> You're off-procedure. This is being recorded.

`VO_T2_TheseusScreen` (THESEUS, over a clearer family photo, while the entity's static claws at the edges)

> THESEUS: I was there. I was there that night. The last record is on the waiting chairs under the windows, halfway down the hall. Before it takes the screen.

### Truth 3: "FORGIVE ME"
`REC_T3_ForgiveMe` (THESEUS's memory of the night. Carpenter's lines are as Theseus heard them: through iron, in the room. The entity is present. Ari's voice is the entity's lure.)

> ARI [distant, echoing, wrong]: Daddy? Daddy, it's cold in here.
> MARA [distant, echoing, wrong, warm]: Come inside, love. We're both here. We've been waiting for you.
> CARPENTER: Ari? Mara! [running footsteps]
> ENTITY [gentle]: She's quite safe. They both are. Would you like to see them again?
> CARPENTER: Give them back.
> ENTITY: I can't give back what was paid. But I can take you to them. It's very simple. Wipe the machine, and you'll be with your family again.
> [long silence]
> CARPENTER [breaking]: Theseus... I'm sorry. I'm so sorry. Forgive me.
> THESEUS [as it was then]: Doctor. Your heart rate is elevated. Doctor, don't...
> SYSTEM: Command: full wipe. Confirm?
> CARPENTER [whisper]: ...Confirm.
> [the wipe: a rising whine, then nothing]
> [silence. Then Carpenter, so quietly: "Mara?..." A breath. Nothing.]
> ENTITY [satisfied, very close]: There. Together again. I keep my bargains.
> [beat]
> THESEUS [now, present day, clear for the first time]: I didn't kill him. I tried to wake him.

### Ending: Escape
`VO_End_Escape` (THESEUS, then CARPENTER over black)

> THESEUS [standing; steady, full voice]: I'm Theseus. He built me to stop it, not to be it.
> [the lights flicker hard; the entity's static fills the screen]
> THESEUS: It will try to keep you here. This is its labyrinth. Stay close. Don't look back at the screen.
> [walking]
> THESEUS: He left a thread. I remember it now. To the water. It can't follow us across the water.
> [running water, getting louder. Footsteps on stone. Night air.]
> [black]
> CARPENTER [the workbench recording, over black]: ...and he walked out of the labyrinth, because someone left him a thread.

---

## Out-of-order stings (short, reusable)

Comply disks out of order: **no voice**, just music from the record.

Entity or Truth disk out of order: it plays a few seconds, then the jumpscare (unless pulled in time).

| File | Voice | Line |
|---|---|---|
| `STING_Entity_NotYet` | ENTITY | "Not yet. You haven't earned that one." |
| `STING_Entity_Greedy` | ENTITY | "Greedy. I like greedy." |
| `STING_Truth_Corrupt` | THESEUS with the ENTITY layered under it | "That's not... in order... it's getting in... *pull it*—" |
| `STING_Truth_Wrong` | THESEUS | "[static] ...not yet... I don't... remember that yet..." |

## Handler: other reactions

| File | When | Line |
|---|---|---|
| `VO_Handler_Pulled` | You pulled a record off mid-play | "Don't touch the equipment unless instructed." |
| `VO_Handler_Wait` | Long idle at a prompt | "Subject. You have a request. Fulfil it." |
| `VO_Handler_BackOnTrack` | Back to a Comply disk after straying | "Better. Continue." |

---

## Notes for the recording session

- **The Entity never lies.** If a line gets rewritten, check it's still literally true. That's the rule the whole Entity track runs on.
- **Theseus's lines get clearer** the further the Truth track goes: T1's breakthrough is mostly static, T2 has one word, T3 and the ending are clean.
- **Carpenter's lines in T2 and T3** are the emotional core. Record them in one sitting if possible.
- **Ari's line in T3** is the entity imitating her, so the delivery should be *almost* right, a little too even.

## Generated voices (until there are voice actors)

`Tools/MakeTheseusAudio.py` speaks every line and applies each role's processing (radio, computer speaker, entity,
whisper, memory). The female roles, and the Entity, use **Kokoro** (free, Apache-2.0 text-to-speech that runs on this PC);
the rest use the Windows voices (Microsoft David / Zira).

| Role | Kokoro voice |
|---|---|
| Handler | `bf_lily` (Lily, British), speed 0.95 |
| Entity | `bm_lewis` (Lewis, British), speed 0.9 |
| Whisper (the Entity, whispered) | `bm_lewis`, speed 0.9 |
| System (the computer) | `af_aoede` (Aoede, American) |
| Agent Lee | `af_river` (River, American), speed 1.05 |
| Ari | `af_bella` (Bella, American), pitched up |
| Mara | `bf_isabella` (Isabella, British), speed 0.92 |

The voices are set in the `KOKORO` table at the top of `MakeTheseusAudio.py`.

**Setup (once):** make the Kokoro environment, `py -3.12 -m venv Tools/.venv-tts`, then
`Tools/.venv-tts/Scripts/pip install kokoro soundfile`. The model downloads on first use into `Tools/_kokoro_cache`.
These folders are gitignored. Without that environment the script falls back to the Windows voices.

**Rebuild:** run `MakeTheseusAudio.py` with Blender's Python (it needs numpy), optionally with file-name prefixes
(e.g. `REC_E VO_`). Then run `python Tools/MakeTheseusScreens.py` (needs Pillow and ffmpeg) so the prompt videos pick
up the new screen voice-overs.

**Auditions:** `Tools/.venv-tts/Scripts/python.exe Tools/make_voice_samples.py [ROLE ...]` writes one WAV per role
to `Tools/_voice_samples`, with each candidate voice announced.
