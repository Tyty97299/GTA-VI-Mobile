# GTA VI Mobile v0.4.0 — QA review of Play Mode recordings

Date: 2026-12-30. Build: 0.4.0 (9), Unity 6000.7.1f1, URP Mobile, quality Mobile, Editor window 933×437.

How the review was done: 8 Play Mode clips were recorded with real touch input (joystick, GAS, BRAKE, ENTER, STEER through the game's own touch pipeline; see `AgentScripts/RecClip.cs`). I watched every clip: first as contact sheets of 8–16 frames, then as frames pulled from the final MP4 files at 2 frames per second (239 frames in total). All of them are in `recordings/`.

## Clips

| # | File | Length | What it shows |
|---|------|--------|---------------|
| c1 | `recordings/c1_walk_boulevard.mp4` | 12.0 s | On foot north along the Ocean Drive sidewalk: palms, pedestrians, passing traffic, hotel row, long afternoon shadows. |
| c2 | `recordings/c2_palm_sway.mp4` | 10.0 s | Fixed camera behind the player and a palm: crown against sun and cumulus, fronds sway in the wind, long palm shadow. |
| c3 | `recordings/c3_enter_car_drive_curb.mp4` | 14.4 s | Player walks to the red sports car, ENTER prompt, drives north up the boulevard at speed, brakes at the crosswalk. |
| c4 | `recordings/c4_causeway_to_downtown.mp4` | 17.0 s | Car up the causeway ramp, along the sea deck, through the bend, straight to the overlook roundabout with the downtown skyline. |
| c5 | `recordings/c5_carjack_police_chase.mp4` | 15.3 s | Player pulls the driver out of a pink traffic car (carjack), gets in, drives off; 2 wanted stars, 2 police units, a police car comes into frame. |
| c6 | `recordings/c6_dusk_to_night_drive.mp4` | 20.0 s | Boulevard drive while time runs 19:06 → 22:06: pink/violet afterglow, neon and lamps come on, wet road pools, headlights, night sky. |
| c7 | `recordings/c7_industrial_docks.mp4` | 12.1 s | On foot across the docks quay: crane, warehouse, containers, low sun. |
| c8 | `recordings/c8_loading_screen.mp4` | 5.1 s | 2.5 s gameplay pre-roll, then the synthwave loading screen (logo, progress bar, tip "Vice City · v0.4.0"), then gameplay. |

## Bugs seen (and status)

### Fixed now (this pass, v0.4.0)

| # | Bug | Status |
|---|-----|--------|
| 1 | First recording pass: steering had no effect (raw joystick values without a pointer), so the causeway clip drove off the deck and the enter/drive clip drifted. | Fixed in the recorder: steering now goes through the real touch pipeline (pointer down + move). Checked with a touch test: joystick pushed right → `Steer +0.73`, yaw 0° → 61°, x +8.5 m. Re-recorded: c4 stays on the deck, c3 follows the lane. |
| 2 | First recording pass: the ENTER prompt was not pressed (car entered from code). | Fixed: `MobileTouchInput.PressInteract()`; c3 log says `interactWorked=True`. |
| 3 | First chase pass: no traffic car found, no carjack, target `none`. | Fixed: wider traffic scan → `carjack=True`, 2 stars, 2 units, pink sedan stolen, police car visible in frame. Re-recorded c5. |
| 4 | First enter/drive and chase passes overran the road end (135 km/h into the north end; car ended against the hotel wall). | Fixed with a route-speed profile and braking at the end: c3 stops at the crosswalk (z 465), c5 stops at z 452. Re-recorded. |
| 5 | Sky and lighting (Goal A): flat gradient sky, cardboard sun, hard horizon seam, washed sky at dusk, dark wet-road disc from the world marker pad, short shadows. | Fixed: new sky phases, HDR sun disc with tight glow, cloud contrast and horizon haze tied to the panorama, water haze, trilight ambient, shadow distance 110 m with 3 cascades, bloom threshold 1.45, matte dark marker pads. Proofs: `sky_times/sky_*.png`, `01`–`07` stills. |
| 6 | Palm fronds did not sway (v0.3.x). | Fixed before this pass; visible in c2. |

### Open — next version

| # | Area | Bug | Severity |
|---|------|-----|----------|
| A | Camera | Third-person camera clips through palm trunks and lamp posts when the player walks close to the kerb (c1, ~0:06). | Medium |
| B | HUD | On the 933×437 Editor window the AIM / SHOOT·FIRE buttons and the minimap ring cover part of the road while driving (c3, c4, c5). Hide the on-foot buttons while in a car; scale down on short screens. | Medium |
| C | World art | A flat teal pyramid hill pokes above the beach behind the sand (c1, c3, c4, c5, c8). Replace it with a real island/headland silhouette or remove it. | High (visible in most clips) |
| D | Characters | Pedestrians and the player are black mannequin silhouettes without faces or cloth detail; backlit they read as pure black (c1, c3, c5). | High |
| E | Vehicles | In the golden-hour close-up (`02_car_closeup_golden.png`) the red sports car shows a dark slab above the rear deck and an open-looking door panel on the left. From the chase camera it reads fine. | Medium |
| F | Docks | The quay is a large flat concrete apron with one crane, a warehouse and a few containers; the first 6 s of c7 have an empty foreground. | Medium |
| G | Wanted | Police units need about 8 s to close in on a 46 km/h player; the first 8 s of c5 show no police car. Spawn units closer and give them an intercept lead. | Medium |
| H | Causeway | At the end of c4 the car climbs the overlook roundabout centre slightly (ends at x 85, y 6.9 instead of the deck at 5.05). Add a rim or stop the route earlier. | Low |
| I | Night | At ~0:05 of c6 the road at the horizon is very dark before the lamp pools start; lamp halos at 20:00 are subtle. | Low |
| J | Rain | Vertical rain streaks appear in c6 at night (weather was not reset to clear for that clip). Cosmetic. | Low |
| K | Recording | Bursts of flat orange/grey rectangles for 0.5–0.7 s in c3 (~0:09) and in a few frames of c5. Not a game bug: a static render of the same spot (`Temp/v040sky/glitch_probe.png`) and a bounds query show nothing there. It is `ScreenCapture` tearing in the Editor when capturing every frame. Record at 2-frame stride or use Unity Recorder next time. | Low (recording only) |
| L | Coverage | The neon strip has no drive clip yet (it is verified by still `04_dusk_neon_strip.png`). Add one in the next recording pass. | Low |

## Missing for GTA VI feel — prioritized

1. **Characters**: player and pedestrian art with faces, clothes, hair and walk cycles (today: dark mannequins). This is the biggest gap in every on-foot clip.
2. **Vehicles**: body kit, openable parts, interior, wheel detail and readable badges (the close-up exposes the crude rear deck and door panel).
3. **A living city**: more traffic in more lanes, cars that react to the player, parked cars, pedestrians along the whole strip and at crossings, vendors on the beach.
4. **Backdrop**: real islands and headland silhouettes instead of the pyramid hill; ships, a lighthouse, far city haze.
5. **Docks district**: moving crane, stacked containers, forklifts, workers, wet concrete, signage.
6. **Neon district**: more signs, a drive clip through it, neon reflections on the wet road at night.
7. **Missions and shooting feel**: a first contact/mission layer, on-foot aiming polish, police on foot, wanted escape loop.
8. **Camera and HUD polish**: collision-aware third-person camera; contextual HUD (on foot vs. in car); smaller minimap on short screens.
9. **Audio**: engine, tyres, horns, crowd and surf layers checked with headphones (spatial audio is in v0.4.0; not judged from clips without sound).
10. **Weather**: rain with puddles, spray, thunder and darker storm light; a wet-road showcase clip.

## Conclusion

All 8 clips now record cleanly with real touch input, and gameplay, controls and the palm wind fix are intact. The worst bugs found while recording (steering, ENTER, carjack, road overrun) were recorder-side and are fixed and re-recorded. The remaining visible gaps are art (characters, the pyramid hill on the beach) and HUD/camera polish; they are listed above for the next version.
