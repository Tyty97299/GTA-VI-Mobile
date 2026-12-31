# GTA VI Mobile — STANDBY handoff

Date: 2026-12-31.

## Status

**PAUSED / STANDBY since 2026-12-31.** Do not start any new pass until Tylian asks.

Project folder: `D:/Creations/GTA VI Mobile/GTA VI Mobile` (the repo is in the inner folder).
Unity Editor: `6000.7.1f1` (revision `d6f3d73be958`), project `ViceCity`, target iOS.

## Shipped version

- Current shipped version: **0.4.0 build 9**, commit `e946b39`.
- GitHub release: `v0.4.0`, asset `GTAVIMobile_v0.4.0.ipa` (202,426,388 bytes, unsigned).
- Repo: https://github.com/Tyty97299/GTA-VI-Mobile
- Release: https://github.com/Tyty97299/GTA-VI-Mobile/releases/tag/v0.4.0

### What v0.4.0 added, in plain words

- Real sky and lighting at several times of day: sun, clouds, haze, shadows, night lamp pools.
- Palm wind: palm fronds sway in the sea breeze.
- Blender street props: Ocean Drive detail pass (kerbs, decals, lamps, cafe strip, storefronts, hotel facades, neon).
- Spline roads: causeway deck road with AI traffic and the downtown overlook.
- Spatial audio: 3D sound sources for surf, traffic, cars, sirens and neon.
- QA clips: 8 Play Mode recordings and stills in `Screenshots_v040/`, reviewed in `docs/QA-REVIEW-v0.4.0.md`.

## State of the v0.4.1 pass (checked from git on 2026-12-31)

The v0.4.1 pass is **already committed and pushed**. It is not uncommitted work.

- Commit `685b50e`: `feat: v0.4.1 fixes the 7 worst v0.4.0 QA bugs (build 10)`.
- `origin/main` is at `685b50e` (same hash as local `main`).
- `ProjectSettings/ProjectSettings.asset` has `bundleVersion: 0.4.1`.
- Working tree: no modified tracked files. Only untracked files exist (see below).
- Files from the v0.4.1 pass are in commit `685b50e`:
  `Assets/ViceCity/Editor/V041Builder.cs`, `Assets/ViceCity/Editor/V041World.cs`,
  `Tools/gen_v041_textures.py`, `Assets/ViceCity/Scripts/WorldAtmosphere.cs`,
  `Assets/ViceCity/Scripts/Pedestrian.cs`, `Assets/ViceCity/Scripts/PoliceSpawner.cs`,
  `Assets/ViceCity/Scripts/EnterableCar.cs`, `docs/QA-REVIEW-v0.4.1.md`,
  V041 models, materials, textures, shader, and the updated scene.
- Ignored/untracked helper scripts on disk (not in git): `AgentScripts/V041Shots.cs`,
  `AgentScripts/V041RecClip.cs`, `AgentScripts/V041PedDiag.cs` (the `AgentScripts/` folder is not tracked).
- Untracked files left on disk (do not delete, do not commit unless asked):
  - `Tools/Blender/reports/v041_*.png` and `v041_*_report.txt` (Blender proof renders and reports)
  - `Tools/splice_ped.py`
  - `Tools/Blender/__pycache__/`
  - `Screenshots/v030/` and `Screenshots/v031/`
- Proof files outside the repo: `Screenshots_v041/` with stills `01`–`20` and 7 clips in
  `Screenshots_v041/recordings/` (`c1`–`c7`).

## The 7 v0.4.1 goals and how far each got

All 7 goals are finished and shown in Play Mode footage. Details are in `docs/QA-REVIEW-v0.4.1.md`.

| # | Goal | State | Proof |
|---|------|-------|-------|
| A | Real lit characters (hero + pedestrians with faces, clothes, hair) | Done | `V041_Hero.fbx`, `V041_Ped.fbx`, lit URP materials with self-fill; stills `01`–`04b`, clip `c1` |
| B | Coastal ridge behind the beach (replaces flat teal hill) | Done | `V041World.cs` + `CoastalRidgeV041.asset` + `VCRidge.shader`; stills `08`–`10` |
| C | Car rear deck and door panels | Done | `V041_SportCar.fbx` with rear deck, spoiler, light bar, plate, exhausts, panels; clip `c6`, stills `05`, `06`, `06b`, `07` |
| D | Populated docks quay | Done | `Docks Quay Detail (v0.4.1)` chunk + moored fishing boat; clip `c5`, stills `11`–`14` (static props only) |
| E | Police in range in about 3 s | Done | `WantedSystem.cs`, `PoliceSpawner.cs`, `AudioDirector.cs`; c4 log: first chaser in view at 0.33 s, under 25 m at 3.64 s |
| F | Driving HUD out of the view | Done | `MobileTouchControls.cs`, `MinimapHUD.cs`; clip `c3`, stills `15`, `19` |
| G | Camera pushout off palm trunks | Done | `ThirdPersonCamera.cs` sphere-cast and arm shortening; clip `c7` (0 frames inside a palm), still `20` |

Note: v0.4.1 is bumped to build 10. **No IPA was built for 0.4.1** (the next IPA is planned for 0.5.0).

## Still-open issues

### From v0.4.0 QA (all 7 main ones were fixed in v0.4.1, see above)

The v0.4.0 open list was A–L in `docs/QA-REVIEW-v0.4.0.md`. A–G are fixed in `685b50e`.
Not touched in 0.4.1, still open (all Low):

- H Causeway overlook centre climb at the end of c4.
- I Dark road at the night horizon before lamp pools.
- J Rain streaks in c6 at night (weather not reset).
- L No neon strip drive clip yet.
- K Recording tearing from `ScreenCapture` (capture only).

### Still open after v0.4.1 (`docs/QA-REVIEW-v0.4.1.md`)

1. Wanted/chase: lead unit rams and boxes the player by about 6 s; needs a longer rolling chase. (Medium)
2. Police art: police cars are cloned traffic sedans with a light bar; siren checked by logs, not by ear. (Medium)
3. Vehicles: traffic, parked and police cars are old low-poly meshes; car rims flat, glass dark, no opening doors. (Medium)
4. Characters: still stylized low-poly, one shared ped mesh, no face animation, stiff hero arms. (Medium)
5. Ridge: still mostly tan rock, no distant islands, lighthouse or far city haze. (Low)
6. Docks: all static (no moving crane or workers). (Medium)
7. HUD: on-foot right button cluster still covers part of the view; drive HUD corners sit over the sidewalk. (Low)
8. Camera: arm pulls in to about 2 m near palms/posts and the hero does not fade. (Low)
9. Recording: `ScreenCapture` tearing in a few c3/c4 frames; c4–c7 captured at 3.3–4.2 fps. (Low)
10. From v0.4.0 not touched: H, I, J, L above. (Low)

## Next steps when work resumes

1. Read `docs/QA-REVIEW-v0.4.1.md` and pick the next pass (the QA doc lists priorities: chase feel, police/traffic art, character variety, living docks). The v0.4.1 pass itself is already finished, committed (`685b50e`) and pushed. Proof clips in `Screenshots_v041/recordings/` and `docs/QA-REVIEW-v0.4.1.md` already exist.
2. Next IPA and GitHub release at **0.5.0** (no IPA at 0.4.1). Build the IPA through `build-ipa.yml` with a fresh PC Xcode export, then publish `GTAVIMobile_v0.5.0.ipa`.
3. Keep `docs/CI-FAILURES.md` updated if a run fails (no new entry for v0.4.0 or v0.4.1 so far).

## Known missing audio WAVs

Folder `Assets/ViceCity/Resources/Audio/` **does not exist on disk** (not in `Assets/ViceCity/Resources/`).
All 13 optional staged WAVs are missing; the game uses its procedural fallback in
`Assets/ViceCity/Scripts/AudioDirector.cs` (list `StagedAudioNames`):

- `engine_idle`
- `engine_mid`
- `engine_high`
- `tire_loop`
- `siren_wail`
- `horn_car`
- `door_open`
- `door_close`
- `footstep_concrete`
- `footstep_sand`
- `amb_coast_loop`
- `amb_city_loop`
- `amb_docks_loop`

## Version rules

- IPA name: `AppName_vX.Y.Z.ipa` (for example `GTAVIMobile_v0.5.0.ipa`).
- One IPA every 2 updates (0.4.0 got an IPA; 0.4.1 does not; 0.5.0 gets the next one).
- GitHub release right after every version.
- Free assets and free tools only.
- Unity version: `6000.7.1f1`; repo `github.com/Tyty97299/GTA-VI-Mobile`.

## On this PC when the standby was written

- Unity Editor `6000.7.1f1` was open on `GTA VI Mobile - ViceCity - iOS` (PID 16164) with its helpers
  (`UnityPackageManager`, `Unity.DataStore`, `Unity.ILicensing.Client`, `Unity.ILPP.Runner`,
  `UnityShaderCompiler`, `UnityAutoQuitter`, `UnityCrashHandler64`, and the two AssetImportWorker
  Unity processes). Unity Hub was not running. No Blender, ffmpeg, OBS, adb or recorder process was running.
- These were closed as part of the standby.
