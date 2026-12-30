# GTA VI Mobile v0.4.0 (build 9) — release notes

Short notes (published on the GitHub release `v0.4.0`):

- **Palm wind**: palm fronds sway in the sea breeze.
- **Sky and lighting**: real sky with cloud structure, a small crisp HDR sun disc with glow only near the sun, horizon haze that ties the sea to the sky, smooth time crossfade, sun colour and direction matched to every sky phase, skybox ambient light, tuned shadows (110 m, 3 cascades), restrained bloom, and warm lamp pools on the wet road at night.
- **Street kit**: Ocean Drive detail pass — kerbs, road decals, lamp glow, cafe strip, boardwalk, storefronts with awnings, rooftop parapets, neon blades with halos, hotel facades, matte marker pads, contact shadows under cars.
- **Causeway traffic**: AI traffic on the causeway deck and the downtown overlook.
- **Spatial audio**: 3D sources for surf, traffic, cars, sirens and neon.
- **Loading screen**: synthwave loading screen with logo, progress bar and tip line.

## Release

- Release: https://github.com/Tyty97299/GTA-VI-Mobile/releases/tag/v0.4.0 (published by the workflow, marked latest).
- Asset: `GTAVIMobile_v0.4.0.ipa`, **202,426,388 bytes** (about 193 MB), unsigned, bundle id `com.tyty97299.gtavimobile`, version 0.4.0, build 9.
  https://github.com/Tyty97299/GTA-VI-Mobile/releases/download/v0.4.0/GTAVIMobile_v0.4.0.ipa
- Workflow run `52831375773` (`build-ipa.yml`, `workflow_dispatch` on `main`, commit `e946b39`): **success** (queued 20:14:26 UTC; build job 20:14–20:42 UTC; release job ran next and published v0.4.0). All steps green: version check (0.4.0, build 9), download of `xcode-project-2026-12-30-0-4-0`, level0 patch, Info.plist version, Xcode 26, xcodebuild, IPA pack, artifact upload, release publish.
- No CI failure occurred, so `docs/CI-FAILURES.md` has no new entry for v0.4.0.

## Commits

- `7d56c88` release: v0.4.0 – palm wind, sky and lighting, street kit, causeway traffic, audio, loading screen (222 files).
- `543b04e` build: keep the v0.4.0 shadow range (110 m, 3 cascades) in the iPhone export settings.
- `e946b39` build: v0.4.0 iPhone export writes Mobile quality shadow distance 110 m (this is the commit the workflow built).

## Xcode project export (PC-Tylian)

- Exported in the running Editor with `iPhoneBuildSetup.BuildXcodeProject()` (eval script `AgentScripts/RunExport.cs`): result **Succeeded**, 0 errors, 5 warnings, 1566.1 MB, 146 s. `Builds/iOS/Info.plist`: `CFBundleShortVersionString` 0.4.0, `CFBundleVersion` 9.
- Uploaded by `AgentScripts/up_xcode_v040.py` as release `xcode-project-2026-12-30-0-4-0` → `GTAVIMobile_xcodeproj_v0.4.0.zip`, 471,329,187 bytes.
- Lessons from the export (both fixed before the good export):
  1. The first export attempt failed with "Error building Player because scripts are compiling" because it ran while the Editor was still compiling the edited `iPhoneBuildSetup.cs`. Wait for `recompile_status` to finish before the export.
  2. `iPhoneBuildSetup.TuneMobileRenderPipeline` and the Mobile quality level reset `Mobile_RPAsset` to 80 m shadow distance and 2 cascades at export time, which would have shipped the old shadows. They now write the tuned 110 m / 3 cascades. The good export log shows `shadowDistance=110` and the URP asset stayed at 110 m / 3 cascades.

## Proof files (outside the repo, in `Screenshots_v040/`)

- Sky at 5 fixed times: `sky_times/sky_0800.png`, `sky_1200.png`, `sky_1830.png`, `sky_2030.png`, `sky_2300.png`.
- Lighting stills: `01_day_boulevard.png` … `07_loading_screen.png`, `02_car_closeup_golden.png`.
- Play Mode recordings: `recordings/c1_walk_boulevard.mp4` … `c8_loading_screen.mp4`.
- QA review: `QA-REVIEW.md` (copy in `docs/QA-REVIEW-v0.4.0.md`).
