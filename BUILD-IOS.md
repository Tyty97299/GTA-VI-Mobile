# Build for iPhone (iOS)

GTA VI Mobile runs on iPhone 15 Pro and newer. The installed app must stay under 4 GB (the project assets are about 50 MB).

## What is done

`Assets/ViceCity/Editor/iPhoneBuildSetup.cs` (menu `ViceCity > iOS > ...`) applies these settings. It writes absolute values only, so you can run it again and again:

- Company and product name `GTA VI Mobile`, bundle id `com.tyty97299.gtavimobile`, version `0.3.4`, build number `7`.
- iPhone only (the touch UI is laid out for iPhone landscape), device SDK (arm64), IL2CPP, linear colour space. Metal is the only graphics API: Unity 6000.7 has no OpenGL ES for iOS, and the script sets the iOS graphics API list to Metal (`m_APIs: 10000000i`). After an export Unity ticks "Auto Graphics API" for iOS again; the result is still Metal only.
- Orientation: landscape left and right only. Full screen on.
- App icon `Assets/ViceCity/Branding/AppIcon_1024.png` (pink/teal sunset, palm silhouette, RGB, no alpha) on every iPhone icon slot.
- Launch screen: plain dark background plus `Assets/ViceCity/Branding/Splash_Dark.png`.
- Quality level `Mobile`: vSync off, MSAA set on the URP asset (2x), shadows High, shadow distance 80, 2 pixel lights, realtime reflection probes on. The desktop level `PC` and the active quality level are not changed.
- URP asset `Assets/Settings/Mobile_RPAsset.asset` (mobile only): v0.3.3 look-dev values: MSAA 2x, render scale 1.0 (dynamic resolution is a fallback only and never goes below 0.85), shadow distance 80, 2 cascades, 2048 px shadow map, soft shadows on, depth texture on (water shader + SSAO), light SSAO renderer feature on `Mobile_Renderer.asset`, extra-light shadows off, light cookies off. HDR stays **on** because the scene uses Bloom (threshold 1.2) and the neon signs only glow when values above 1.0 survive; with HDR off the glow is lost. To try it, set `m_SupportsHDR` to `0` in that asset.
- Default texture compression for iOS: ASTC.
- XR/VR: the project has no XR plug-in package or XR loader. 360 stereo capture is off, ARKit is not required, and URP strips XR shader variants (`m_PrefilterXRKeywords`). The built-in `com.unity.modules.xr` engine module stays; removing it is not needed and can break packages.

`Assets/ViceCity/Scripts/MobilePerformance.cs` sets `QualitySettings.vSyncCount = 0` and `Application.targetFrameRate = 60` before the scene loads. It runs on phones only; desktop and Editor play mode are not changed. It also resets the dynamic-resolution scale to 1.0 at boot.

## v0.3.4 notes

- v0.3.4 is the hero asset + atmosphere pass: SportCar_3 hero car, R1 traffic and parked cars (3 authored LODs), PalmTreePack palms with a wind shader and LODs, GamedevDreamer rigged player with `ThirdPerson.controller` (`PlayerRig`), road/paving wear sets + decals, street clutter with GPU instancing, static flags + light probes + baked reflection probes, camera feel (speed FOV, spring lag, brake dip, road micro-shake), headlight cones/spots at dusk and night, skid marks and tyre particles.
- Texture budgets: road/paving/decal/palm/floor 1024 px ASTC 6x6, hero car and character 2048 px ASTC 6x6.
- New runtime textures loaded from `Resources/V034`: `T_HeadlightCone`, `T_SkidMark`, `T_SmokePuff`.

## v0.3.3 notes

- v0.3.3 is a look-dev release (URP quality, PBR materials, reflection probes, atmosphere, water). It has **no IPA**: one IPA is built every two updates and v0.3.2 already had one. The next IPA is for v0.3.4.
- The asset upgrade audit (what to swap for realistic models, with poly budgets and texture specs) is in `docs/ASSET-AUDIT-v0.3.3.md`.

## Performance in v0.3.2

- Graphics quality modes (Settings > Graphics, or `GameSettings.SetQuality`): `60 FPS PERFORMANCE`, `60 FPS BALANCED` (default on phone), `30 FPS HIGH FIDELITY` (targets 30 fps, longer shadows, higher LOD bias, MSAA on desktop).
- Dynamic resolution (`Assets/ViceCity/Scripts/PerfManager.cs`, `PerfDirector`): driven by the measured rolling frame time, the GPU load estimate and the effect load (rain, explosions, dense traffic) — not by wanted level. It steps the render scale down (to 0.60 / 0.65 / 0.72 per mode) and back up when the frame time recovers.
- Baked occlusion culling (`Assets/Scenes/ViceCity/OcclusionCullingData.asset`), static batching, LOD groups on scene props and all traffic/street-prop prefabs (`Assets/ViceCity/Meshes/LOD`, made by `ViceCityPerfSetup.ApplyAll`), GPU Resident Drawer and GPU occlusion culling in the URP assets (Forward+ renderer), plus pooling for bullets, shell casings, sparks, particles, explosions, floating money popups, traffic and peds, and one shared slow-tick manager.
- Settings > Performance Overlay shows FPS, frame time, worst frame, GC alloc per frame, draw calls, triangles, render scale and effect load.

## Launch crash fix in v0.2.1

The v0.2.0 Xcode export (`xcode-project-2026-12-28-0-2-0`) crashes about half a second after the Unity splash on iPhone. The exported `Data/level0` has a BuildingSpot component on the Market checkout counter with a 32 byte header only, and the two MonoScript objects stored inside that file have an empty name. `BuildingSpot` and `TrafficSignalNetwork` were the second MonoBehaviour in `EnterableBuilding.cs` and `TrafficSignal.cs`; Unity needs each MonoBehaviour class in its own file with the same name.

- `BuildingSpot` now lives in `Assets/ViceCity/Scripts/BuildingSpot.cs`, `TrafficSignalNetwork` in `Assets/ViceCity/Scripts/TrafficSignalNetwork.cs` (new `.meta` files with new GUIDs). `Tools/fix-scene-scripts.py` rewrites the references in `Assets/Scenes/ViceCity.unity`; the workflow `.github/workflows/fix-scene-scripts.yml` commits that change on push.
- For the iOS build, the workflow step `Patch the level0 scene data (v0.2.1 launch crash fix)` runs `Tools/patch-ios-level0.py` on `Builds/iOS/Data/level0` after it unzips the release. The script repairs the Market spot (fields: building = B_Market, Shop, `SHOP`, `use the checkout counter`, radius 2.2) and the two MonoScript names, and does nothing when a newer export from the fixed scene is used.

## iOS Build Support module

Installed. Unity 6000.7.1f1 keeps it at `C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Data\PlaybackEngines\iOSSupport`.
Unity 6.7 moved `PlaybackEngines` under `Editor\Data`; the older path `Editor\PlaybackEngines\iOSSupport` does not exist.

Unity 6000.7 raises the minimum iOS version to **16.0**. The script requests 15.0 and reads the value back; Unity builds with 16.0. iPhone 15 Pro and newer ship with iOS 17 or later.

## Apply the settings (Windows)

Menu: `ViceCity > iOS > Apply iPhone Player Settings`

```bat
"C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "D:\Creations\GTA VI Mobile\GTA VI Mobile" -executeMethod iPhoneBuildSetup.ApplyIPhoneSettings -logFile "D:\Creations\GTA VI Mobile\GTA VI Mobile\Logs\ios-setup.log"
```

## Build the Xcode project (Windows)

Menu: `ViceCity > iOS > Build Xcode Project (to Builds/iOS)`

```bat
"C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "D:\Creations\GTA VI Mobile\GTA VI Mobile" -executeMethod iPhoneBuildSetup.BuildXcodeProject -logFile "D:\Creations\GTA VI Mobile\GTA VI Mobile\Logs\ios-build.log"
```

Output: `Builds\iOS\Unity-iPhone.xcodeproj`. The build uses the ViceCity scene only, with development build off and script debugging off.

- If the iOS module is missing, the method logs a clear error and exits with code 1. It does not crash.
- The method switches the active build target to iOS for the export, then restores the previous target (Standalone Windows). If the switch fails, it stops before building. If the editor was already on iOS before the export, switch back with `ViceCity > iOS > Restore Desktop Build Target (Standalone)` (batch: `-executeMethod iPhoneBuildSetup.RestoreDesktopBuildTarget`).

## Make the .ipa (not possible on Windows)

Unity on Windows only exports the Xcode project. The final compile, code signing and `.ipa` need macOS with Xcode.

1. Copy the `Builds\iOS` folder to a Mac with Xcode 16 or newer. Or send it to a macOS cloud runner, for example a GitHub Actions `macos-15` runner.
2. Open `Builds\iOS\Unity-iPhone.xcodeproj` in Xcode.
3. Select the `Unity-iPhone` target > Signing & Capabilities > turn on "Automatically manage signing" > pick your Team. Keep the bundle id `com.tyty97299.gtavimobile`.
4. Connect the iPhone (or pick "Any iOS Device (arm64)"), then Product > Archive.
5. In the Organizer click "Distribute App", then pick Development (for your own phone), Ad Hoc or App Store Connect. Xcode exports the `.ipa`.

On the Mac you can start the archive from the terminal:

```sh
cd Builds/iOS
xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' -archivePath build/Unity-iPhone.xcarchive archive
```

Then export the `.ipa` from the Organizer, or with `xcodebuild -exportArchive` and an `ExportOptions.plist` that holds your team id and method.
