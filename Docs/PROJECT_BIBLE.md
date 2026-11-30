# ASTHI: THE LAST OFFERING — Project Bible

> Single source of truth for the game. Everything the creator has specified lives here.
> Last updated: 2026-11-13

## 1. Vision

- **Platform:** Meta Quest 3S (standalone Android APK; PC Link for editor testing).
- **Dev machine:** ASUS ROG Zephyrus G16 — RTX 4060 Laptop 8 GB, 16 GB RAM, Intel Core Ultra 7.
- **Engine:** Unity 2022.3.62f2 LTS (Android module installed) + URP + OpenXR. (Unity 6000.0.39f1 is also installed but has no Android module.)
- **Theme:** *Minimalistic Cinematic Surrealism.* Black, deep crimson, ember-orange, antique gold, bone-white. Heavy darkness; light is the storyteller. Never eye-searing — rich contrast, low overall luminance, highlights carry the image.
- **The feeling:** a cinematic film you stand inside, not a "game". Every scene is designed *for* VR — head turning, spatial sound, parallax depth and controller haptics are part of the storytelling.
- **Two pillars to impress with:**
  1. **Sound** — the headline feature. Orchestral grandeur + Indian timbres, spatialised (HRTF), every SFX hand-designed, music-synced controller haptics.
  2. **Visuals** — simple enough to produce, impressive enough that players wonder how it was done (2.5D parallax dioramas, light-reveal shaders, volumetric beams, particles).

## 2. Lore (creator's text)

Before time began to fade, the rivers flowed freely, forests flourished, and life thrived beneath the heavens.

But from the depths of the unknown, **Vritra**, an ancient serpent of immense power, rose to imprison the waters and bring the world to an endless drought. Rivers disappeared, the earth cracked, and darkness consumed the land.

As hope began to vanish, the gods sought a weapon powerful enough to defeat him. Their answer lay in the ultimate sacrifice of **Sage Dadhichi**, whose sacred bones became the foundation of a divine weapon.

Yet the battle was far from over. Vritra remained, guarding the waters and challenging the balance of the world. An ancient temple, sealed for ages, held the power needed to face what was coming. And within its darkness rested the blessings of Lord Ganesha.

**The world awaits its final awakening.**

(Asthi = अस्थि = "bone" in Sanskrit — the offering of Dadhichi's bones.)

## 3. Game flow

```
Title_Screen -> Story_Line_Animation -> Start_Menu -> Game_Starting_Scene -> Chapter 1..5
```

| Scene | Reference | Status |
|---|---|---|
| Title Screen | `References/Title_Screen/image 19.png` | **Building now** |
| Story Line (light-reveal) | `References/Story_Line_Animation/image 17.png` + `videoplayback.mp4` | **Building now** |
| Start Menu | `References/Start_Menu/image 13.png` (Dadhichi holding a bone, red brushwork) | Later |
| Game Starting Scene | `References/Game_Starting_Scene/image 18.png, 20.png` (fog, red-lit kneeling figure with a staff; colonnade under a hill, red sky) | Later |
| Ch1–Ch5 | see below | Later |

## 4. Core mechanic — the Moon is the timer

- **No countdown UI anywhere.** The moon's position in the sky is the timer.
- The player must physically turn/tilt their head to find the moon and judge how much time is left (moon descends toward the horizon as time runs out).
- Reference: `References/Moon/image 22.png` (huge ember-ringed moon with flame wisps over a dune, lone cloaked figure).
- At the finale (Ch5) "the moon approaches the horizon" marks the final choice.

## 5. Chapters (mini-games)

### Chapter 1 — "Find the Escape" (Maze Escape)
- Escape the maze; the exit is near a **reddish/yellowish door** (ref: towering glowing doorway, `image 29.png`; hedge maze with a red light pillar, `image 21.png`).
- **Stay in one place too long → the maze changes.**
- **Yellow glowing bees** guide which way to go, but they are fast — the player must focus to follow them.
- **A lantern is the only source of light.**

### Chapter 2 — "Escape the River"
- Cross the river in a boat by rowing; **scattered red blood currents** show the direction (ref: red ribbon river with a lone boatman, `image 24.png`; black crocodile on red, `image 25.png`).
- Only obstacle: a **crocodile that hunts by sound** ("A Quiet Place" logic) — it attacks your **previous** location, not your current one.
- It dives and **circles around to intercept** rather than chasing directly (missile-dodge style — circling/normal travel makes it take longer to re-acquire you).
- **Every row emits a sound ripple** through the water:
  - Loud/fast rowing → large, bright ripples.
  - Gentle rowing → small ripples.
  - Stop rowing → ripples gradually fade.
  - The crocodile follows the ripples.
- **Misdirection:** throw collected items to make a sound elsewhere and lure the crocodile away (collected items = currency to "buy time").

### Chapter 3 — "The Three Seals"
- Beautiful cutscene of the temple (refs: golden lamp-lit temple with reflecting water, `image 26.png`; vertical light-slit door, `image 23.png`).
- Brass rings are scattered around. **Three beautifully crafted chakras** on the door spin at different speeds — stationary → super fast (ref: three brass discs with ring handles, `image 27.png`).
- Place the rings onto the chakras. **Miss one and all fall down.**
- When all are placed, the door opens → darkness → entering slowly reveals a **colossal Lord Ganesha** with a **celestial bow & arrow** and a **divine sword** beside him, each with its own power (ref: `image 28.png`, torch-bearer before the giant dark Ganesha).

### Chapter 4 — Guardian mini-boss
- Ganesha grants the weapons, awakening a **stone guardian**.
- Three-phase VR fight: precision **archery**, **dodging** attacks, **sword** combat.
- Victory opens the path to Vritra.

### Chapter 5 — Vritra (final boss)
- Vritra: colossal mythical serpent-dragon whose body **encircles the entire arena** (ref: misty dragon looming over a swordsman, `image 30.png`).
- Phase 1 **The Awakening** — bow; hit glowing weak points while dodging.
- Phase 2 **Break the Coils** — destroy protective seals with bow + sword.
- Phase 3 **The Final Hunt** — archery + sword + precise deflections.
- When Vritra collapses, the moon nears the horizon → **final choice**:
  - **Strike** and kill him, or
  - **Release your weapons** and let him **transform into the river** (peaceful ending — unlocked only with *perfect execution* of the final challenge).

## 6. Scene designs (current work)

### 6.1 Title Screen (VR)
- Reproduce the title art (`image 19.png`) faithfully, but as a **layered parallax diorama** wrapped around the player: sky + celestial rings far away, Dadhichi and Vritra in the mid-sky, aqueducts and waves mid-field, the warrior on the rock nearest. Small head movements give real depth.
- Living details: celestial rings slowly rotate, moon phases light up one by one, crimson ribbons drift, embers float, the vajra glows and pulses, fog breathes.
- "ASTHI" + "अस्थि" in antique gold, separate floating layer with a light-sweep shimmer; subtitle "THE LAST OFFERING".
- Duration: short (~20 s build-up + hold). Advances to the Story Line on trigger press or automatically.
- Music: an original, short, beautiful opening cue + designed SFX; controller haptics synced to the low end and to accent hits.

### 6.2 Story Line (VR light-reveal)
- **No animation** — only the six story panels (`image 17.png`), revealed by **light** in pitch darkness, exactly like the reference video (growing pools of light, diagonal light shafts, sweeping beams, flashes, light flowing along shapes).
- Panels surround the player; the next panel is announced by **spatial sound from its direction**, so the player turns their head and the story unravels around them.
- Panels: THE DROUGHT · DADHICHI · THE GIVING · THE FORGE · VRITRA · THE FIRST RIVER.
- Music for now: the reference video's song (`References/Songs_Inspiration/AudioTranscriberAI_opening for a show that doesn't exist.mp3`), reveals synced to its hits.

### 6.3 As built (v0.1, 2026-11-13)
**Title** (music time, s): axis 2.06 · moons 3.09/3.66/4.22/4.79/5.36 (bells D5 E5 G5 A5 D6) · eclipse 6.6 · linework 6.6–9.9 · Dadhichi 8.7 · Vritra 9.0 · waves 11.4 · sun 13.6 · vajra 15.3 · **title hit 16.0** · अस्थि 17.4 · subtitle 18.3 · prompt 20.5 · sweep 21.0 · tanpura from 23. Painting dome: az ±75°, el −32…+52°, depth 4.5–30 m from Depth Anything; title text floats at 4.5 m, el −20°. Visual reveal map is time-warped onto the score's real hits (warp keys 6.6→6.4, 16.0→14.2).
**Story** (story time = song time + 4 s epigraph pre-roll): panels (az, el, dist, width°): Drought (−72, 4, 8.5 m, 44) 6.25–12.6 · Dadhichi (−31, 5, 4 m, 40) 12.45–19.4 · Giving (31, −3, 3.6 m, 40) 19.28–26.2 · Forge (72, 3, 5 m, 44) 26.08–33.0, strikes at +0/+1.37/+2.74 · Vritra (0, 40, 10 m, 70) 32.91–39.8, lightning +4.09 · River (0, −40, 3.4 m, 56) 39.71–49.3 · finale 49.28, title 50.63, hit 53.16, tagline 55.0, end 62.
**Lore lines** shown under each label: see `Tools/text_assets.py` (`LINES`).
**Tech:** URP unlit custom shaders (no post-processing; additive halos stand in for bloom), reveal-time maps (RG8-packed 16-bit), DSP-clock-scheduled audio, Meta XR Audio HRTF, 100 Hz haptic tracks.

### 6.4 As built (v0.2, 2026-11-13): Start Menu, Journey, Maze
Flow: Title → Story → **StartMenu** → **Journey** → **Maze** → StartMenu (on win) / Maze restart (on loss).
- **StartMenu**: silent black void, sage-with-bone portrait as a depth relief (right), START / REPLAY STORY / BEST SCORE / QUIT (left). Right-controller laser + trigger; a haptic tick on hover. Best score = % of moon remaining when the maze was escaped (PlayerPrefs `asthi_best_maze`).
- **Journey** (third person, camera 3 m behind / 1.85 m up, translation-only soft follow; right stick snap-turns 45°):
  1. Darkness. The pilgrim kneels in a fog meadow with a dead lantern (ref image 18). Narrator: "The night is deep..."
  2. **Flint gesture**: bring the controllers together (<16 cm) and rub up/down. Every stroke reversal is a strike: flint SFX at your real hands, sparks at your hands and at the lantern, a light flash and a haptic pulse that grows with the flame. Friction speed fills the energy; a gritty rumble plays while rubbing.
  3. Full → the lantern ignites (whoomp, big haptic) → "Hold the left trigger to raise your lantern" → the pilgrim rises.
  4. "Look up. Find the moon." Looking at the moon triggers the moon-clock explanation and a distant toll.
  5. Walk the worn path (left stick, relative to head yaw) ~70 m uphill to the **shrine** (ref image 20: four pillars, heavy lintel, hill grown over it, golden cross-staff marker, red sky behind). Checkpoint bell + narration.
  6. Through the pillars to the ridge: the fog thins and the **maze** is revealed below with its red light pillar (ref image 21) → fade → Maze.
- **Maze** (camera 5.2 m up / 2.6 m back): 13×13 cells × 3.2 m frosted hedges, seed 1337, entrance south, exit north at cell (9, 12) into a monolith with a **door of light** (ref image 29) and a red beam visible from everywhere.
  - Lantern = only light (raised: 7.5 m radius, lowered: 2.8 m).
  - **Stand still > 6 s → the maze turns**: hedges tremble from 3.2 s (rumble + haptics), then a new maze grows in (walls sink and rise over 1.4 s) and the pilgrim is settled into their cell.
  - **Golden bees** every 11 s race 6 cells along the true path at 6.5 m/s, lighting the hedges, with a buzz that moves through 3D space.
  - **Moon clock** 240 s: el 42° → 2°, tolls at 25/50/75 %, music intensifies at 60 %, "The moon is falling" at 72 %. Win → light, choir, score saved. Moon hits horizon → darkness, restart.
- Narrator: ElevenLabs "George" (warm, mature storyteller), 18 lines, subtitles on a lazy-follow plate below the gaze.

### 6.5 The Opening, rebuilt (v0.3, 2026-11-14) — replaces the v0.2 real-time Journey for now
**Principle:** the reference photograph *is* the world. No sparks, no gameplay music, minimal.
- **Visuals:** `References/Game_Starting_Scene/image 18.png` sits pixel-faithful at the centre of an AI-extended plate (Qwen-Image-3 Edit outpaint → Real-ESRGAN 4× → low-frequency seam correction). The plate is shown as a depth-displaced dome (174°×98°, Depth Anything V2 calibrated to the ground plane; the figure sits about 6.5 m away).
  - **Light layers:** an *unlit* plate (red light removed, structure kept) crossfades to the exact photo as the flame grows. Light 0 = dark meadow, 1 = the photo, 1.22 = lantern raised (left trigger held), 0.82 = lowered.
  - **Motion:** only the grass sways (gust waves synced with gust sounds), two fog veils drift in the distance, and the flame flickers. The figure, staff and fence never move.
  - **Moon:** veiled ember moon in the fog patch at upper left (az −22.6°, el 24.5°). It is a clean ember ring with a faint halo; the flame wisps of the old ring were removed by `Tools/moon_clean.py` because they read as sparks. The original is backed up at `C:/Dev/work/backup/moon_glow_flame.png`.
  - **Subtitles:** a lazy plate whose elevation is a function of gaze (`OpeningDirector.SubElFor`). Looking level or at the figure puts the text at el −27°, under the kneeling figure (el −12…−19°) on the dark foreground grass. Looking up at the moon puts it 16° under the gaze.
- **Sequence:**
  1. Black. The pre-mixed score + trailer monologue plays (David, "The Movie Trailer"; alternates Cinematic Trailer and Flint).
  2. The world fades in on the orchestral eruption at 38 s, then the whispered "…is you." at 47.3 s.
  3. Silence. Only the land remains.
  4. "Your lantern sleeps." → "Strike the stones": rub the controllers. Each strike is a dry stone clack at your hands, a haptic pulse and a brief swell of the photo's own red light.
  5. Ignition (warm bloom, light to the full photo) → "Hold it in your left hand". A faint haptic heartbeat plays while held.
  6. "Find the moon" → the moon clock line + a toll → "Rise." → fade.
- **Ambience (3D):**
  - close grass wind ×4 around you, spruce wind from the tree line ×3, fog air;
  - gusts sweeping left↔right;
  - fence creaks from the fence, a distant owl;
  - a cloak shift at the figure, the steady flame at the lantern.

### 6.6 v0.4 plan (2026-11-14): the playable journey, with AAA reusable assets
Creator's direction:
- Keep the photo-identical opening shot. It was called "really fantastic".
- Then make it a game. Light the lantern, walk the pilgrim to the shrine (image 20, the checkpoint), glimpse the maze (image 21), then Maze Escape.
- Use the same high-quality 3D assets everywhere.
- The cloak reacts to walking and running.
- Keep the fog and wind throughout, with the trailer-like, cinematic, minimal, surreal style.
- No new paid subscriptions. The creator runs the Mixamo step (Adobe sign-in).

**Pilgrim**, a reusable hero character in `Tools/` and `C:/Dev/work/pilgrim`:
- Concept sheets come from Higgsfield Qwen-Image-3 edit at $0.06 each (`pilgrim_concept.py`): the A-pose body under the cloak (faceless wrapped head, wool tunic, linen-bound forearms, foot bindings), the closed hooded cloak, and the props.
- Body mesh: Hunyuan3D-2mv run locally on the front, back and side views (`hy3d_gen.py`, conda env `hy3d`). Blender then does a QuadriFlow remesh, smart UVs, a normal and AO bake from the high-res mesh, and a concept-view projection for albedo (`blender/pilgrim_body.py`). The output is `pilgrim_body.fbx` for Mixamo.
- Cloak: a separate quad-grid mesh skinned to the Mixamo skeleton. It is simulated by Unity's built-in Cloth (free), with shoulders and hood constrained and the hem free. Capsule colliders sit on the legs, spine and arms. It uses CC0 wool from Poly Haven (caban / wool boucle).
- Props (`blender/props_build.py`):
  - cross-staff, 2.4 m, about 8.6k triangles;
  - iron lantern with pierced roof and smoky glass, about 3.6k triangles.
  - Both use scanned CC0 materials baked to unique 2k sets: albedo with AO and edge wear, a tangent normal map, roughness, and metallic and emission masks.
- Animations from Mixamo: idle, walk, run, kneel, kneel-to-stand, turns. Lantern-holding is an arm overlay in Unity.

**World kit** (CC0 Poly Haven scans, decimated with LODs for Quest): grass_medium_01/02, grass_bermuda, fir_tree_01, fir saplings, pine_tree_01, dead trunks, mossy rock sets, boulders, celandine and dandelion wildflowers (the small yellow flowers in image 18), fern, shrub, moss. Far terrain stays photographic plates under heavy height fog. Wind is a shared global (grass, trees and cloak).

**Journey flow:**
1. On "Rise." the photo-identical opening hands over to the 3D pilgrim, standing up from the same pose, under the lantern bloom.
2. Walk about 70 m uphill through fog and wind, past the fence and spruces.
3. The shrine (image 20) is the checkpoint: a bell, a save, and the cross-staff planted.
4. Through the pillars to the ridge: the fog parts and the maze appears below with its red light pillar (image 21).
5. Fade into Maze Escape.

**Camera:** a slow cinematic follow. A rig behind and above the pilgrim glides along an authored spline that frames the pilgrim small in a big landscape, as in the references. No sudden motion. The right stick snap-turns.

**As built (v0.4a, 2026-11-14): the Meadow scene** (`AsthiMeadowBuilder.Build`, preview `RenderPreview`, `Previews/07_Meadow_walk_preview.mp4`):
- **Same frame as the opening dome.** The eye is at (0, 1.6, 0) and +Z is the photo's centre. `Tools/meadow_terrain.py` reconstructs the ground from the calibrated photo depth near the start, then continues into procedural moorland: the worn path to the shrine hill at z ≈ 100 and the overlook at z ≈ 125 above the maze valley. Outputs: `Resources/Data/meadow_height.bytes`, `meadow_layout.json`, `Art/Meadow/meadow_masks.png`.
- **Clean plate.** `Tools/meadow_clean.py` removes the figure and staff from the de-lit plate (LaMa for the staff; the large figure hole uses a same-row heath clone with Poisson blending). Output: `Art/Opening/meadow_clean_unlit.png`.
- **Projection mapping.** At the photo's eye, the terrain and a dome (`MeadowBackdrop`) show the photo. 3D grass appears only in the dark foreground (under 7 m). The photo crossfades out over the first 0.6–6 m of camera movement.
- **Grass.** Two Qwen sheets of image-18-matched plants on green (`grass_concept.py`) are keyed into a 4096×1024 atlas of 27 cards (`grass_cards.py`): frosted heather tufts, silver tufts, dry clumps, wisps, oats and ragwort. They are baked into 272 LOD'd chunk meshes (about 68k plants). Brightness is calibrated to the photo's pixel at each plant; luminance only, because per-channel ratios turn frost violet. Effects: wind with travelling gust fronts, a pilgrim trail (parting), lantern translucency, frost glints, alpha-to-coverage, and a tilted cap plane on heath.
- **Trees.** Six generated spruces matched to image 18 (`tree_concept.py`, `tree_cards.py`) used as cylindrical billboards. The scanned Poly Haven firs were too sparse and pale.
- **One-light world** (`AsthiMeadow.hlsl`): the lantern is linear (1, 0.062, 0.013) (the photo's sRGB (255, 70, 30)). It has a tight hot falloff, and ambient sinks where the flame dominates. Fog is linear 0.1 grey and starts at 6 m. The far fog sky is `MeadowSky`.
- **Foley** (`audio_gen4.py` → `audio_master4.py` → `Resources/Audio/jf_*`): 14 sliced footsteps on frosted heath, a cloak walk loop, cloak run, a lantern ring-creak loop, grass parting, and two gusts.
- **Gotcha:** `B.Mat` reuses existing material assets, so old property values persist. The builder must set every property explicitly. This bug caused the dome's grey holes.

**As built (v0.4b, 2026-11-14): the journey to the first gate** — one continuous world, no loading. Built by `AsthiMeadowBuilder.Build` + `AsthiJourneyBuilder`, run by `MeadowDirector`. Preview: `RenderJourneyFull` → `Previews/08_Journey_to_the_First_Gate.mp4`.
- **The pilgrim** (`AsthiPilgrimBuilder`):
  - Mixamo humanoid (Pilgrim_Full = body + skinned hood). Clips: idle / walk / run blend tree. The Mixamo "Kneel_Idle" is really a kneel-down; its end is held by motion time, and it is replayed at the shrine.
  - The cape is a custom verlet cloth (`AsthiCloak`): it trails when running, lifts in gusts and drapes on the ground when he kneels.
  - The lantern hangs from the left hand as a pendulum (`AsthiLanternHang`). The cross-staff is carried in the right hand. `AsthiPilgrimMotor` handles stick walk/run, footsteps and haptics.
- **The shrine** (image 20):
  - Four pillars from Hunyuan3D (Qwen pillar sheet → `pilgrim_body.py` generalised), a CC0 stone lintel, and a black recess, set into the natural hill mound.
  - **Ritual:** walk to the opening → plant the staff → golden second light, bell, the "garden" cue, the "j2" line → kneel → checkpoint saved (`asthi_checkpoint`) → rise.
- **The overlook:** camera lift. The maze is revealed in the valley below under its red pillar of light, with the monolith beyond. Lines j3 and j4. The valley air clears.
- **The maze** (image 21): 11×11 cells of 3.1 m (seed 1337), solved by BFS. Hedges are 1.95 m clipped frosted boxwood (`MeadowHedge`), with the foliage tile cut from a Qwen frosted-maze image. Golden bees (`MeadowBees`) race 6.5 cells along the true path at 6.5 m/s every 8 s, with a spatial buzz. The red pillar stands in the last cell. No maze-changing (cut by the creator, 2026-11-14).
- **The door** (image 29): black monolith with a door of light (`MeadowGlow`). Approaching starts the "gate" cue, a warm light and line j6. Walking in fades to white, then black: title "II · Escape the River" → StartMenu.
- **Audio:**
  - Voice lines j1–j6: ElevenLabs David (mp3 128k; the Starter plan refuses mp3_192 for TTS).
  - SFX `jx_*`: bees, staff plant, shrine glow and bell, beam hum, hedge wind, door light and enter.
  - Cues `jm_garden` and `jm_gate`: ElevenLabs Music composition plans. Alternates are in `Audio_Exports/journey`.
  - Suno: four takes made (100 free credits), but **downloads need suno.com download credits (0 on the free plan)**, so they are not used in-game.
- **Higgsfield spend so far:** ~$0.90 logged (+$0.36 uncertain).

### 6.7 v0.5 (2026-11-14): Chapter I as one continuous take

Creator's verdict on v0.4b: the environment was good. Everything else was not:
- the cloak (a procedural cone) and a gliding walk
- grass popping in
- teleport cuts between scenes
- a bunker shrine and a boxy maze
- a door that didn't match image 29

The reference images are the spec. v0.5 rebuilds each set piece against them, using camera-matched side-by-side renders (`AsthiLookDev.RenderMatched`).

**The world (one scene, `Meadow`, no loads, no cuts):**
- **The moor (image 18 start, photo-identical):** open exploration within about 44 m of a faint, broken trail. Cairns (some fallen), spruce groves on the bounding ridges, and the shrine's distant bell (spatial, every 26 s) lead the way.
  - **The moon is the clock (5.5 min).** It sinks toward the shrine hill, darkens, and turns into the burning red ring of image 22. Ambient light sinks, fog thickens, wind rises, a drone grows, a heartbeat starts at 86%, and the voice warns "The moon... is sinking." / "Hurry."
  - **Timeout:** the lantern gutters out, "The night... is lost.", and you restart where you started ("Again.").
- **The shrine (image 20):** six pillars and a weathered lintel fronting a dark portico hall cut under a steep shrub hill. A far tower stands on the ridge, with crimson glow over the hill.
  - **Checkpoint cinematic:** he plants the staff inside the hall and the cross burns gold. He steps back between the pillars (the exact image-20 composition) and kneels. "The Garden Below" begins, and the moon climbs back.
- **The link:** autopilot, scored with "The Garden Below".
  - He walks past the golden cross into an S-bent tunnel through the hill (lantern only), out onto a ledge.
  - The camera rises over his shoulder to reveal the maze below, its red pillar rising out of the murk.
  - He descends stone stairs to the pillar at the maze gate (the image-21 composition). The score fades and the game begins.
- **The maze (image 21):** 15×15 cells of frosted, lumpy hedges (1.5 m tall, 2 m thick, 1.45 m corridors), with a 78-cell solution and a few loops.
  - The red pillar marks the ENTRANCE. The exit is far and never visible: dark mauve murk, and the door and wall stay hidden until you leave.
  - Elevated rear camera. The lantern is the only light away from the pillar, and frost crunches underfoot.
  - **Moon clock 7 min.** Golden bees appear only after half the night is gone, every 30–58 s, and race 7 cells along the way OUT FROM WHERE YOU STAND (BFS through the real maze).
  - **Timeout:** back to the gate (the shrine holds your place).
- **The door (image 29):** the plain beyond the exit goes black, with fine sand raked by the light. A tall door of light stands in a black wall. "The First Gate" plays as he walks into the light, then "II · Escape the River".

**The pilgrim:**
- **Robe:** the Hunyuan3D cloak generated from the cloak concept sheet: QuadriFlow 13k triangles, baked normal and AO, albedo projected from the concept views.
- **Rig:** skinned onto the Mixamo rig by inverse linear-blend skinning, so the posed robe equals the sculpt. The arms move only the sleeves; the skirt hangs from the pelvis.
- **Cloth:** verlet cloth on the lower half, with welded seams, shape memory, and leg capsules so each stride kicks the hem.
- **Movement:** an upright posture correction, gait playback rates matched to ground speed, and footsteps on real foot contacts.
- **Staff:** carried upright, then planted.

**Grass:** per-plant distance thinning (rank-based shrink), so LOD switches are invisible.

**Sound:**
- **Opening:** rebuilt minimal. Wind, a sub drone, and a distant drum creeping in, then a held breath of near silence, then one braam and a sub boom on "...is you."
- **Score:** only the creator's two Suno cues, and only at the links. None during gameplay.

## 7. Audio direction

- **Brief for every original cue:** capture the emotional grandeur, orchestral scale, dramatic tension and cinematic progression of the inspiration tracks (Ramayana — Hans Zimmer & A.R. Rahman; Jailer 2 "One Name" — Anirudh; "Veezha Veera" — Sai Abhyankkar; "opening for a show that doesn't exist"), but every composition must be **entirely original** with its own musical identity.
- Palette: low strings, taiko/dhol/chenda percussion, temple bells (ghanta), conch (shankh), bansuri, veena/sitar drones, tanpura, choir/chant textures, sub-bass, metallic shimmer.
- Spatial: HRTF (Meta XR Audio SDK), world-locked 3D emitters for SFX and ambience beds; music bed + spatial accents.
- **Haptics:** controllers vibrate with the music's low-end envelope and with accent hits (bells, hammer strikes, lightning).
- Tools available: ElevenLabs (music, SFX, TTS — Starter plan, commercial licence), Stable Audio API, ACE-Step 1.5 (local), Qwen3-TTS (local), Sarvam AI, Chariot TTS, Suno (pending), Freesound, Sonniss GDC bundles, Higgsfield MCP (images/video/characters), local Python DSP (numpy/scipy/pedalboard).
- Credentials: `.secrets/api_keys.env` (local only, git-ignored).

## 8. Fonts
- `References/Fonts/Blaze Type-Trials` (apoc-trial, medieval-trial — trial licence, check EULA before shipping).
- Title uses an elegant wide-tracked classical serif (Trajan/Cinzel-like) in gold.
