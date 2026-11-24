# Lulu in the leaf boat (chapter 3, 30_River) — 2026-11-23

## What is where
| File | What |
|---|---|
| `Assets/Art/Generated/prop/prop_boat_v2.fbx` | Tripo's lotus leaf ×2.7 then ×0.85 about the seat, texture baked to vertex colour; one thin lotus stem a side, grown from the rim, curling 1¼ times round the oar (curl r 3.2 cm, tube 5.5 mm; 3.3–4.5 mm round the shaft at every angle the oar takes). Model space = prefab space; the scene's hull sits at boat-local y −0.16. |
| `Assets/Art/Generated/prop/prop_oar_v2.fbx` | Plain wooden oar, pivot at the centre of the curl, +Z out to the blade. Handle r 1.6 cm, one even round (no knob: it slides out through the closed fist). |
| `Assets/Art/Boat/Lulu_Boat.fbx` | `Lulu_Board` (3.3 s: jump, land on her feet, sit down, take the oars), `Lulu_RowIdle` (4 s loop), `Lulu_Row` (2.4 s loop). char_lulu_v03's own skeleton. **Imported Generic, no avatar** (LuluBoatImport). |
| `Scripts/Player/LuluBoatPose.cs` | Samples the three clips onto her bones in LateUpdate (order −50), over the Animator. Fades, row/idle mix, letting go of the oars for the story's gestures (two-bone reach). |
| `Scripts/Chapters/Boat.cs` | Leaf constants; oars aimed from their stem's curl through her fists; slide/swing when she lets go. |
| `Scripts/Chapters/Chapter3River.cs` | `Board()`: walk to BoardSpot, `pose.Board()`, switch to the seat at 3.18 s, `pose.Sit()`; the player clicks the boat to board. Update: grip/slide from the pose. |
| `Scripts/Player/LuluBody.cs`, `Core/ArtSlots.cs`, `Editor/ArtPipeline.cs`, `Editor/LuluBoatImport.cs` | Slots `luluBoard / luluRowIdle / luluRow`, filled by Refresh Slots from `Assets/Art/Boat/Lulu_Boat.fbx`. |

## Boat-local numbers (Boat.cs)
- the leaf is Tripo's leaf at 85 % of the earlier size, scaled about the seat point (the seat did not move); the oars are 85 % long too (inboard 0.578 m, outboard 1.275 m; her fist at 0.43 m from the pivot)
- seat (0, 0.07, −0.35) — her clips are made against it; she sits on the leaf itself: thighs 120°, knees 21.7°, bottom and feet resting 2–3 mm over the leaf
- oar pivot ±(0.7565, 0.3761, −0.1715); rest sweep −20°, dip 11.5°; slide out 0.45 m when she lets go; stroke sweep −12° (catch) → −28° (release)
- BoardSpot (1.24, 0.75, −0.45), yaw −90 (on the jetty top, 0.75)
- bow (0, 0.193, 0.84) — the dog, on the leaf floor
- Board: lands standing at 1.30 s, sits down 1.30–2.05 s, grips the oars at 2.76 s, switch to the seat at 3.18 s; camera follows the jump 0.62 → 1.30 s

## Why the clips are not Humanoid
Measured in Unity (2026-11-23): played as Humanoid, the joints land where they should (0.2 mm) but Unity
re-expresses the pose in muscle space — arm/leg twist is redistributed and the fingers re-curled along the humanoid
axes. That put her skin up to 1 cm into the leaf and opened her fists ~5 cm around the handles.
Sampled as Generic on the same skeleton (through a hidden copy of it: sampled straight onto a GameObject with a
humanoid Animator, Unity treats the Hips specially), bones match the authored clip to 0.16 mm.

## Things found in Unity that are not about the boat
- char_lulu_v03's **right shin** is bound 12° (about the knee axis) off the FBX's TransformLink in Unity's import.
  Every animation shows it; the boat clips were checked with Unity's own bindposes.
- On this avatar `LeftLittleDistal` is not the bone the clip calls the left little distal: Boat.cs finds the fists
  from the hand bones only (`GripLocalL/R`), never from finger joints.
- `SkinnedMeshRenderer.BakeMesh(mesh, true)` leaves the model root's scale out (k = 1.088 here).

## Checked (Unity 6000.0.23f1, 30_River + 00_Boot lighting, game Lulu built like CharacterModel.Attach + Fit(1.1))
Every frame at 60 fps of: stand → board → sit → row → stop → row → stop → cup a sound → hands back → row →
stop → reach to the reflection → hands back. Minimum clearances: Lulu over the leaf 2.5 mm (bottom and feet resting on it), oars vs Lulu
0.41 mm (the fist round the handle), oars vs leaf 0, oar vs stem curl ≥ 3.3 mm, jetty 0. Row⇄idle blends at every phase (offline,
Unity's skinning): ≥ 0.34 mm.
