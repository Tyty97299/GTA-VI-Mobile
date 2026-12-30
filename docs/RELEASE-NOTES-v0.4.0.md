# GTA VI Mobile v0.4.0 (build 9) — release notes

Short notes (published on the GitHub release):

- **Palm wind**: palm fronds now sway in the sea breeze (fixed and proven with frame strips).
- **Sky and lighting**: a real sky with cloud structure, an HDR sun disc with tight glow, horizon haze that ties sea to sky, smooth time crossfade, matched sun colour and direction, skybox ambient light, tuned shadows (110 m, 3 cascades), restrained bloom, and warm lamp pools on the wet road at night.
- **Street kit**: Ocean Drive detail pass — kerbs and gutters, road decals, lamp glow, cafe strip, boardwalk, storefronts with awnings, rooftop parapets, neon blades with halos, hero hotel facades, matte dark marker pads, contact shadows under vehicles.
- **Causeway traffic**: AI traffic drives the causeway deck and the downtown overlook, with route points along the ramp, bend and straight.
- **Spatial audio**: AudioDirector with 3D sources for surf, traffic, cars, sirens and neon buzz.
- **Loading screen**: synthwave loading screen with logo, progress bar and tip line.

## Technical

- Version 0.4.0, iOS build number 9, Unity 6000.7.1f1, URP Mobile.
- Sky proof: `Screenshots_v040/sky_times/sky_{0800,1200,1830,2030,2300}.png` (fixed camera at (2.5, 2.4, 312), look (70, 22, 338), FOV 58).
- Lighting proof: `Screenshots_v040/01_day_boulevard.png` … `07_loading_screen.png`, plus `02_car_closeup_golden.png`.
- Play Mode recordings: `Screenshots_v040/recordings/c1_walk_boulevard.mp4` … `c8_loading_screen.mp4`.
- QA review: `Screenshots_v040/QA-REVIEW.md` (copy in `docs/QA-REVIEW-v0.4.0.md`).
- Xcode project: export `xcode-project-2026-12-30-0-4-0` → `GTAVIMobile_xcodeproj_v0.4.0.zip`.
- Workflow run and IPA details are appended after the cloud build.
