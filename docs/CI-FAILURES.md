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
