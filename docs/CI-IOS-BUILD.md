# Build the iPhone app in the cloud (GitHub Actions)

This page tells you how to get an unsigned `GTAVIMobile_v<version>.ipa` from GitHub. You do not need a Mac. GitHub lends an Apple Silicon Mac runner (`macos-15`) for the build.

The workflow is `.github/workflows/build-ipa.yml` in the private repository `Tyty97299/gtavimobile`.

## What the workflow does

1. Reads the app version from `ProjectSettings/ProjectSettings.asset` (`bundleVersion`). Today this is `0.3.5` (build number 8).
2. Selects Xcode 26 on the runner. Unity 6000.7 needs Xcode 26 or later.
3. Installs Unity `6000.7.1f1` (Apple Silicon) and the iOS Build Support module from Unity's official installer files. It does not use Unity Hub: Unity Hub 4 no longer accepts headless install commands, so the runner downloads the two fixed installer files for this exact version and installs them with the macOS installer. This is the same method that works on a clean macOS runner without signing in to Hub.
4. Activates your Unity licence with the repository secrets.
5. Runs Unity in batch mode with `-executeMethod iPhoneBuildSetup.BuildXcodeProject`. This is the project's own method: it applies the iPhone settings and writes the Xcode project to `Builds/iOS`.
6. Runs `xcodebuild` with code signing off (`CODE_SIGNING_ALLOWED=NO`, no provisioning profile, no team).
7. Packs the `.app` into `Payload/` and zips it into `GTAVIMobile_v<version>.ipa`.
8. Uploads the `.ipa` as a run artifact (`GTAVIMobile-unsigned-ipa`) and creates or updates the GitHub Release `v<version>` with the `.ipa` attached.

At the end of the run (also when a step fails) the workflow gives the Unity licence seat back to Unity.

## Secrets you must add (only you can do this)

Go to the repository on GitHub:

`https://github.com/Tyty97299/gtavimobile` > **Settings** > **Secrets and variables** > **Actions** > **New repository secret**.

Add these two secrets:

| Secret name | Value |
| --- | --- |
| `UNITY_EMAIL` | The email address of your Unity account (the Unity ID you use with Unity Hub). |
| `UNITY_PASSWORD` | The password of that Unity account. |

Optional, only for a paid Unity Pro or Plus plan:

| Secret name | Value |
| --- | --- |
| `UNITY_SERIAL` | Your Unity serial key, in the form `XX-XXXX-XXXX-XXXX-XXXX-XXXX`. Get it at `https://id.unity.com/en/subscriptions`. |

Notes:

- **Unity Personal (free) needs only `UNITY_EMAIL` and `UNITY_PASSWORD`.** Do not add `UNITY_SERIAL` for a free plan. The runner asks Unity for a temporary Personal seat and returns it when the run ends.
- **Never paste a password in a chat or in a file in the repository.** Type it only in the GitHub secret form. Secrets are encrypted and are not shown again.
- Get the email and password from your Unity ID: open `https://id.unity.com` and sign in. If you do not remember the password, use "Forgot your password" there.
- **Two-factor authentication (2FA) blocks the automated Unity sign-in.** If your Unity account has 2FA on, the "Activate the Unity license" step fails. Use a Unity account without 2FA for CI (a second free Unity account with its own Personal licence works), or turn 2FA off for the CI account.
- **Unity Personal allows a small number of active seats.** If a run says no seats are available, sign in at `https://id.unity.com`, release old seats, or use a separate free Unity account for CI. Do not start two builds at the same time with the same account.

## Start a build

1. Open `https://github.com/Tyty97299/gtavimobile/actions`.
2. Click **Build unsigned iOS IPA** in the left list.
3. Click **Run workflow** (right side), keep the branch `main`, and click **Run workflow**.
4. Wait. Click the run to see each step.

When the run is green:

- The `.ipa` is on the run page under **Artifacts** as `GTAVIMobile-unsigned-ipa` (kept for 90 days).
- The same `.ipa` is attached to the release `v<version>`: `https://github.com/Tyty97299/gtavimobile/releases/latest`.
- The logs are under **Artifacts** as `build-logs` (kept for 14 days): `unity-build.log`, `xcodebuild.log`, `unity-activate.log`, `unity-return.log`.

To install on your iPhone 15 Pro, download `GTAVIMobile_v<version>.ipa` and import it in LiveContainer (or your sideload tool). The `.ipa` is unsigned on purpose: LiveContainer signs it with your own Apple ID when it starts the app.

## How long it takes

About 35 to 55 minutes on one run:

| Part | Time |
| --- | --- |
| Download and install Unity + iOS module (about 4 GB) | 5 to 12 minutes |
| First project import and Unity Xcode export | 10 to 25 minutes |
| `xcodebuild` (IL2CPP compile) | 5 to 12 minutes |
| Pack and upload the `.ipa`, release | 1 to 3 minutes |

The macOS runner costs 10 times the normal rate in GitHub Actions minutes. On the GitHub Free plan (2,000 minutes per month for private repositories) that is about 2 to 4 builds per month. Check **Settings > Billing and plans** to see your minutes. A public repository gets free macOS runner minutes, but this repository is private on purpose.

To change the version later: change `BundleVersion` in `Assets/ViceCity/Editor/iPhoneBuildSetup.cs` (the build method writes this value into the app on every run), then run `ViceCity > iOS > Apply iPhone Player Settings` on the PC, or edit `bundleVersion` in `ProjectSettings/ProjectSettings.asset` to the same value. Commit and push. The workflow makes `GTAVIMobile_v<new version>.ipa` and the release `v<new version>`. If the built app version and `ProjectSettings/ProjectSettings.asset` disagree, the "Pack the unsigned IPA" step stops with an error.

## When it fails

Open the failed run, click the red step, and read the last lines. Then download the `build-logs` artifact if the run made one. Do not paste secrets in an issue or chat.

| Message or symptom | What to do |
| --- | --- |
| `The repository secrets UNITY_EMAIL and UNITY_PASSWORD are not set` | Add the two secrets as shown above. Check the names are exact (capital letters, underscore). |
| `Unity Personal license activation failed` | Check `UNITY_EMAIL` and `UNITY_PASSWORD` by signing in at `https://id.unity.com`. If the log says `No seat available`, release old seats at `https://id.unity.com`. If the account has 2FA, use a Unity account without 2FA. |
| `No Xcode 26 was found` | GitHub changed the runner image. Open `.github/workflows/build-ipa.yml` and change `runs-on: macos-15` to `runs-on: macos-26` (that image has Xcode 26 by default). |
| Install step fails while downloading | Unity's download server had a short problem, or the version file moved. Re-run the workflow. The installer links are on `https://unity.com/releases/editor/whats-new/6000.7.1f1` under "Manual installs" and "Component installers". |
| `The iOS Build Support module (PlaybackEngines/iOSSupport) was not found` | The iOS module installer did not run. Look at the install step log and re-run. |
| `[iPhoneSetup] The iOS Build Support module is not installed` | Same cause as above. The workflow links the module into the place the method checks; read the install step log. |
| `Unity Xcode export failed` | Read `unity-build.log` in `build-logs`. Find lines with `error CS` (a script does not compile) or the first `[iPhoneSetup]` error. The same error can be seen on the PC with the batch build command in `BUILD-IOS.md`. |
| `xcodebuild` step fails (exit 65) | Read `xcodebuild.log` in `build-logs`. Search for `error:`. If the log blames missing Xcode features, check that the "Select Xcode 26" step picked Xcode 26.3. |
| `No .app bundle was found` | `xcodebuild` did not make a product. Read the `xcodebuild` step log. |
| `The built app version ... does not match bundleVersion` | `BundleVersion` in `iPhoneBuildSetup.cs` and `bundleVersion` in `ProjectSettings/ProjectSettings.asset` are different. Make them the same. |
| Release step fails with `Resource not accessible by integration` | In the repository, open **Settings > Actions > General > Workflow permissions** and select **Read and write permissions**, then re-run the workflow. |
| Run is cancelled at 120 minutes | Something hung. Download `build-logs` and read the end of `unity-build.log` and `xcodebuild.log`. |

If a run fails after the licence step, check that the "Return the Unity license seat" step ran. If it shows a warning, release the seat at `https://id.unity.com` before you run again.

## What the workflow does not do

- It does not sign the app and does not use an Apple Developer account. That is intentional for LiveContainer.
- It does not run on every push. It runs only when you start it from the Actions tab.
- It does not change the game code or assets.
