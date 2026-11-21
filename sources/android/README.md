# Native Android FTPS Server (Kotlin)

This is the **shipped** Android app. GitHub releases and RuStore build this tree, not the Avalonia/.NET Android project.

Third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and in the app menu. The .NET library is not part of this app and has no third-party dependencies.

## Why this exists

FOSS stores (F-Droid and similar) reject .NET/Avalonia APKs because they cannot rebuild them from source on Debian, and they reject packages over **30 MB**. This Gradle/Kotlin app is a few megabytes and is a normal Android source build.

`sources/FtpsServerAvalonia/FtpsServerAvalonia.Android` is still in the repository for reference. It is not maintained as the product app.

## Requirements

- minSdk 24 (Android 7.0)
- compileSdk 37.2
- targetSdk 36 (Android 16)
- JDK 21.0.12.1+1 (same OpenJDK build as the F-Droid builder; bytecode target stays 17)

## Product flavors

- `general` (default) — Privacy menu shows the embedded policy (OK to dismiss). No consent gate.
- `chinaPiplPolicy` — first-launch Agree/Disagree gate, persisted consent, withdraw from Privacy, wipe of app-private data only.

Local debug (three APKs): `./build-android.ps1` from the repo root, then optional `-Install`.
Local China-only release: `./build-android.ps1 -Release -ChinaPipl`.
CI AAB: `ftpsserver_<version>_android_china.aab`.
F-Droid / default store builds should use `assembleGeneralRelease`.
