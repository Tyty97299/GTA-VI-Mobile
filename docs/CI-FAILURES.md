# CI failures

One entry per failed or cancelled run, newest last. Keep old entries.

## 2026-12-28 19:09 UTC - run 52362866468 - Build unsigned iOS IPA

- Repo: Tyty97299/GTA-VI-Mobile (renamed from gtavimobile). Branch `main`, commit `a286017`, dispatch by Tyty97299.
- Workflow: `.github/workflows/build-ipa.yml`
- Result: job `Build GTAVIMobile IPA` (macos-15) cancelled after 15 m 4 s. The `Publish v${{ needs.build.outputs.version }}` job was skipped. No step of the build ran.
- Annotations: "The job was not acquired by Runner of type hosted even after multiple attempts" (failure) and "Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times" (notice).
- What failed: GitHub never gave the run a macOS runner. The project, the Unity install and the licence step were not reached, so nothing in the repo is at fault. No job logs exist (`BlobNotFound`).
- How to fix: run the workflow again later from Actions > Build unsigned iOS IPA > Run workflow. If the same message comes back, check the account's macOS Actions minutes and billing, since macOS minutes are billed at a higher rate, and re-run at a quieter time. Pointing more than one job at macos-15 in the same workflow makes the queue worse, so keep the build to a single macOS job.
