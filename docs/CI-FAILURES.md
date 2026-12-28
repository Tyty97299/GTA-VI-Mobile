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
