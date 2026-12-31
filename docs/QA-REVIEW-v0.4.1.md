# GTA VI Mobile v0.4.1 — QA review of Play Mode recordings

Date: 2026-12-31. Build: 0.4.1 (10), Unity 6000.7.1f1, URP Mobile, quality Mobile.
Editor Game view: 918×444 for c1–c3, 1169×690 for c4–c7 (the Editor window changed size during the pass).

This pass fixes the 7 worst bugs from `QA-REVIEW-v0.4.0.md` in order: lit characters, coastal ridge, car
rear deck / door panels, populated docks, first police unit in range in about 3 s, driving HUD out of the
road view, and the camera pushout off palm trunks.

How the review was done: 7 Play Mode clips were recorded with real touch input (joystick, GAS, BRAKE, ENTER
through the game's touch pipeline; see `AgentScripts/V041RecClip.cs`). One frame per rendered frame is
captured with `ScreenCapture` into `Temp/rec_frames_v041/<clip>/` and encoded to `recordings/<clip>.mp4`.
I watched every clip as a 12-tile contact sheet and as frames pulled from the final MP4, and checked the
two motion proofs as frame pairs. Stills are in `Screenshots_v041/` (`01`–`15` scene stills, `16`–`20`
proof frames pulled from the clips). All assets are free / built here (Blender was run headless only).

## Clips

| # | File | Captured | What it shows |
|---|------|----------|---------------|
| c1 | `recordings/c1_walk_boulevard.mp4` | 105 frames, 12.3 s, 8.5 fps | On foot north along the Ocean Drive sidewalk: lit hero (teal jacket, white tee, jeans, face, hair, gun in right hand), lit pedestrians with clothes and faces, shaped ridge behind the beach. |
| c2 | `recordings/c2_palm_sway.mp4` | 80 frames, 10.1 s, 7.9 fps | Fixed camera behind the hero and a palm: crown against sun and clouds, fronds sway in the wind. |
| c3 | `recordings/c3_enter_car_drive_hud.mp4` | 141 frames, 14.3 s, 9.8 fps | Hero walks to the red sports car, ENTER prompt, drives north at 44–92 km/h with the compact driving HUD: road ahead and both kerbs clear. |
| c4 | `recordings/c4_carjack_police_chase.mp4` | 46 frames, 14.0 s, 3.3 fps | Carjack of a navy traffic car on the boulevard: 2 stars, first police car in view after 0.33 s and 49 m ahead, under 25 m at 3.6 s, siren level up at 1.0 s. |
| c5 | `recordings/c5_docks_walk.mp4` | 51 frames, 12.1 s, 4.2 fps | On foot across the docks quay: container stacks, warehouse front, crane, crates, pallets, drums, floodlight tower, quay clutter, low sun (the gantry and moored boat are in the wide stills). |
| c6 | `recordings/c6_car_golden_orbit.mp4` | 48 frames, 11.6 s, 4.2 fps | Golden-hour orbit around the parked red sports car with the hero beside it: rear deck, rear light bar, plates, exhausts, side panels and door, wheels. |
| c7 | `recordings/c7_palm_camera_pushout.mp4` | 49 frames, 12.2 s, 4.0 fps | Same sidewalk walk as c1 with a per-frame camera clearance check: 0 frames inside a palm, 0 frames with any blocker within 0.20 m of the camera, arm shortens to 2.09 m passing "Strip Palm N 19". |

## Bugs fixed (v0.4.0 list A–G)

| # | Bug (v0.4.0) | Fix | Proof |
|---|--------------|-----|-------|
| A | Camera clipped through palm trunks and lamp posts. | `ThirdPersonCamera.cs`: sphere-cast arm, then the arm is shortened until a 0.44 m clear sphere has no blocker, with a sideways pushout fallback; the camera snaps out if it would stay inside a collider. | c7: 49 frames, `insidePalmFrames=0`, `insideBlockerFrames(0.20m)=0`, `minPalmClear=0.60 m`, `worstArm=2.09 m` at t=5.42 s (palm `Strip Palm N 19`). Still `20_palm_camera_pushout.png`. |
| B | AIM / SHOOT·FIRE buttons and the minimap ring covered the road while driving. | `MobileTouchControls.cs`, `MinimapHUD.cs`: on-foot buttons hide while in a car; driving controls are compact and tucked into the lower corners (EXIT, HANDBRAKE, HORN, BRAKE/REVERSE, ACCELERATE, small STEER pad); the speed pill sits at the bottom centre; minimap stays top-left. | c3 (driving at 47–92 km/h, centre of the frame clear), still `15_driving_hud.png`, clean frame `19_driving_hud_frame.png`. |
| C | A flat teal pyramid hill poked above the beach. | `V041World.cs` + `CoastalRidgeV041.asset` + `VCRidge.shader`: the old chunk is replaced by one shaped, smooth-shaded coastal ridge with rock / scrub / sand vertex blends, rock and scrub textures and a distance haze driven per frame by `WorldAtmosphere`. | c1 (ridge behind the beach), c3/c4 background, stills `08_ridge_beach_view.png`, `09_ridge_from_street.png`, `10_boulevard_north_ridge.png`, `17_palm_sway_pair.png` (ridge behind the palm). |
| D | Player and pedestrians were dark mannequins with no faces or cloth; pure black backlit. | New Blender hero `V041_Hero.fbx` (humanoid, 21 bones, face, hair, jacket, tee, jeans, shoes) and modular ped `V041_Ped.fbx` (shared by pedestrians, police and the fleeing driver). Lit URP materials with cloth weave normal map and a small self-fill emission. Weapon anchor moved into the right hand. Ped limb animation now composes the imported base rotations. `PedPalette.EnableAssetFill` re-enables `_EMISSION` at runtime (Unity drops the keyword when it reloads the material assets at Play Mode entry). | Stills `01`, `02_hero_2m_day.png`, `03_hero_face_day.png`, `04_pedestrian_2m_day.png`, `04b_pedestrian_face_day.png`, backlit `11_docks_quay_walk.png` / `12_docks_quay_boat_side.png`; walk motion pair `16_hero_walk_frames.png` (c1 frames 30/32/34/36, stride changes); c1. |
| E | Crude car rear deck and open-looking door panel in the golden-hour close-up. | New Blender sports car `V041_SportCar.fbx` swapped into the hero car body + wheels: separate rear deck, spoiler, rear light bar, plate, twin exhausts, panel gaps, trim, glass, chrome. | c6 (orbit: rear 3/4, side, front, left rear), stills `05_car_closeup_golden.png`, `06_car_rear34_golden.png`, `06b_car_rear_golden.png`, `07_car_front34_golden.png`. |
| F | Docks quay was an empty concrete apron; first 6 s of the docks clip had no foreground. | `Docks Quay Detail (v0.4.1)` chunk in `V041World.cs`: gantry with hanging container, crane, container stacks, crates, pallets, drums, forklift, flatbed truck, floodlight tower, bollards, ropes, gangplank, oil / rust / wet stains; new Blender fishing boat moored at the quay (deck raised above the parapet). | c5 (crates, containers, crane and quay clutter in the foreground), stills `11_docks_quay_walk.png`, `12_docks_quay_boat_side.png`, `13_docks_wide.png` (gantry, crane, stacks, boat, ridge), `14_docks_boat_closeup.png`. |
| G | Police took about 8 s to close in on a 46 km/h player; no police car in the first 8 s of the chase. | `WantedSystem.cs` + `PoliceSpawner.cs`: 0.25 s response delay; the first chaser spawns on a lead road point 38–68 m ahead of a driving player, in view; `AudioDirector.cs`: siren turns on as soon as the wanted level starts and stays clear to 140 m. | c4 log: `firstChaser=0.33 s`, `firstInView=0.33 s` (Police Car 1, 49 m from the camera, viewport 0.50, 0.55), `viewFrames=28`, distances 36 m at 1 s, 30 m at 2 s, 30 m at 3 s, 20 m at 4 s, 9 m at 5 s (`firstIn25m=3.64 s`, `firstIn15m=4.83 s`); `siren first>0.25=0.99 s, maxLevel=0.52, endLevel=0.52`; still `18_police_car_in_view.png` (cruiser with light bar alongside at about 6 s). |

## Problems found and fixed during this pass

| Problem | Fix |
|---------|-----|
| Pedestrian limbs exploded (parts carried an imported −90° X rotation that the swing overwrote). | `Pedestrian.cs`, `PoliceSpawner.cs`, `EnterableCar.cs`: limb rotations now compose `Euler(swing) * baseRot`. |
| Gun floated beside the hero in idle. | Weapon anchor `ArmR` placed under `RightHand` at local (0, −0.41, −0.08), Euler (−168, 0, 0): grip in the palm, barrel along the fingers. |
| Jacket showed dark blotches. | Texture generator wrote the cloth normal map to a folder nothing loaded; it now writes to `Assets/ViceCity/Resources/Characters/T_Cloth_N.png` (weave only). |
| Docks detail chunk rendered magenta (null materials). | `V041Lit` rebuilds world materials in place (same GUID) instead of delete + recreate. |
| Hero and peds still went near-black from behind at golden hour. | Small self-fill emission on cloth / skin / hair. The material keyword `_EMISSION` is dropped when Unity reloads material assets on Play Mode entry, so `V041Builder.Lit` now sets keywords on the live asset and `PedPalette.EnableAssetFill` turns the fill back on at runtime for the hero and the fleeing driver; runtime peds make their own materials. |
| Ridge read as a flat tan wall with too little haze. | Rock / scrub colours rebalanced, haze start 120 m, end 760 m, max 0.60 (0.82 overcast, ×0.80 night). |
| First c4 take: 3 stars, player busted at the north end, capture 3.4 fps. | Recorder only: staged the carjack with a long clear run ahead (z ≈ 70 → 470), 2 stars, police list cached every 0.25 s. |

## Still open

| # | Area | Issue | Severity |
|---|------|-------|----------|
| 1 | Wanted / chase | The lead unit intercepts head-on: at 2 stars the 46 km/h player is rammed and boxed by about 6 s and the c4 clip ends stopped at z 138 (2 stars, still in the car). With 3 stars the player was busted in about 15 s in the first take. The 3 s arrival target is met, but a longer rolling chase needs a pass on ramming / boxing strength. | Medium |
| 2 | Police art | Police cars are still cloned traffic sedans with a light bar (the clone is a yellow sedan, close to a taxi at distance). Siren was verified by logged audio levels and source state, not by listening to the clip. | Medium |
| 3 | Vehicles | Only the hero sports car and the boat are new models: traffic, parked cars and police cars are the old low-poly meshes. The sports car rims are flat grey, glass is dark with no interior read, and no door opens. | Medium |
| 4 | Characters | Hero and peds are lit, clothed and faced, but still stylized low-poly. Pedestrians share one body mesh, faces have no animation, the hero's arms are stiff in idle, and cloth weave is subtle at 2 m. | Medium |
| 5 | Ridge | Silhouette and haze are much better, but the rock face is still mostly tan with sparse scrub, and there are no distant islands, lighthouse or far city layer. | Low |
| 6 | Docks | Everything on the quay is static: no moving crane, no dock workers, no forklift motion; stains are subtle. The moored boat is a static prop. | Medium |
| 7 | HUD | On foot the right-hand button cluster still covers part of the view (it is only compacted while driving). The drive HUD lower corners sit over the sidewalk rather than the road. | Low |
| 8 | Camera | Near palms and posts the arm pulls in to about 2 m and the hero's back fills the frame for a moment (c5 at 6 s, c7); the hero does not fade when the camera is close. | Low |
| 9 | Recording | `ScreenCapture` tearing (grey / blue rectangles) in a few c3 frames (contact-sheet tiles 6, 7, 12) and one c4 frame; clean frames are `19_driving_hud_frame.png` and `18_police_car_in_view.png`. c4–c7 were captured at 3.3–4.2 fps after the Editor window grew to 1169×690, so they are choppier than c1–c3 (8–10 fps). | Low (capture only) |
| 10 | From v0.4.0, not touched in 0.4.1 | Causeway overlook centre climb (H), dark road at the night horizon (I), rain streaks in c6 (J), no neon strip drive clip (L). | Low |

## Missing for GTA VI feel — prioritized

1. **Police chase feel**: keep the 3 s response, then make the chase last: lighter ramming, units that follow and box instead of stopping the player at 6 s, police cruiser art that is clearly not a taxi, and an audible siren check with headphones.
2. **A living city**: more lanes of traffic, parked cars, cars that react to the player, pedestrians along the whole strip, crossings and beach; workers and motion on the docks quay.
3. **Vehicles**: replace traffic, parked cars, taxis and police cars with proper models; wheel and rim detail, readable lights, interior, openable doors; boat on the water with a little motion.
4. **Characters**: per-ped body / height variation, face and idle variation, better hands and cloth detail at close range; hero fade when the camera is close.
5. **Backdrop**: ridge rock and scrub variety, islands, lighthouse, ships, far skyline haze for the horizon.
6. **World detail**: variations on the docks (wet concrete, signage, moving crane), neon district drive clip with reflections on wet road at night.
7. **Missions and shooting feel**: a first contact / mission layer, on-foot aiming polish, police on foot, wanted escape loop.
8. **HUD polish**: compact on-foot buttons on short screens, contextual hints, smaller minimap.
9. **Weather**: rain with puddles, spray, thunder, darker storm light; wet-road showcase clip.
10. **Recorder**: move off `ScreenCapture` per-frame capture (fixed-stride or RenderTexture path) so driving clips are clean and smooth.

## Conclusion

All 7 target bugs are fixed and shown in Play Mode footage. v0.4.1 is bumped to build 10; no IPA was built
(the next IPA is planned for 0.5.0, workflow still manual). The main remaining gaps are chase feel, traffic
and police vehicle art, character variety, and the docks being static.
