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
   - Attaches both to a new GitHub Release named `v1.2.3`

No further action needed. `status.html` on existing installations will show an update banner once the new release is live.
