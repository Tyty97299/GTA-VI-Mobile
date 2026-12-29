# GTA VI Mobile v0.3.4

Hero asset + street-realism pass for **GTA VI Mobile** on iPhone. Free assets only (Unity Asset Store free packs). No gameplay, physics, input, UI or mission logic was changed; the camera feel changes are the ones asked for in the brief.

- Bundle id: `com.tyty97299.gtavimobile`
- Version `0.3.4` (build `7`), iOS project, Unity 6000.7.1f1, URP 17.7.0, iOS Metal
- IPA: `GTAVIMobile_v0.3.4.ipa`, 163,188,477 bytes (unsigned, built by `build-ipa.yml` run `52629037114` on a `macos-15-intel` runner)
- Xcode project: export `xcode-project-2026-12-29-0-3-4` (`GTAVIMobile_xcodeproj_v0.3.4.zip`, 430,520,812 bytes), exported on PC with `iPhoneBuildSetup.BuildXcodeProject` (result Succeeded, 0 errors)

## 1. Hero meshes swapped for realistic free models
- **Hero car**: `Car_3_Normal_1` / `SportCar_3` (29,091 tris FBX; in scene LOD0 = 25,343 tris in 11 renderers: body with 6 submeshes, front/rear lights, mud, plastics, steels, windows, 4 separate rotating wheels). Scale 0.5, wheel radius 0.38 m, ground offset from bounds. Rebuilt URP materials: Complex Lit clear-coat paint plus plastic, under-car, projector, headlight, tail light, windows, mud, steel, wheel. LOD1 12,604 tris / LOD2 3,773 tris are real vertex-clustered meshes (`V034Builder.Simplify`).
- **Traffic and parked cars**: `R1` (HYPER SPORT) replaces sedans in all 9 traffic prefabs and the 19 parked-car positions. Each prefab uses the 3 authored LODs of the FBX (`R1_LOD0` ~16k, `R1_LOD1` ~2.5k, `R1_LOD2` ~1k) with separate wheels, glass, steering wheel and lamps, 4 paint colours (`red`, `yellow`, `bluegreen`, `dark`) matching the old traffic colours. The low-poly parked-car mesh keeps its collider but its renderer is off.
- **Palms**: `PalmTreePack` `Palm_1_1` (8,688 tris, trunk/leaf submeshes) replaces all 184 `LP_Palm_Tree_02` instances. New `ViceCity/PalmWind` shader (alpha cutout, Cull Off, wind sway, subtle translucency), trunk capsule collider, LODGroup with LOD1 3,651 / LOD2 1,378 tris.
- **Player**: `PlayerArmature` (47,884 tris skinned humanoid, 68 bones, 2K body/arms/legs maps) replaces the box-limb character. `ThirdPerson.controller` drives it through the new `PlayerRig` (`Speed`, `MotionSpeed`, `Grounded`, `FreeFall`, `Jump`). The template's own StarterAssets controller/CharacterController/PlayerInput are removed so nothing moves the model but the player controller. Gun models stay on the right hand through a new `ArmR` anchor parented to `Right_Hand`. The old character is kept as `Resources/FleeingDriver.prefab` for carjack drivers.

## 2. Grime, seams and road wear
- New procedural sets in `Assets/ViceCity/Textures/V034` (`Tools/gen-v034-wear-textures.py`, numpy + Pillow): `T_RoadWear_BC/N/G` (4 m tile: aggregate, cracks, tar seams, oil, worn wheel tracks) and `T_PavingWear_BC/N/G` (2 m tile: slab joints, stains, worn edges).
- `M_Asphalt` now uses the road wear set (tiling 0.25), `MI_Paving` the paving set (tiling 0.5), lane paint gets the wear normal and less gloss.
- Decal materials (alpha blended, smoothness from the wet/metal map): puddle, oil, wall-base AO, grime streak, gutter dirt. Placed by `V034Builder.Decals`: 124 gutter strips, 70 puddles, 26 oil stains, 134 wall-base AO strips and 134 grime streaks (raycast onto the hotel row and the side street).

## 3. Baked static lighting and probes
- All environment renderers are flagged BatchingStatic / Occluder / Occludee / ReflectionProbeStatic (1700 renderers); no ContributeGI, so no mesh needed lightmap UV2.
- `Light Probes (v0.3.4)`: 999 light probes in a 9 x 3 grid over the boulevard and sidewalks plus the side street.
- `Reflection Probes Beach (v0.3.4)`: 5 **baked** box-projected reflection probes (4 along the beach strip, 1 on the side street, 128 px, HDR); the 7 realtime probes on Ocean Drive stay.
- `V034LightingSettings.lightingSettings` + `Lightmapping.Bake()` ran: 999 baked light probes, baked reflection probes, and a lightmap atlas set for the GI-flagged renderers.

## 4. Street clutter with GPU instancing
- New instanced prop prefabs in `Assets/ViceCity/V034/Prefabs` (URP Lit material copies with GPU instancing on): bench (`BENCH`), trash bin, newspaper box, parking meter, fire hydrant, lifeguard tower (with LOD1), modern street lamp (glass made emissive for dusk/night).
- 76 props placed by `V034Builder.Clutter()` along both boulevard sidewalks, the beach promenade, the side street and 4 lifeguard towers on the sand, with free-space and collider checks.

## 5. Camera feel, headlights, skid marks, particles
- `DrivingCamera`: speed FOV boost up to +11 degrees, spring/lag chase, lateral turn offset, brake dip, road-bump micro-shake (Perlin noise scaled by a raycast on asphalt / sand).
- `VehicleLighting` (added to every car at runtime): two additive headlight cones on all cars and two realtime spot lights on the player car, fading in at dusk (18:18-19:24) and out at dawn (05:48-06:48). Tail-light slots are found on the new car meshes by material name, so brake/reverse lights still glow.
- `TireFx` (runtime): 96 pooled skid quads + pooled tyre smoke and sand/dust particle systems from the rear wheels; `T_SkidMark`, `T_SmokePuff`, `T_HeadlightCone` load from `Resources/V034`.

## iOS guardrails
- 1024 px ASTC 6x6 for road, paving, decal and palm maps; 2048 px for hero car and character maps.
- LOD groups: hero car 3 LODs, every parked car and traffic car 3 LODs, every palm 3 LODs, lifeguard tower 2 LODs.
- GPU instancing on all clutter materials, palm, decal and road materials.

## Checks (Play Mode, Unity 6000.7.1f1)
- Compiles with zero errors; zero new console errors.
- Rig: `PlayerRig` present, `ThirdPerson.controller` assigned, `Right_Hand` found, `ArmR` under the right hand with 4 gun models; walking moves the player 6.0 m in 1.2 s with Animator `Speed` = 2.20, idle returns to 0, model stays at local (0,0,0).
- EXIT works at 100 %, 130 % and mirrored layouts at 57 km/h.
- Full-speed drives: boulevard, beach road and ring road at 134 km/h with car Y max 0.03/0.15/0.00, player Y same, vertical speed 0.000; sand run 104 km/h, no flying. FOV rises from 62.2 to 72.1 at speed.
- Night: 2 headlight cones and 2 spot lights on the player car; hard braking at 70 km/h leaves 28 skid marks and emits smoke particles.
- Doors: Armory and Market open, player walks in and out, door closes again.
- LOD groups in scene: 359 (hero car 3, palm 185, parked car LODGroup on every Visual).

## IPA build
- Workflow run `52629037114` (`build-ipa.yml`, `workflow_dispatch` on `main`, commit `2846bf7`): success. The Mac runner was given at once; steps 1 to 7 passed (version check 0.3.4 build 7, download of `xcode-project-2026-12-29-0-3-4`, level0 patch, Info.plist version, Xcode 26), `xcodebuild` succeeded, the unsigned IPA was packed and the `Publish v0.3.4` job attached it to the `v0.3.4` release.
- Asset: `GTAVIMobile_v0.3.4.ipa`, 163,188,477 bytes, https://github.com/Tyty97299/GTA-VI-Mobile/releases/download/v0.3.4/GTAVIMobile_v0.3.4.ipa
The first try (`52627297752`) failed in `xcodebuild`: the PC zip had skipped every folder named `build`, including `Il2CppOutputProject/IL2CPP/build`. It is logged in `docs/CI-FAILURES.md`.

## Not verified
- The iOS IPA build itself (unsigned, needs the macOS runner) and the app running on a physical iPhone.
- Lightmap look on real iOS hardware; some environment meshes log zero-area lightmap UV warnings during the bake and receive GI from probes instead.
- How far the static batching and GPU instancing gain lands on device (no device profiler run here).
