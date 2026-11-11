# Lulu — Final Project Plan

ADV 9672 Proseminar in Mediums

| | |
| --- | --- |
| Prepared for | Eva, for review and approval |
| Prepared by | Roma |
| Date | 3 November 2026 |
| Version | Draft 4 — the new story (Lulu Final Narrative), about 38 minutes |
| Supersedes | Draft 3 (approved 24 October), which planned the earlier script (home, city, museum, school); move it to 99_archive once this draft is approved |
| Source of truth for content | `00_admin/Lulu_Final_Narrative.md` (the execution version of the narrative) |

What changed from Draft 3: the story itself has changed. Lulu no longer lives in a robot city. He walks across an empty planet towards a white tower, calibrating sounds into fireflies, and the earlier script, its nine beats, its seven mechanics and its six spaces no longer apply. Everything about content in this plan now comes from the narrative document, which already settles the camera, the controls, every interaction and the timing of each chapter. This plan covers only what the narrative does not: dates, who does what, risks and what we cut if we run late. The submission date is unchanged. The milestones keep their dates where possible, but what each one means is redefined in section 01.

## Contents

1. Plan at a glance
2. What the narrative asks for
3. Weekly plan
4. Roles and handoffs
5. Risks, buffer and cut order
6. Submission, open questions and approval

---

## 01 · Plan at a Glance — Five Weeks to 10 December

The final project is due on 10 December 2026 at 11:59 pm. We will build the whole narrative at full quality in about 38 minutes of play. The game is third person, keyboard and mouse only, one continuous take with no cuts or loading screens, from the wasteland at dawn to the meteor falling back onto the same wasteland.

> **The one decision that shapes everything else: calibration, by 8 November**
> Calibrating a sound with both hands is the game's core interaction, and it is still open. The narrative defines two prototypes (A, slow tuning; C, tracing the line), and its appendix A lists eight more. We build four of them (A, C, F, H) in one test scene this week and choose one on 8 November. Every chapter is built on that choice, so nothing else is allowed to delay it.

### Milestones

| Date | Milestone | What it means now |
| --- | --- | --- |
| 8 Nov | Prototype | Calibration chosen after testing four prototypes; third-person camera and the firefly queue working; chapters 1 and 2 in greybox; the main theme locked |
| 15 Nov | Alpha | The full route plays from the opening to the last shot in greybox, every interaction working, play time measured per chapter against 38 minutes; the wasteland at final art |
| 22 Nov | Art complete (internal) | All five spaces, Lulu, the dog and the robots at final art; music stems and "Lulu." in the game |
| 25 Nov | Beta | Content complete; nothing new is added after this date |
| 7 Dec | Content freeze | Only crash-level bugs are fixed |
| 8–10 Dec | Buffer | Packaging, rehearsal and test uploads only |
| 10 Dec, 11:59 pm | Submission | We aim to submit by noon |

Compared with Draft 3, the full-route greybox moves from 8 November to 15 November, because the story changed two weeks into the plan. Alpha therefore asks for one space at final art instead of three, and the remaining art is concentrated in the week to 22 November.

### Figure 1 · Schedule by workstream, 3 November – 10 December 2026

| Workstream | Start | End |
| --- | --- | --- |
| Calibration prototypes and choice | 3 Nov | 8 Nov |
| Core systems (camera, queue, calibration, streaming) | 3 Nov | 15 Nov |
| Greybox, chapters 1–2 | 5 Nov | 8 Nov |
| Greybox, chapters 3–5 and epilogue | 9 Nov | 15 Nov |
| Art bible for the new world | 3 Nov | 8 Nov |
| Art: Lulu, dog, robot body, wasteland | 6 Nov | 15 Nov |
| Art: library, river, concert hall, tower | 12 Nov | 22 Nov |
| Music: main theme, then chapter variations and stems | 3 Nov | 22 Nov |
| Beta and playtest | 25 Nov | 29 Nov |
| Polish and performance | 30 Nov | 6 Dec |
| Trailer (in-game footage) | 16 Nov | 4 Dec |
| Content freeze | 7 Dec | milestone |
| Buffer | 8 Dec | 10 Dec |
| Submission | 10 Dec | deadline |

---

## 02 · What the Narrative Asks For — Chapters, Spaces and Systems

### Six parts, about 38 minutes

The minutes come from the narrative (section 0.10). They are targets; the real figures come from timing the greybox on 15 November.

| Part | Space · time of day | Target | What the player does | Fireflies |
| --- | --- | --- | --- | --- |
| 1 | Wasteland · dawn | 6 min | Learns to calibrate; fails to calibrate the first orange firefly; chases a tumbleweed; walks as the ground turns green | +2 white columns, +1 orange |
| 2 | Library · morning | 7 min | Calibrates pages, footsteps and a conversation; the first memory (her hand guides his finger); the mechanical dog wakes | +3 white, about +13 orange |
| 3 | River · noon | 8 min | Rows, then rides; joins sounds without straightening them; the second memory; holds the wind and lets it go | a "river" column, thousands of orange |
| 4 | Concert hall · dusk | 6 min | Loses every white column; tries to catch them; the orange fireflies flee; the music box slips by one beat | all white lost, all orange flee |
| 5 | Tower · night | 8 min | Climbs one step per beat; falls; absolute silence; taps twice in the dark; meets her; is lifted; holds every sound until "Lulu."; lets go | all gone, then all return |
| Epilogue | Every space, from afar | 3 min | Watches; no input | the meteor falls back to the wasteland |
| Total | | 38 min | | |

The ending is a single ending, with no branches. The loop is shown, not explained: the meteor that falls at the end is the first orange firefly of chapter 1.

### Five spaces to build

| Space | Used in | Notes |
| --- | --- | --- |
| Wasteland | Chapter 1, epilogue, title screen | A 300 m slope plus a small optional gully; ground that turns green under Lulu |
| Library | Chapter 2 | Round hall under a glass dome, three radial corridors, back door to the river |
| River | Chapter 3 | About 1.2 km, straight towards the tower; tall flowers, floating spheres, fish |
| Concert hall | Chapter 4 | Sunk into a white disc under the tower; concentric rings of robots |
| Tower | Chapter 5 | A spiral stair of about 100 steps and the summit with the antenna; shares one architectural shell with the concert hall |

The tower must be visible from every space except inside the tower itself, so it is one shared distant model used by all scenes.

### Characters

- Lulu: a full-body model, since the game is third person; rigged; three surface states (clean, greying with light dust, peeling to sand); a moss-covered state for the epilogue;
- the mechanical dog: modelled, rigged and animated; dusty, awake and moss-covered (epilogue) states; ears that turn towards sounds;
- Xiaohe: no full character model in normal play. She appears in three memories as warm, slightly blurred projections, mostly hands and her back, and once on the tower stair, lit dimly enough that only her smiling eyes read. One simple stylised model, scaled and dressed for about 6, 8 and 10 years old, covers all of this;
- robots: one white, smooth, faceless base body, used for the librarian robot, the two old robots and the several hundred in the concert hall (rendered with GPU instancing).

### Systems

- third-person controller and camera, including the close-up camera during calibration;
- calibration: the prototypes this week, then the chosen version with its difficulty steps, its failure rule and three special cases (impossible, joining without straightening, holding without tuning);
- the firefly system: white columns that grow, orange fireflies with their own late rhythm, up to about 500 individual fireflies plus particles;
- the sound book (Tab), the only in-game screen besides the pause menu, plus the title screen, which is the wasteland itself;
- guidance: the orange firefly in chapter 1, the dog from chapter 2 onwards, the tower always in view;
- three memory sequences, each with one player action;
- the boat: rowing and docking, then riding at speed;
- the climb: one step per press on the beat, input that fades out, absolute silence, two taps in the dark;
- the summit: hold every sound, hear "Lulu.", release;
- the epilogue camera, then the title screen, which is the same wasteland;
- seamless streaming between the five spaces at the four transitions (the library door, the library back door, the white disc, the stair entrance);
- time of day from dawn to night across the take;
- dynamic music: layers that add as sounds are collected, drop away in the concert hall and are stripped one by one on the stair;
- no saving and no chapter select (narrative N05 and C12).

### Status on 3 November

| Area | Status | Existing material |
| --- | --- | --- |
| Narrative | Execution version complete; 101 questions and 8 follow-ups answered | `00_admin/Lulu_Final_Narrative.md` |
| Scope | Decided | The whole narrative at about 38 minutes, single ending |
| Engine | Decided | Unity with the Universal Render Pipeline (URP) |
| Camera and controls | Decided | Third person; keyboard and mouse |
| Core interaction | Open until 8 November | Narrative section 0.4 and appendix A |
| Art for the new world | Not started | All earlier city, museum, school and HUD concepts are retired (narrative N04) |
| Voice | Decided | One line, "Lulu.", generated with a local model and ElevenLabs, best take chosen |
| Music | Decided: AI generation | Nothing generated yet |
| Trailer | To be remade | The earlier shots show the old story |
| Unity project | To be confirmed by Roma | – |
| Process log | To be confirmed | – |
| Steam release | After the course | – |

---

## 03 · Weekly Plan — Week 2 to Week 7

Weeks run Monday to Sunday. Unfinished tasks roll into the next week, but milestone dates do not move. Weeks 0 and 1 (22 October – 1 November) went into the story itself and are not repeated here.

### Week 2 · 2–8 Nov — Prototype the core

- Roma: Unity project and Git; third-person controller and camera; the firefly queue; calibration prototypes A, C, F and H in one test scene, each using the same five sounds (the underground hum, the tumbleweed, the pages, the conversation, the wind);
- test the four prototypes with at least three people, about five minutes each, against the questions in narrative appendix A, and choose one on 8 November;
- Roma: greybox of chapters 1 and 2 using the chosen version, or prototype A until then;
- Eva: the art bible for the new world: Lulu, the dog, the robot body, the wasteland and the library, with one palette across dawn, noon, dusk and night;
- both: generate 10 to 20 versions of the main theme and lock one by 8 November;
- milestone, 8 November: calibration chosen, theme locked, chapters 1–2 playable in greybox.

### Week 3 · 9–15 Nov — Full route and Alpha

- Roma: greybox of chapters 3, 4, 5 and the epilogue, covering the boat, the loss in the concert hall, the climb, the silence, the two taps and the summit; seamless streaming between all five spaces; placeholder music layers;
- Eva: Lulu and the dog modelled and rigged; the robot base body; the wasteland at final art;
- music: chapter variations of the locked theme, generated as separate stems;
- milestone, 15 November: Alpha, the full route from the opening to the last shot, timed per chapter against 38 minutes; any chapter more than a minute over is trimmed now.

### Week 4 · 16–22 Nov — The remaining spaces, music and voice

- Eva: the library, river, concert hall and tower at final art; Xiaohe's memory projections; UI art for the sound book, pause menu and title;
- Roma: the three memory sequences; Lulu's greying and peeling states; the silencing ripples; time of day; music stems in the game; choose the take of "Lulu.";
- trailer: start cutting from in-game footage;
- 22 November: every space at final art, all music and the one voice line in (internal check).

### Week 5 · 23–29 Nov — Beta and playtest

- milestone, 25 November: Beta, content complete, nothing new added after this date;
- treat Thanksgiving (26 November) as a day off;
- 27–29 November: three full playthroughs by classmates, recorded, about 38 minutes each. Watch especially whether players understand calibration without text, and whether the silence after the fall reads as part of the game rather than a crash.

### Week 6 · 30 Nov–6 Dec — Polish

- fix bugs and pacing from the playtest, keeping play within 30–40 minutes;
- performance: a steady frame rate across the whole take on a second computer, especially the river and summit, where firefly counts peak;
- lock the trailer on 4 December;
- record a full clean playthrough, since the game has no chapter select;
- write the process statement and prepare the final deck and talk.

### Week 7 · 7–10 Dec — Freeze and submit

- milestone, 7 December: content freeze, crash-level fixes only;
- 8 December: assemble the submission package against the checklist;
- 9 December: full rehearsal and a test upload of the large files;
- 10 December: submit by noon; the rest of the day is margin.

---

## 04 · Roles and Handoffs — Two Roles, One Pipeline

Eva keeps Role A and Roma keeps Role B, as in Draft 3. The new story has fewer spaces (five instead of six) but no reusable art from before, so lighting with the time of day and sound and music integration stay with Role B.

### The two roles

| | Role A (Eva): assets and visuals | Role B (Roma): engine |
| --- | --- | --- |
| Owns | The art bible; five spaces; Lulu, the dog and the robot body; Xiaohe's projections; materials; UI art; title; trailer; final deck | Unity project and Git; all systems; calibration; fireflies; streaming; lighting and time of day; music and voice integration; performance; builds |
| Final say on | How the game looks | How the game plays |
| Shared | Choosing the calibration prototype, the main theme and the "Lulu." take; the narrative document | |

### Week by week

| Week | Eva (Role A) | Roma (Role B) | Handoff |
| --- | --- | --- | --- |
| 2 · 2–8 Nov | Art bible: Lulu, dog, robot, wasteland, library | Camera, queue, four calibration prototypes, greybox chapters 1–2 | 8 Nov: calibration and theme chosen together |
| 3 · 9–15 Nov | Lulu and dog rigged; robot body; wasteland final | Greybox chapters 3–5 and epilogue; streaming | 15 Nov: Alpha, timed |
| 4 · 16–22 Nov | Library, river, concert hall, tower; Xiaohe; UI | Memories; Lulu's states; ripples; time of day; music and voice in | 22 Nov: all art and audio in |
| 5 · 23–29 Nov | Run the playtest; collate feedback | Bug fixing | 25 Nov: Beta |
| 6 · 30 Nov–6 Dec | Lock the trailer (4 Dec); final deck | Pacing, performance, playthrough recording, Windows build | Each writes their half of the process statement |
| 7 · 7–10 Dec | Submission package; rehearsal | Crash fixes only; final build | 7 Dec: freeze; 10 Dec: submit |

### Handoff rules

- the narrative document is the only source for content. If something changes in the story, the narrative document is updated first, then the game;
- assets are exported as FBX at 1 unit = 1 metre, named `category_name_vN`, and placed in `Art/Incoming` in the Unity project; Role B places them in the scene;
- each space is its own Unity scene, and each person edits only the scenes and prefabs they own, to avoid Git conflicts;
- scale is set by Lulu's height of 1.1 m;
- a 30-minute call every Sunday evening: each shows the week's work and we agree the next week's tasks;
- anyone blocked for more than half a day messages the other at once rather than waiting for Sunday.

---

## 05 · Risks, Buffer and Cut Order — What Could Slip

The buffers are the same as in Draft 3: Thanksgiving week carries playtesting only, and 8–10 December add no content. The week of slack before Alpha in Draft 3 is gone, because the story changed.

| Risk | Effect | Response |
| --- | --- | --- |
| Calibration does not feel good | The core of every chapter feels like a chore | Four prototypes this week; if none works by 8 November, use prototype A and keep tuning its numbers through Alpha |
| AI music is inconsistent | Chapters sound like different songs; the theme does not survive the variations | Lock one theme first and derive everything from it; generate stems; transcribe the theme to MIDI for the in-game single notes |
| Art starts from zero | Five spaces and three characters in under three weeks | The art bible comes first so the style is settled once; the tower and concert hall share a shell; the robots share one body |
| Firefly counts strain performance | Frame drops at the river and the summit | At most about 500 individual fireflies, the rest particles (narrative D06); test on a second computer from Alpha |
| The queue blocks the third-person camera | Players cannot see Lulu | The columns trail backwards and upwards over the camera; tune at the 8 November prototype |
| The continuous take strains loading | Stutters at transitions | Stream the next space during the four natural transitions; test at Alpha |
| The silence after the fall reads as a crash | Players quit or press Esc | Input is ignored for 6 seconds, then a faint light on Lulu's fingertip after 40 seconds; watch for it in the playtest |
| No save and no chapter select | A reviewer short of time cannot reach the ending | Submit a full playthrough recording alongside the build |
| Unstable AI generation | Quotas, refused prompts, models needing repair | Half a day a week for regeneration |

### Cut order, proposed

To be agreed with Eva. If Alpha is not met on 15 November, we cut in this order, from the top, without reopening the discussion:

1. the optional sounds in chapters 1 and 2: removed, so only the main sounds remain;
2. the rowing half of the river: the boat rides by itself from the start, and the player still steers and collects;
3. the concert hall crowd: a few rings of robots instead of several hundred, with the music carrying the scale;
4. the sound book: removed, so Tab does nothing;
5. the opening shot through the queue: replaced by a simple fade-in behind Lulu.

These are never cut: the first calibration and the orange firefly that cannot be calibrated; the library memory with her hand on his finger; letting the wind go; losing the queue in the concert hall; the climb, the fall and the absolute silence; the two taps in the dark; "Lulu." and letting go; the last shot of the wasteland.

### Steam after the course

Unchanged from Draft 3. We do not release on Steam for the final submission. Once the course ends, we register with Steamworks; the earliest release is about one month later, set by the 30-day wait after payment and the two weeks a store page must be public ([Steam Direct](https://partner.steamgames.com/steamdirect)).

---

## 06 · Submission, Open Questions and Approval

### Submission checklist

We have not yet checked the course's submission requirements, so this list should be confirmed against the syllabus:

- a playable Windows build of the full game, test-installed on a second computer;
- a full playthrough recording (about 38 minutes), since the game has no chapter select;
- the final trailer, 16:9, 1080p, about 60 seconds, from in-game footage;
- the final presentation deck and talk;
- the process statement: which decisions we made and which the tools made for us.

### Open questions

- the course's submission requirements, whether the final includes a live presentation and on which date;
- whether the new milestone meanings and the cut order above are acceptable to Eva;
- where the Unity work runs: on Roma's computer directly, or with Claude working on it through Remote Control or through files in the project folder;
- whether the Seedance sponsorship is still relevant now that the trailer must be remade.

### Approval

| | |
| --- | --- |
| Reviewed by | Eva |
| Decision | Pending |
| Date | – |
