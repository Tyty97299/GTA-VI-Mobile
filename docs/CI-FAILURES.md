# CI failures

One entry per failed or cancelled run, newest last. Keep old entries.

## 2026-12-28 19:09 UTC - run 52362866468 - Build unsigned iOS IPA

- Repo: Tyty97299/GTA-VI-Mobile (renamed from gtavimobile). Branch `main`, commit `a286017`, dispatch by Tyty97299.
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (macos-15) cancelled after 15 m 4 s. The `Publish v${{ needs.build.outputs.version }}` job was skipped. No step of the build ran.
- Annotations: "The job was not acquired by Runner of type hosted even after multiple attempts" (failure) and "Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times" (notice).
- What failed: GitHub never gave the run a macOS runner. The project, the Unity install and the licence step were not reached, so nothing in the repo is at fault. No job logs exist (`BlobNotFound`).
- How to fix: run the workflow again later from Actions > Build unsigned iOS IPA > Run workflow. If the same message comes back, check the account's macOS Actions minutes and billing, since macOS minutes are billed at a higher rate, and re-run at a quieter time. Pointing more than one job at macos-15 in the same workflow makes the queue worse, so keep the build to a single macOS job.

## 2026-12-28 19:31 UTC - run 52366756949 - Build unsigned iOS IPA (second cancellation)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `4a61abb` (traffic, carjacking, imported assets), dispatch by Tyty97299.
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (macos-15) cancelled after 15 m 4 s, exactly like run 52362866468. The publish job was skipped and no build step ran.
- Annotations: the same two, "The job was not acquired by Runner of type hosted even after multiple attempts" (failure) and the macOS arm64 capacity notice (notice). No logs exist.
- What failed: the same as the run above. GitHub gave no macOS runner, so the repo, the workflow and the Unity licence secrets were never tested.
- How to fix: two runs in a row with the same 15 minute queue timeout points at the account side, not the code. Check Settings > Billing for GitHub Actions: the included macOS minutes for the plan, any spending limit set to 0, and whether the account is restricted from hosted macOS runners. A public repo on the free plan gets limited macOS minutes, so when they run out every macOS job queues and dies this way. Until it is fixed, run the workflow at a quiet hour once, and do not start repeated builds. If macOS minutes cannot be used, the other route is a Mac with Xcode and Unity on it, or a self-hosted runner.

## 2026-12-28 20:42 UTC - run 52379057347 - Build unsigned iOS IPA (third cancellation)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `061cfa91` (docs only), dispatch by Tyty97299 at 20:27 UTC, the same afternoon.
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (macos-15) cancelled after 15 m 4 s. The publish job was skipped. No step ran.
- Annotations: the same failure and the same macOS arm64 capacity notice. No logs exist.
- What failed: three runs, three identical 15 minute queue timeouts, all in the afternoon. The repo has not been the problem in any of them.
- How to fix: it is the account side. In GitHub, open Settings > Billing and plans > Plans and usage: check the macOS included minutes left, the spending limit (a limit of $0 blocks overage and kills macOS jobs), and the payment method. On the free plan a public repo gets a small macOS allowance, and when it runs out macOS jobs queue and then cancel with this exact message. Also check Settings > Actions > General that nothing blocks macOS runners. If the allowance is the cause, either buy more minutes or build on a Mac. Do not keep dispatching builds until that page is checked.

## 2026-12-28 21:02 UTC - run 52383238985 - Build unsigned iOS IPA (first run on macos-15-intel, failed at Unity licence)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `c595b8f` (workflow moved to the free Intel Mac runner `macos-15-intel` with the Intel Unity package).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: the Mac was given straight away. Steps 1 to 4 passed (checkout, version check, Xcode 26.3 selected) and Unity 6000.7.1f1 with iOS support installed (4.76 GB, about 9.5 minutes). Step `Activate the Unity license` failed after 4 s.
- Log (`unity-activate.log`): `Failed getting authentication token. Unauthorized: {"message": "Invalid Credential", "code": "143.002"}`. Warning: the licence seat could not be returned.
- What failed: the repo secrets UNITY_EMAIL and UNITY_PASSWORD are not accepted by Unity. Nothing after activation ran.
- How to fix: either put the right Unity email and password in the secrets (no 2FA), or put the licence file `UnityEntitlementLicense.xml` from a licensed PC (`%LOCALAPPDATA%\Unity\licenses`) into a secret and write it to `~/Library/Application Support/Unity/licenses/` on the runner. That secret is `UNITY_LICENSE_XML`.

## 2026-12-28 21:26 UTC - run 52386526994 - Build unsigned iOS IPA (licence-file run, cancelled in queue)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `c595b8f`. Workflow now writes `UNITY_LICENSE_XML` to the runner's licence folder instead of using the password.
- Result: job `Build GTAVIMobile IPA` on `macos-15-intel` cancelled after 15 m 5 s with the same "The job was not acquired by Runner of type hosted even after multiple attempts" annotation. It never started, so the licence-file step was never tested.
- What failed: the free Intel Mac runner is not always handed out either. The 21:02 run got one instantly, this one got none.
- How to fix: this is why the build moved to the PC export route. Unity on PC-Tylian exports the Xcode project, the zip goes into a GitHub pre-release, and the workflow only downloads it and runs `xcodebuild`. No Unity install and no Unity licence in the cloud. See chat "GTA VI Mobile IPA without Unity license".

## 2026-12-28 22:03 UTC - run 52395103255 - Build unsigned iOS IPA (PC export route, xcodebuild failed)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `3e8b17f` (workflow now downloads the exported Xcode project from a GitHub release and runs `xcodebuild`; no Unity in the cloud).
- Result: the Mac was given at once and the route worked: checkout, version check and Xcode 26 selection passed, the Xcode project was downloaded from the `xcode-project` release in 39 s, then step `Build the app without code signing (xcodebuild)` failed after 17 m 25 s. `Pack the unsigned IPA` and `Upload the IPA artifact` were skipped; the `logs` artifact was uploaded.
- Annotation: "Process completed with exit code 65" (failure), plus a Node.js 20 deprecation warning for actions/checkout@v4 and actions/upload-artifact@v4 (warning). Exit 65 is a Xcode build error, not a signing or runner problem.
- What failed: `xcodebuild` rejected the exported project. The exact compiler or linker message is in the run's `logs` artifact (`xcodebuild.log`). Common causes with a Unity export built on Windows: a missing or stale Unity iOS build support in the export, the target deployment version above what Xcode 26 accepts, an architecture mismatch (arm64 target compiled on an Intel Mac runner), or a scheme name that does not match.
- How to fix: open the `logs` artifact of run 52395103255, read the first `error:` line in `xcodebuild.log` and fix that. Keep the whole fix inside the repo and on the PC export side: export with the same Unity version and iOS build support module, set the scheme to `Unity-iPhone`, add `-arch arm64` for the device build, and set `IPHONEOS_DEPLOYMENT_TARGET` to a version Xcode 26 supports. Then upload a fresh `xcode-project` release and re-run the workflow.

## 2026-12-29 14:07 UTC - run 52534027915 - Build unsigned iOS IPA (v0.2.1, pack failed on the version check)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `674e95d` (the v0.2.1 launch crash fix and version bump).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: steps 1 to 7 passed: checkout, version check (version 0.2.1, build 3), download of the release `xcode-project-2026-12-28-0-2-0`, `Patch the level0 scene data (v0.2.1 launch crash fix)` passed, Xcode 26 selected, `xcodebuild` succeeded in 18 m 51 s. Step `Pack the unsigned IPA` failed after 1 s, so the IPA upload and the release were skipped.
- Annotation: "The built app version 0.2.0 does not match bundleVersion 0.2.1 in ProjectSettings/ProjectSettings.asset. Check BundleVersion in Assets/ViceCity/Editor/iPhoneBuildSetup.cs." (failure), plus the Node.js 20 deprecation warning for actions/checkout@v4 and actions/upload-artifact@v4.
- What failed: the Xcode project is the prebuilt export from the owner's PC. Its `Builds/iOS/Info.plist` still says `CFBundleShortVersionString` 0.2.0 and `CFBundleVersion` 2, so the built app carried the old version while the workflow read 0.2.1 from `ProjectSettings/ProjectSettings.asset`. The version check stopped the pack. The app build itself was fine.
- How to fix: the workflow has a new step `Set the app version in the exported Info.plist` before `xcodebuild`. It writes `CFBundleShortVersionString` and `CFBundleVersion` from `ProjectSettings.asset` into `Builds/iOS/Info.plist` with PlistBuddy. A new Unity export writes these values itself, so the step then only writes the same values again.

## 2026-12-29 14:07 UTC - run 52534027915 - Build unsigned iOS IPA (v0.2.1 patch build, failed at Pack the unsigned IPA)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `674e95d` (v0.2.1 launch crash fix: `ProjectSettings` bundleVersion 0.2.1, iPhone build 3, new `Tools/patch-ios-level0.py` step that repairs `Data/level0` before the build).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: the Mac was given at once and steps 1 to 7 passed. The Xcode project came from release `xcode-project-2026-12-28-0-2-0` (`GTAVIMobile_xcodeproj_v0.2.0.zip`, 313666984 bytes), the level0 patch step passed, Xcode 26 was selected, and `xcodebuild` finished in 18 m 51 s. Step `Pack the unsigned IPA` failed after 1 s, so `Upload the IPA artifact`, the `Publish` job and the release were skipped. The `logs` artifact was uploaded.
- Log (`8_Pack the unsigned IPA`): `App bundle: Builds/iOS/build/Build/Products/Release-iphoneos/GTAVIMobile.app`, `Display name: GTA VI Mobile`, `Bundle id: com.tyty97299.gtavimobile`, `Version: 0.2.0 (build 2)`, then `##[error]The built app version 0.2.0 does not match bundleVersion 0.2.1 in ProjectSettings/ProjectSettings.asset. Check BundleVersion in Assets/ViceCity/Editor/iPhoneBuildSetup.cs.` Exit code 1. Three annotations: that error, `Process completed with exit code 1`, and a Node.js 20 deprecation warning.
- What failed: the app compiled fine, and the level0 crash fix did reach the app bundle. Only the version check stopped it: the downloaded Xcode project is the v0.2.0 export, so the app it builds still reports 0.2.0 (build 2), while the repo now says 0.2.1 (build 3).
- How to fix: pick one. (a) Export a fresh Xcode project from Unity on PC-Tylian after the 0.2.1 bump and upload it as a new `xcode-project-*` release, then re-run. (b) Keep the v0.2.0 export and patch its version numbers before `xcodebuild`: write the version and build number read from `ProjectSettings/ProjectSettings.asset` into `MARKETING_VERSION` and `CURRENT_PROJECT_VERSION` of `Builds/iOS/Unity-iPhone.xcodeproj/project.pbxproj` and into `CFBundleShortVersionString` and `CFBundleVersion` of `Builds/iOS/Info.plist` (PlistBuddy). Option (b) needs no new Unity export and keeps the IPA and the release tag at 0.2.1.

## 2026-12-29 14:52 UTC - run 52543181367 - Build unsigned iOS IPA (v0.3.0, cancelled in queue)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `b346970` (Release v0.3.0: menus, missions, living world and touch UI, bundleVersion 0.3.0 build 4 on top of the v0.2.1 launch crash fix).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (`macos-15-intel`) was dispatched at 14:37:49 UTC and cancelled 15 m 5 s later. It was never given a runner (`runner_id: 0`), no step ran, no logs exist. The `Publish v…` job was skipped. This is the same 15 minute queue timeout as runs 52362866468, 52366756949, 52379057347 and 52386526994.
- What failed: GitHub did not hand out a hosted macOS runner. The v0.3.0 code, workflow and licence secrets were not tested by this run. Run 52538400222 (v0.2.1) got a Mac at once about 15 minutes earlier, so this is runner capacity, not the repo.
- How to fix: dispatch the same workflow again on `main` (the code and version checks are unchanged from the v0.2.1 run that passed) and wait for the Mac to be given. One run at a time: if a dispatch sits queued past 15 minutes it dies this way. Never dispatch a second build while the first is still queued. If every attempt keeps timing out for a whole day, check Settings > Billing and plans for the macOS included minutes and the spending limit.

## 2026-12-29 17:26 UTC - run 52574641720 - Build unsigned iOS IPA (v0.3.2, cancelled in queue)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `9e003ad` (Release v0.3.2: no-fly clamps, EXIT and HUD layout, dusk look pass, bundleVersion 0.3.2 build 5).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (`macos-15-intel`) was dispatched at 17:26:25 UTC and cancelled after 15 m 4 s. It was never given a runner (`runner_id: 0`), no step ran, no step logs exist. The `Publish v…` job was skipped. Same 15 minute queue timeout as runs 52362866468, 52366756949, 52379057347, 52386526994 and 52543181367.
- What failed: GitHub did not hand out a hosted macOS runner. The v0.3.2 code, workflow and release steps were not tested by this run. Nothing in the repo is at fault.
- How to fix: dispatch the same workflow again on `main` and wait for the Mac. One run at a time, never a second dispatch while the first is still queued. If several attempts in a row time out, wait a quiet hour and dispatch once more, then check Settings > Billing and plans for the macOS included minutes and the spending limit.

## 2026-12-29 22:26 UTC - run 52627297752 - Build unsigned iOS IPA (v0.3.4, xcodebuild failed on the IL2CPP script)

- Repo: Tyty97299/GTA-VI-Mobile. Branch `main`, commit `60e8d87` (v0.3.4 hero assets, street wear, lighting and camera pass, bundleVersion 0.3.4 build 7).
- Workflow: `.github/workflows/build-ipa.yml`
- Result: the Mac was given at once. Steps 1 to 7 passed: checkout, version check (0.3.4, build 7), release `xcode-project-2026-12-29-0-3-4` downloaded (`GTAVIMobile_xcodeproj_v0.3.4.zip`, 348206769 bytes), level0 patch, Info.plist version, Xcode 26.3 selected. Step `Build the app without code signing (xcodebuild)` failed after 58 s with exit code 65. `Pack the unsigned IPA`, the IPA artifact and the `Publish` job were skipped. The `logs` artifact was uploaded.
- Log (`8_Build the app without code signing (xcodebuild)`): the UnityFramework C and C++ files compiled, then the `GameAssembly` target failed in its script phase:
  `chmod: .../Builds/iOS/Il2CppOutputProject/IL2CPP/build/deploy_x86_64/il2cpp: No such file or directory`
  `.../Script-C62A2A42F32E085EF849CF0B.sh: line 87: .../IL2CPP/build/deploy_x86_64/il2cpp: No such file or directory`
  `Command PhaseScriptExecution failed with a nonzero exit code` and `** BUILD FAILED **`.
- What failed: the exported Xcode project has the IL2CPP sources (`Il2CppOutputProject/IL2CPP/libil2cpp`, `external/baselib`) but not the Mac host binaries that run IL2CPP. The script phase prints `Lib arch: arm64`, `Host arch: x86_64` and then looks for `build/deploy_x86_64/il2cpp`, which the export does not contain. So `xcodebuild` has no `il2cpp` to run and stops before it builds `GameAssembly`. The Unity code, the scene and the version numbers are not at fault.
- How to fix: two routes, both free. (a) Build on an arm64 Mac runner instead of `macos-15-intel`, so the script asks for `deploy_arm64`; use `runs-on: macos-15` and confirm the export really ships `Il2CppOutputProject/IL2CPP/build/deploy_arm64/il2cpp` and `bee_backend/mac-arm64/bee_backend`. (b) Keep `macos-15-intel` and make the PC export complete: the export step must copy the Mac IL2CPP host folder from the Unity editor's iOS build support (`Editor/Data/IL2CPP/build/deploy_x86_64` and `deploy_arm64`) into `Builds/iOS/Il2CppOutputProject/IL2CPP/build/` before zipping. Either way, after the zip changes, upload a fresh `xcode-project-*` release (the workflow picks the newest one) and run `build-ipa.yml` once. A pre-check step in the workflow that fails with a clear message when `IL2CPP/build/deploy_*/il2cpp` is missing would catch this in seconds instead of after the compile.


- Correction: the export did contain the Mac IL2CPP host tools at `Builds/iOS/Il2CppOutputProject/IL2CPP/build/deploy_x86_64/` (`il2cpp`, `il2cpp-compile`, `bee_backend/mac-x64/bee_backend`). They were left out when `AgentScripts/up_xcode.py` zipped the folder, because its rule skipped every folder named `build`. After fixing the zip rule (skip only top-level `Builds/iOS/build`), the re-packed zip (430,520,812 bytes) was uploaded over the same asset and run `52629037114` built and published `GTAVIMobile_v0.3.4.ipa` (163,188,477 bytes) with no change to the workflow or the runner.