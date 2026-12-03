# Release Guide

This document explains how to publish a new server release.
It is intended for the developer — not end users (see `SETUP.md` for the user-facing guide).

> The Android app and its Google Play deployment were discontinued on 2026-08-30.
> The old workflow is kept in `archive/android-app/workflows/deploy-android.yml` for reference.
> The `PLAY_STORE_JSON_KEY` repository secret is no longer used and can be removed from GitHub.

---

## Releasing a new server version

1. Ensure all changes are merged to `main` and CI is green
2. Push a version tag:
   ```
   git tag v1.2.3
   git push origin v1.2.3
   ```
3. The **CI** workflow runs automatically and:
   - Builds and tests the server
   - Publishes the self-contained win-x64 server executable (version embedded via `InformationalVersion`)
   - Creates the portable zip and the Inno Setup installer
   - Before the Windows release job (`package-macos`, macOS runner; the release waits for it but does not fail with it): publishes self-contained `osx-arm64` and `osx-x64` builds, sets port 5001 in `appsettings.json`, adds `installer/macos/start.command`, ad-hoc signs, smoke-tests the server (`/api/status`, question bank) and zips them
   - Attaches everything to a new GitHub Release named `v1.2.3`. A failing macOS job does **not** block the Windows release (the Mac zips are then simply missing).

   - `package-linux` (ubuntu runners, native x64 and ARM64): publishes self-contained `linux-x64` and `linux-arm64` builds (port 5000), adds `installer/linux/start.sh`, smoke-tests the server and packs `.tar.gz` (keeps the executable bit). Like macOS, a failing Linux job does not block the Windows release.

To try the macOS and Linux packages without a release: GitHub → Actions → CI → **Run workflow** (`workflow_dispatch`); the zips appear as run artifacts (`macos-osx-x64`, `macos-osx-arm64`, `linux-linux-x64`, `linux-linux-arm64`).

No further action needed. `status.html` on existing installations will show an update banner once the new release is live.
