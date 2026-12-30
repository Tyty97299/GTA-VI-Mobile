# GTA VI Mobile v0.3.5 — Ocean Drive look pass, branded loading screens, polished front end

Unity 6000.7.1f1 · URP · iOS 16+ · bundle version `0.3.5` · build number `8`

v0.3.5 finishes the Ocean Drive street-detail pass on top of v0.3.4 and adds the two things the game was missing to feel like a finished product: a branded loading screen (at boot and between the menu and the world) and a cleaner, consistent front end with real icons and no debug labels.

---

## 1. Street-level look pass (Ocean Drive Detail v0.3.5)

All new geometry is built by one editor script (`Assets/ViceCity/Editor/V035Builder.cs`) into **10 combined static meshes** with one submesh per material. They are parented under `Environment/Ocean Drive Detail (v0.3.5)` in `Assets/Scenes/ViceCity.unity`. The pass adds **0 colliders** (no invisible walls) and **68,070 triangles / 129,918 vertices** in 46 submeshes.

| Mesh (in `Assets/ViceCity/V035/Meshes`) | Submeshes | Triangles | What it adds |
| --- | --- | --- | --- |
| `V035_Curbs_Gutters` | 2 | 42 | Raised curbs and gutters on both sides of the boulevard |
| `V035_Road_Decals` | 6 | 510 | Tar cracks, repair patches, crosswalk, sand drift, oil stains, puddles |
| `V035_Glow_Decals` | 4 | 282 | Soft ground glow under the new lamps and neon (additive `ViceCity/Sign` shader) |
| `V035_Lamps_Bollards` | 6 | 4,692 | 17 new lamp posts, 48 bollards, 8 utility boxes |
| `V035_Cafe_Strip` | 13 | 23,164 | 31 cafe table sets (tables, chairs, umbrellas) on the sidewalk and promenade |
| `V035_Beach_Front` | 6 | 6,076 | 412 m boardwalk, 7 outdoor showers, 8 beach bins |
| `V035_Storefronts_Awnings` | 8 | 10,472 | 102 recessed storefront bays with glass, interior planes and 68 awnings |
| `V035_Rooftops_Parapets` | 8 | 13,928 | Roof parapets, HVAC boxes and vents on the hotel row |
| `V035_Neon_Blades` | 4 | 6,324 | 51 neon blade signs with halo sprites (`T_Neon_Halo`) |
| `V035_Hero_Facades` | 9 | 2,580 | 5 hero facade modules (Art Deco fins, bands, entrance canopies) |

Why the triangle count is that high: the pass uses one merged mesh per material and a lot of repeated small props, so there are few draw calls but 68k triangles. The first four meshes (curbs, decals, glow, hero facades) cast no shadows.

### CC0 assets imported (free, commercial-safe)

Raw maps are downloaded by `Tools/fetch-v035-cc0.py` into `Assets/ViceCity/Textures/V035/CC0/`. `V035Builder.PackPBR()` packs each set into a `*_G.png` mask (R = metallic, G = ambient occlusion, A = 1 − roughness) for the URP Lit material.

| Source | Asset | Used on |
| --- | --- | --- |
| Poly Haven | `worn_asphalt` | Boulevard asphalt (`M_Asphalt`), tiling 0.25 |
| Poly Haven | `concrete_pavement` | Sidewalk paving (`MI_Paving`), tiling 0.5 |
| Poly Haven | `coast_sand_01` | Beach sand (`M_Sand`), tiling 0.25 |
| Poly Haven | `white_stucco` | Stucco facade materials (detail albedo + bump 1.25) |
| Poly Haven | `brushed_concrete` | Storefront / trim detail |
| ambientCG | `Asphalt033` | Road detail / decal source |
| ambientCG | `Ground054` | Ground detail source |

`Tools/gen-v035-street-textures.py` then derives the rest from those CC0 maps plus drawing: tar crack, repair patch, crosswalk, sand drift, oil stain, mirror puddle, soft glow, neon halo, three interior backdrops (bar, cafe, shop) and 17 facade detail normal maps (`Textures/V035/FacadeN/*_DetailN.png`).

**Not imported this pass:** no new car, palm or character assets. The game keeps the v0.3.4 hero assets: `SportCar_3` player car, the R1 traffic cars, `PalmTreePack` palms and the rigged `PlayerArmature` character (with `Right_Hand` gun sockets). They were already imported and verified in v0.3.4; v0.3.5 makes the street around them denser and better lit.

### Material tweaks
- `V035_Decal_PuddleMirror` alpha 0.34, smoothness 0.87; the older `V034_Decal_Puddle` alpha 0.22, smoothness 0.85 (puddles read as wet, not as holes).
- Repair patch tinted (0.50, 0.50, 0.52), alpha 0.80.
- Storefront glass alpha 0.32; interior emission raised (2.1 / 1.95 / 1.75) so shop interiors glow at dusk.
- 52 new materials in `Assets/ViceCity/V035/Materials/{CC0,Decals,Facade,Neon,Props}`.

## 2. Loading screens (new)

New script `Assets/ViceCity/Scripts/LoadingScreen.cs`. It builds its own canvas at runtime (sorting order 600) and is created with `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)`, so it covers the screen from the first frame of the scene.

**What it looks like:** a full-screen Vice City sunset backdrop (`Resources/Loading/LoadingBackdrop.png`: pastel hotel row, neon teal and pink, big sun on the horizon, palms on the right, dark calm water on the left), a soft navy gradient on the bottom third, the "grand theft auto VI — MOBILE EDITION" word mark bottom-left with a pink rule, a pink-to-orange progress bar with a white sheen, a rotating pink spinner, the stage label on the left, the percentage on the right, a gameplay tip line ("TIP …") and "VICE CITY · v0.3.5" in the bottom-right corner. The backdrop is cover-cropped for any screen aspect.

**Boot screen** (play start): shown from the first frame; stages are real work, not fake timers:
1. `STARTING VICE CITY` → `LOADING CITY DATA` — `Resources.UnloadUnusedAssets()` (bar follows its real `progress`).
2. `SPAWNING TRAFFIC AND CROWD` — waits until `CarSpawner` and `PedestrianSpawner` exist.
3. `WARMING SHADERS` — 6 end-of-frame warm-up frames over the menu camera.
4. `READY` → holds 0.3 s → fades out 0.6 s to the live start menu.

**Menu → world screen** (PLAY, NEW GAME, or a mission pin on the map): fades in 0.24 s over the menu, then runs the real load (save file or new game reset, player teleport, camera snap) under the opaque overlay, freezes the world (`GameFlow.PushOverlay`) while the remaining stages run (`ENTERING VICE CITY` → `STREAMING THE CITY` → `PREPARING SHADERS` → `READY`), then resumes the world as it fades out 0.5 s into the HUD.

Measured in Play Mode (Editor): boot reveal **1.99 s**, game loads **1.79 s** (continue) and **1.80 s** (new game). The loading canvas is switched off when idle, so it costs nothing during gameplay and adds 0 draw calls in the game.

## 3. Professional polish

- **Start menu:** the dead STORE and SOCIAL CLUB pills only showed a toast and are removed. The bottom row is now a round sound toggle (speaker / mute icon, red when muted) and a full-width **NEW GAME** button. The footer shows the live version (`v0.3.5`), and the Settings / About panels say `VICE CITY · v0.3.5` instead of `LIQUID GLASS · v0.3.2`.
- **Real icons:** new vector-style sprites drawn in code (`GlassUI.cs`): pause bars, phone, speaker, muted speaker and loading spinner. The two round HUD buttons show the pause and phone icons instead of the text "II" and "TEL".
- **No debug labels:** the "TOUCH CONTROLS TEST · F2 TOGGLES · MOUSE EMULATES FINGER …" line is removed from the HUD.
- **PLAY button:** the warm gradient now sits under the label, so "PLAY · CONTINUE STORY | ONLINE" stays crisp.
- Version strings come from `Application.version`, so they update with the build.

## 4. iOS guardrails (ASTC, 1024 / 2048)

`V035Builder.IOSApply()` set the import settings on every texture folder (`ViceCity/Textures`, `Textures/Photo`, `V034/Textures`, `Resources/Loading`, hero car, character). Final check (`AgentScripts/V035IOSCheck.cs`):

- 1K `ViceCity/Textures`: 63 normal maps ASTC 4x4, 272 other maps ASTC 6x6, 1024 max — 0 non-matching.
- 2K `SportCar`: 8 other maps ASTC 6x6 at 2048 — 0 non-matching.
- 2K `Character`: 3 normal maps ASTC 4x4, 6 other maps ASTC 6x6 at 2048 — 0 non-matching.

## 5. Checks (Play Mode, Unity 6000.7.1f1)

- Compiles with 0 errors; `groundTruth.consoleErrors` = 0 and `compilationFailed` = false. No new console errors from the loading screen or UI.
- **Loading screen / menu** (`AgentScripts/V035UIBootCheck.cs`, `AgentScripts/v035_loading_out.txt`):
  - `LoadingScreen` exists at play start, runs the boot reveal, ends with the start menu visible and the loading canvas off.
  - PLAY with a save goes through the loading screen: world frozen during load (`over=1, ts=0`), then `state=Playing over=0 ts=1 paused=False`.
  - NEW GAME without a save goes through the same path (`1.80 s`).
  - HUD icons: pause = true, phone = true, no text labels left. Start menu: NewGame present, Round_Sound present with `GlassSpeakerIcon`, Store / SocialClub gone.
  - Screenshots: `Screenshots_v035/loading/01_boot_loading.png`, `02_start_menu.png`, `03_game_loading.png`, `04_in_game_hud.png`, `05_start_menu_clean.png`, `06_settings.png`, `07_about.png`, `08_map.png`, `09_pause.png`, `10_phone.png`.
  - Pause opens (`Paused, ts=0`), resumes, phone opens (`over=1`) and closes back to `Playing, over=0, ts=1, paused=False` (`AgentScripts/v035_menus_out.txt`).
- **Regression** (`AgentScripts/V035Ship.cs`, `AgentScripts/v035_ship_out.txt`), all pass after the UI work:
  - Rig: `Right_Hand`, `ArmR` under the right hand, 4 gun models, `ThirdPerson.controller`.
  - EXIT works at 100 %, 130 % and mirrored layout; player lands at y 0.22.
  - Drives: boulevard / beach road / ring road 134 km/h, sand 103 km/h; max car Y 0.03 / 0.15 / 0.30; vertical speed 0.000–0.030; FOV 62 → 72.
  - Night FX: 2 headlight cones, 2 spot lights; LOD groups 359 (hero car 3, palms 185).
  - Doors: Armory and Market open, walk in and out, close again.
  - CC0 textures wired: road `worn_asphalt_BC`, mask `worn_asphalt_G`, paving `concrete_pavement_BC`, sand `coast_sand_01_BC`.
  - Detail object: 10 objects, 46 submeshes, 68,070 tris, 129,918 verts, 0 colliders, static flags on.
- **Look screenshots:** 15 shots in `Screenshots_v035/after/` re-rendered with the clean HUD (day, dusk, night on foot, hotel row, curbs/gutters/decals, crosswalk/puddles, cafe and storefronts, storefront close-up, neon at dusk, cafe lamp glow at night, hero facade day and dusk, boardwalk, beach dusk, rooftops, drive at dusk), with the v0.3.4 shots in `Screenshots_v035/before/`.

## 6. Performance (Editor Play Mode, 952 × 437 Game view)

| View | Avg frame | Avg draw calls | Avg triangles |
| --- | --- | --- | --- |
| Foot, boulevard day | 25.3 ms (39.5 fps) | 2,111 | 1,067,768 |
| Foot, hotel row day | 25.9 ms (38.6 fps) | 1,997 | 1,047,380 |
| Foot, boardwalk day | 27.4 ms (36.5 fps) | 2,249 | 1,073,879 |
| Foot, boulevard night | 31.0 ms (32.2 fps) | 2,842 | 1,169,366 |
| Drive, dusk (beach road, 102 km/h) | 26.9 ms (37.1 fps) | 1,996 | 770,180 |

- Detail pass ON vs OFF (same camera, `AgentScripts/v035_delta_out.txt`): ON 2,714 draw calls / 1,122,112 tris / 263 set-pass vs OFF 2,264 / 808,269 / 235. The new street detail adds about **+300–450 draw calls** (including extra shadow passes) and **+314k triangles**.
- **Honest gap:** these are Editor numbers, not device numbers. Even before this pass the Editor scene sat at ~2,000–2,300 draw calls, far above the 150–300 target for mobile Metal. The detail pass makes that gap larger. 60 FPS on the iPhone 15 Pro is **not verified**; it needs a device profile (Xcode Instruments / Metal HUD) and then a draw-call cull: merge materials across `V035_Cafe_Strip`, `V035_Rooftops_Parapets` and `V035_Storefronts_Awnings`, and cut shadow casters on the small props.

## 7. Not verified / known limits

- No run on a physical iPhone. The numbers above are Editor numbers.
- Unity Personal licence: the Unity splash still shows for a moment before the scene's first frame on iOS; the native iOS launch screen (`Splash_Dark.png`) leads into our branded loading screen.
- Skid marks were 0 in the night FX check in this run (unchanged from v0.3.4 code; not part of this pass).

## 8. IPA build

- Xcode project exported on PC with `iPhoneBuildSetup.BuildXcodeProject` (`V034Export.Run`): result **Succeeded**, 0 errors, 14 warnings, 1543.5 MB, 371 s, version 0.3.5 (8).
- Uploaded as release `xcode-project-2026-12-30-0-3-5` → `GTAVIMobile_xcodeproj_v0.3.5.zip`, 464,116,388 bytes, https://github.com/Tyty97299/GTA-VI-Mobile/releases/download/xcode-project-2026-12-30-0-3-5/GTAVIMobile_xcodeproj_v0.3.5.zip
- Workflow run `52775744859` (`build-ipa.yml`, `workflow_dispatch` on `main`, commit `d8b108e`): **success** (queued 15:00 UTC, build job 15:05:26–15:29:37 UTC, release job 15:29:44–15:30:09 UTC). Version check 0.3.5 build 8, Xcode project download, level0 patch, Info.plist version, Xcode 26, `xcodebuild`, IPA pack, artifact upload and `Publish v0.3.5` all passed.
- Asset: **`GTAVIMobile_v0.3.5.ipa`**, 196,699,805 bytes, https://github.com/Tyty97299/GTA-VI-Mobile/releases/download/v0.3.5/GTAVIMobile_v0.3.5.ipa (unsigned; install with LiveContainer or another sideload tool that signs with your Apple ID).
- The IPA is ~33 MB larger than v0.3.4 (163 MB) because of the new CC0 maps, decal and interior textures, and the 10 new detail meshes.
- **Not verified:** the app running on a physical iPhone. The IPA is built and attached, but no device run or device profile was done in this pass.
