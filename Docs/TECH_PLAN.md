# Lulu · Technical Plan

3 November 2026 · Role B (engine). Content comes only from `00_admin/Lulu_Final_Narrative.md`; dates from `Lulu_Final_Project_Plan_v4.md`.

## 1. Engine and packages

| | |
| --- | --- |
| Unity | **6000.0.23f1** (Unity 6, already installed on Roma's PC) |
| Render pipeline | URP 17.0.3, one forward renderer, post-processing on (vignette, depth of field, colour adjustments, lens distortion for the silencing ripples) |
| Input | Input System 1.11.1, read straight from `Keyboard.current` / `Mouse.current` in one static wrapper (`LuluInput`). Keyboard and mouse only. |
| Camera | Our own rig (`LuluCamera`), no Cinemachine. One camera does every shot in the game, which is what "one continuous take" needs. |
| Audio | Unity audio. Until the AI music and recorded sounds exist, everything is synthesised at runtime (`Synth`, `SynthEngine`), so every cue in the narrative already makes a sound. Real stems drop into `Resources/Music/` and replace the synth layer by layer. |
| UI | IMGUI for the greybox (hint, title, sound book, pause, settings). Eva's UI art replaces it in week 4. |
| Git | `roma-luo/lulu`, Git LFS for textures, audio, video, models and fonts (see `.gitattributes`). Unity YAML forced to LF. |

## 2. Folder structure

```
lulu/                      repo root = Unity project
  Assets/
    Lulu/
      Scripts/
        Core/              Game, LuluInput, SpaceStreamer, TimeOfDay, Settings, Beat clock, triggers
        Player/            LuluController, LuluBody (greybox body, hands, surface states), LuluCamera
        Fireflies/         FireflySwarm (columns, orange, river column, cloud), renderer
        Calibration/       SoundSource, CalibrationManager, methods A / C / F / H, palm drawing
        Audio/             Synth, SynthEngine (music), ToneVoice, QueueHarmony, Theme, LuluAudio
        Chapters/          one director per chapter + epilogue
        UI/                hint, title, sound book, pause menu
        Prototype/         calibration lab, test toggles, CSV log
      Editor/              ProjectSetup (URP asset, materials), SceneBuilder (greybox scenes)
      Shaders/             FireflyAdditive (URP, additive, vertex colour)
      Scenes/
      Resources/           Theme/theme_notes.txt, Music/ (stems later)
    Art/Incoming/          Eva's FBX drops (1 unit = 1 m, category_name_vN)
  Docs/                    this plan, playtest notes
```

Each space is its own scene, so Eva and Roma never edit the same file.

## 3. One world, four transition points

All five spaces sit in one world coordinate frame along +Z, towards the tower. Nothing is ever teleported; scenes are loaded and unloaded additively around a persistent `00_Boot` scene, which holds Lulu, the camera, the fireflies, audio, UI, the sun and the distant tower.

| Space (scene) | Z range (m) | Notes |
| --- | --- | --- |
| Wasteland `10_Wasteland` | 0 – 400 | **Changed 2026-11-21 (Roma): an alpine meadow.** A 400 m winding descent (meadow, sea of flowers, a cliff spur into a sea of clouds); start at (0, −0.6, 0), cliff tip at (3, −48.8, 362), cloud top about y −85; gully on the left of the start. The scene keeps its name. Its world is the baked alpine set (`SceneBuilder.Alpine.cs`, `Docs/ALPINE_UNITY.md`). It draws its own far tower (a thin line between the snow peaks) and hides the Boot tower while it is active |
| Library `20_Library` | 360 – 470 | hall centre at z 420, three corridors, back door at z 462 |
| River `30_River` | 470 – 1680 | 1.2 km. First 500 m: a narrow stream (about 9 m) winding ±13 m under a roof of lotus leaves, the tower hidden. Then it straightens and opens to 25 m. The course is `RiverCourse.cs` (DECISIONS 2026-11-11, DECISIONS_LOG 1) |
| Concert hall + tower `40_HallTower` | 1680 – 2100 | white disc of shallow water, hall centre z 1830 (80 m wide, 15 m deep). **Tower axis z 1830**: the tower's base is a dome over the hall, carried by a ring of 16 tall columns (DECISIONS 2026-11-11, DECISIONS_LOG 3 and 13). The spiral stair runs up the inside of the colonnade |
| Distant tower (in Boot) | z 1830 | 320 m tall, always in view outside the tower and outside the river's rowing stretch. One constant: `World.TowerAxis` |

Changed 2026-11-11 (CLI): the river's course and the tower axis (was z 1930, a hundred metres behind the hall). Reason: DECISIONS replaced the four pillars with a dome over the hall on a ring of columns, which cannot be built with the tower standing behind the hall. The Z ranges of the spaces are unchanged.

| # | Transition | Preload when | Switch when | Unload |
| --- | --- | --- | --- | --- |
| 1 | The cliff tip (was: library front door) | when Lulu jumps (inside the cloud) | the cloud fills the frame: `Chapter1Wasteland.OnEnteredClouds` | Wasteland hidden at the switch, unloaded when chapter 3 starts |
| 2 | Library back door | the three library sounds are collected | steps onto the boat (chapter 3) | Library when the boat is 150 m downstream |
| 3 | White disc | boat reaches 60 % of the river | the boat runs aground (chapter 4) | River once Lulu is down in the hall |
| 4 | Stair entrance | same scene as the hall, nothing to load | first step (chapter 5) | – |
| – | Epilogue | Wasteland, Library and River reload during the black silence after the fall, which waits for input anyway | | |

Changed 2026-11-21 (Roma, DECISIONS_LOG 64): chapter 1 ends with a jump off the cliff tip through the clouds onto the start of the next scene. The library scene is to be replaced (by what is not decided) and the landing is being made by Roma's colleague, so transition 1 is **temporary**: inside the cloud Lulu is moved to the present chapter 2 entrance and the meadow is hidden (the library sits at z 354–476, y 8, which overlaps the meadow's z range 57 m above the cliff tip). That is a hidden reposition, against "nothing is ever teleported" above; it stands until the next scene exists, which should sit under the cloud ahead of and below the tip so the fall is real.

Changed 2026-11-21 (Roma, DECISIONS_LOG 67 and 68): the library is out of the route and the next scene after the meadow is the stream (River). Roma wants the fall seen from start to finish, so **there is to be no hidden reposition: the fall is real.** For that the whole meadow with its sea of clouds is to be raised by about 120 m (cliff tip to about y +71, cloud top to about y +35, some 25 m over the stream's roof of leaves; the stream's water stays at y 4.95). Lulu falls about 66 m from the tip to the water (about 30 s at the chapter 1 descent speed of 2.2 m/s) while drifting about 106 m forward, from z 362 to the stream's start at z 468; the cloud is thin wisps round her, never a full white frame. She lands in the first stretch of the stream, which is dug to 8.5 m deep there. **Not yet done in the game:** the meadow's heights in the table above and the temporary reposition stand until chapter 1 is raised.

Changed 2026-11-25 (Roma, DECISIONS_LOG 80): **the route is now meadow → stream (rowing stretch only) → gorge → night desert and lake.** The river's riding stretch, the rush to the tower, the hall, the tower and the epilogue are out of the route; `40_HallTower` leaves the build list and its code stays in place, unused, until Roma has decided where the "never cut" beats go. The tower is no longer a far landmark after chapter 1. **Not yet done in the game**; the table above stands for what is built today. The layout to build:

| Space (scene) | Z range (m) | Notes |
| --- | --- | --- |
| River `30_River` | 468 – about 1000 | the rowing stretch only (`RiverCourse.RowEndZ` 970). The valley mesh and water run some 30 m past 970 so the seam is under the gorge's first leaves |
| Gorge `40_Gorge` (new) | 970 – about 1570 | chapter 4. 600 m along its own centre line (s 0 at the stream's mouth; pool 0–150, shallows 150–300 where the boat grounds, dry 300–430, sink 430–570, mouth 600), swinging about ±30 m in x and climbing about 16 m from the water (y 4.95). Baked from `Tools/blender/gorge/scene_gorge.py` the way chapter 1 was (`Docs/ALPINE_UNITY.md`), with real-time light on the walls (`PAINTERLY_RECIPE.md` section 10). Time of day runs from evening to night with distance walked |
| Night desert `50_NightDesert` (new) | about 1570 – 2200 | chapter 5. A 412 m route from the gorge mouth over a 34 m ridge down to a round lake of radius 220 m; from `Tools/blender/ending/desert_terrain.py` (height map; notes at the end of that file). The far dunes beyond are a matte |

The exact offsets are fixed when the two Blender scenes are exported: both are built round their own origins and get one rigid transform each into this frame, the gorge's s 0 on `RiverCourse.Center(970)` and the desert's start on the gorge mouth. The chapter numbers and the `Chapter` enum values 4 and 5 are kept and renamed (`ConcertHall` → `Gorge`, `Tower` → `NightDesert`), so `-chapter 4` and `-chapter 5` jump to the new scenes.

`SpaceStreamer` does the loading; `StreamTrigger` volumes in each scene call it. Time of day (`TimeOfDay`) is driven by a 0–1 progress value that each chapter sets, from dawn to night.

## 4. Fireflies

One manager, `FireflySwarm`, simulates every firefly on the CPU and renders them through two particle systems used only as billboards (`SetParticles` each frame) with one additive shader.

- **White columns**: one `FireflyColumn` per calibrated sound. Member *k* of column *i* follows a target 0.8 m behind and 1.6 m above Lulu, spread ±1.2 m sideways, each further member 0.38 m back and 0.16 m up, with more lag the further back it is, so each column trails like a kite tail over the camera. All white fireflies blink together at about 1 Hz. Each column has its own tint and its own voice in the queue harmony (`QueueHarmony`), so the harmony thickens as columns are added and thins as they are taken away.
- **Orange**: individual agents with a late, wandering blink and an irregular path. Modes: trail behind the queue, guide (fly 4 m ahead and wait), orbit Lulu, flee to a point, perch. Two oranges within half a metre "talk" in long-short blinks. The first orange is a named entity, reused in chapters 4 and 5.
- **River column**: white-centred, orange-edged members on a wave path; it cannot be absorbed in chapter 4.
- **Cloud**: thousands of orange fireflies as a cheap particle cloud, with modes for the river ribbon, the flight from the hall, the star river up the stair, the summit orbit and the meteor.
- Budget: at most about 500 individual fireflies; the cloud is separate. Fireflies within 0.6 m of the camera fade out.

## 5. Calibration

`SoundSource` components sit in the world (kind: static / moving / overlapping; special: normal / impossible / join / wind / summit). `CalibrationManager` lights the nearest source within 3 m, raises Lulu's hands, shows `Hold RMB · Listen` once, and runs a session while RMB is held: camera close-up on the hands, world audio ducked by 70 %, and a `ToneVoice` that sounds distorted when far from the standard and pure when close.

The method is swappable at runtime: **A** pulse, **C** trace, **F** close hands, **H** pitch. Each method implements the normal case and the five story cases (impossible, overlap, join, wind, summit). Failure follows narrative 0.4 (6 s off for A/H, 1.5 s off the line for C, too fast for F, more than 3 m from a moving source). Success plays the one ding-dong and the shape becomes a firefly that flies into a new column.

## 6. Third-person camera

`LuluCamera` orbits Lulu with the mouse, a full 360°. Defaults from the narrative: 2.4 m behind, 1.5 m high, 0.4 m to the right, slight down-look, FOV 55. It sphere-casts to avoid walls (library corridors). Rig profiles blend for the boat, the climb (low, looking up) and the summit. Any scripted moment (the opening, the crest, the memories, the fall, the lift, the epilogue) is an override pose blended in and out on the same camera, so there are no cuts.

## 7. Controls

| Key | Action |
| --- | --- |
| WASD | walk (W only, one step per press, on the climb) |
| Shift (hold) | jog (not in chapters 4 and 5) |
| Mouse | camera; calibration input while calibrating |
| RMB (hold) | close the hands, calibrate |
| LMB | trace (method C), follow her hand (library memory), first tap in the dark |
| Tab | sound book (pauses) |
| Esc | pause: continue, settings, quit |

Settings: music, effects and voice volume, mouse sensitivity, invert Y. No saving, no chapter select.

## 8. Build order

1. Project, LFS, core systems (input, Lulu, camera, swarm, audio).
2. `90_CalibrationLab`: the four methods with the same five sounds, plus every item on the prototype test table as a toggle, and a CSV log for the playtests.
3. Chapters 1–2 in greybox (8 Nov).
4. Chapters 3, 4, 5 and the epilogue in greybox, streaming, placeholder music layers, timing per chapter (15 Nov).
