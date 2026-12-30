# v0.3.5 pass notes — Ocean Drive detail, loading screens, UI polish

Date: 30 December 2026
Project: `D:/Creations/GTA VI Mobile/GTA VI Mobile` (Unity 6000.7.1f1, URP 17, iOS target)
Version: `0.3.5`, build number `8` (`iPhoneBuildSetup.BundleVersion`, `iPhoneBuildSetup.BuildNumber`, `ProjectSettings.asset` `bundleVersion`)

## 1. Build order (what to run to rebuild the pass)

1. `python Tools/fetch-v035-cc0.py` — downloads the 7 CC0 sets into `Assets/ViceCity/Textures/V035/CC0/`.
2. `python Tools/gen-v035-street-textures.py` — generates decals, glow/halo, interior backdrops and the 17 facade detail normals into `Assets/ViceCity/Textures/V035/`.
3. `V035Builder.All()` (`unity command script eval "V035Builder.All(); return \"ok\";"`) runs:
   - `PackPBR()` — 7 sets → `*_G.png` (R metallic, G AO, A 1−roughness).
   - `ImportV035Textures()` — import settings for the new textures.
   - `Materials()` — 52 URP materials in `Assets/ViceCity/V035/Materials/{CC0,Decals,Facade,Neon,Props}`.
   - `Wear()` — CC0 sets on `M_Asphalt`, `MI_Paving`, `M_Sand`; facade and storefront detail normals; stucco bump 1.25.
   - `Detail()` — builds the 10 combined meshes and places them under `Environment/Ocean Drive Detail (v0.3.5)` in `Assets/Scenes/ViceCity.unity`.
   - `IOSApply()` — ASTC guardrails on every texture folder (`ViceCity/Textures`, `Textures/Photo`, `V034/Textures`, `Resources/Loading`, hero car, character).

`V035Builder.Detail()` final log:

```
[V035] detail: modules=102 storefronts=102 awnings=68 blades=51 heroes=5 lamps(new)=17 lampGlow(old)=5 bollards=48 utilityBoxes=8 cafeSets=31 showers=7 beachBins=8 curbs=2 sides, boardwalk=412m
```

## 2. Detail inventory (Play Mode, `V035Ship.cs`)

```
V035 detail: objects=10 renderers=10 mats=46 tris=68070 verts=129918 colliders=0 staticFlagged=10
   - V035_Curbs_Gutters subs=2 tris=42 shadow=Off
   - V035_Road_Decals subs=6 tris=510 shadow=Off
   - V035_Glow_Decals subs=4 tris=282 shadow=Off
   - V035_Cafe_Strip subs=13 tris=23164 shadow=On
   - V035_Beach_Front subs=6 tris=6076 shadow=On
   - V035_Storefronts_Awnings subs=8 tris=10472 shadow=On
   - V035_Rooftops_Parapets subs=8 tris=13928 shadow=On
   - V035_Neon_Blades subs=4 tris=6324 shadow=On
   - V035_Hero_Facades subs=9 tris=2580 shadow=On
   - (Lamps_Bollards subs=6 tris=4692 shadow=On)
```

No colliders were added, so the v0.3.2 "no invisible walls" fix stays intact. Every renderer is flagged static.

## 3. CC0 sources

| Set | Source | Role |
| --- | --- | --- |
| `worn_asphalt` | Poly Haven, 1K | `M_Asphalt` (BC + `_G` mask packed from rough/AO) |
| `concrete_pavement` | Poly Haven, 1K | `MI_Paving` |
| `coast_sand_01` | Poly Haven, 1K | `M_Sand` |
| `white_stucco` | Poly Haven, 1K | Stucco materials |
| `brushed_concrete` | Poly Haven, 1K | Storefronts / trim |
| `Asphalt033` | ambientCG, 1K | Road decal detail |
| `Ground054` | ambientCG, 1K | Ground detail |

All are CC0 (public domain, commercial use allowed). No new car, palm or character assets were imported in this pass; the v0.3.4 hero assets (`SportCar_3`, R1 traffic cars, `PalmTreePack`, rigged `PlayerArmature`) are unchanged.

## 4. Loading screen (`Assets/ViceCity/Scripts/LoadingScreen.cs`)

- `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] BootHook()` creates a `DontDestroyOnLoad` `LoadingScreen` before the scene loads. `Awake()` builds the canvas (sorting order 600, `CanvasGroup` alpha 0).
- `GameBootstrap.Init()` (`GameCore.cs`) calls `LoadingScreen.Instance.BeginBootReveal()` after `GameFlow.BeginAtMenu()`; if the scene has no player, it calls `HideImmediate()`.
- `MenuSystem.StartNewGame()` / `ContinueGame()` and `MakeMissionStarter()` call `LoadingScreen.Instance.LoadIntoGame(action)`; the action is `GameFlow.StartNewGame` / `GameFlow.ContinueGame` (+ `MissionSystem.StartMission` for a map pin). While the loading screen is busy, new load requests are ignored.
- `GameRoutine`: fade in 0.24 s → run action → `GameFlow.PushOverlay()` (world frozen, HUD hidden) → `Resources.UnloadUnusedAssets()` (bar follows `op.progress`) → 5 end-of-frame warm-up frames → `READY` → `GameFlow.PopOverlay()` → fade out 0.5 s → canvas off.
- `BootRoutine`: opaque from frame 0 → `UnloadUnusedAssets()` → wait for `CarSpawner.Instance` and `PedestrianSpawner.Instance` (max 3 s) → 6 warm-up frames → `READY` → hold → fade out 0.6 s → canvas off.
- UI: `LoadingBackdrop.png` (1392×752, generated art, stored in `Resources/Loading`), navy `GradV` bottom shade (mirrored), pink/cyan glows, word-mark lockup ("grand theft" / "auto" / "VI" with warm shadow and outline / "M O B I L E   E D I T I O N"), pink + cyan rules, spinner (`GlassUI.SpinnerArc`), stage label, percent text, pill track with pink→orange fill and white sheen, tip line (7 tips), version line.
- All timers use `Time.unscaledDeltaTime` / `Time.unscaledTime`, so the screen animates while `Time.timeScale = 0`.
- Measured (Editor, active frames): boot reveal 1.99 s, continue load 1.79 s, new game load 1.80 s. Check script `AgentScripts/V035UIBootCheck.cs`, log `AgentScripts/v035_loading_out.txt`.

## 5. UI polish changes

| File | Change |
| --- | --- |
| `GlassUI.cs` | New code-drawn sprites: `PauseIcon`, `PhoneIcon`, `SpeakerIcon`, `MuteIcon`, `SpinnerArc` (+ `RoundBox`, `MakeShape` helpers). |
| `MenuSystem.cs` | Removed dead STORE / SOCIAL CLUB buttons; bottom row is now round sound toggle + full-width NEW GAME; round start button takes a sprite icon; version strings from `Application.version`; HUD round buttons use the pause and phone icons; PLAY gradient moved under the label (`SetSiblingIndex(2)`); map mission pins / mission start go through the loading screen. |
| `MobileTouchControls.cs` | Removed the `editorHint` "TOUCH CONTROLS TEST …" debug label from the HUD. |
| `GameCore.cs` | `GameBootstrap` starts the boot reveal (or hides it when there is no player). |

## 6. Checks and numbers

- Compile: 0 errors, `groundTruth.consoleErrors` 0.
- `AgentScripts/V035UIBootCheck.cs` → `v035_loading_out.txt` (see release notes §5).
- `AgentScripts/V035Ship.cs` → `v035_ship_out.txt`: rig, EXIT (3 layouts), 4 drives, night FX, LOD groups 359, doors (Armory, Market), CC0 wiring, detail inventory, 5 profile points.
- `AgentScripts/V035Delta.cs` → `v035_delta_out.txt`: detail ON 2,714 draw / 1,122,112 tris / 263 set-pass vs OFF 2,264 / 808,269 / 235.
- `AgentScripts/V035IOSCheck.cs`: 1K 63 normals 4x4 + 272 other 6x6, 0 non-matching; SportCar 8 other 6x6 2048; Character 3 normals 4x4 2048 + 6 other 6x6 2048.
- Profile (Editor, 952×437, `v035_ship_out.txt`): foot boulevard day 25.3 ms / 2,111 draw / 1,067,768 tris; hotel row 25.9 ms / 1,997 / 1,047,380; boardwalk 27.4 ms / 2,249 / 1,073,879; boulevard night 31.0 ms / 2,842 / 1,169,366; drive dusk 26.9 ms / 1,996 / 770,180.

## 7. IPA

- Xcode export: `V034Export.Run` → `iPhoneBuildSetup.BuildXcodeProject`, result Succeeded, 0 errors, 1543.5 MB, 371 s, version 0.3.5 (8).
- Zipped and uploaded by `AgentScripts/up_xcode_v035.py` as release `xcode-project-2026-12-30-0-3-5` → `GTAVIMobile_xcodeproj_v0.3.5.zip` (464,116,388 bytes).
- Dispatched `build-ipa.yml` (`AgentScripts/gh_dispatch.py`) → run `52775744859`: success. The release job attached `GTAVIMobile_v0.3.5.ipa` (196,699,805 bytes) to release `v0.3.5`.

## 8. Open work after v0.3.5

1. Draw-call reduction for mobile Metal: baseline is ~2,000–2,300 draw calls in the Editor scene and this pass adds ~300–450. Merge V035 prop materials, cut shadow casters on bollards / small cafe props, and re-measure on the device.
2. Device measurement on iPhone 15 Pro (Xcode Instruments, Metal HUD) for frame time at 60 FPS modes.
3. Skid mark spawn check (reported 0 active marks in the night FX check; code untouched since v0.3.4).
