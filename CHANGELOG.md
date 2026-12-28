# 2026.12.28
(unpublished)

## Changes
- Avalonia 12.2.2 with the Fluent2 theme. SkiaSharp stays on 3.119.4, which is the version Avalonia 12.2.2 is built against. DialogHost.Avalonia is 0.12.4, HarfBuzzSharp is 15.0.0.100, Tmds.DBus.Protocol is 0.95.2, and Microsoft.Extensions.Logging and Microsoft.Extensions.DependencyInjection are 11.0.1. The Console, Windows, and Avalonia third-party notices list those versions.
- Tests: xunit.v3 4.0.4 replaces the deprecated xunit 2.9.3 package. Microsoft.NET.Test.Sdk 18.13.0 and xunit.runner.visualstudio 4.0.2 stay. coverlet.collector 10.1.1, NLog 6.2.2, and NLog.Extensions.Logging 6.3.0 stay as they are.
- Android: Kotlin 2.5.0, Android Gradle Plugin 9.5.3, Gradle 9.9.4, Compose BOM 2026.12.00, AndroidX Core KTX 1.20.0, Activity Compose 1.13.1, and Build Tools 37.0.0. Lifecycle 2.11.1, coroutines 1.11.0, DocumentFile 1.1.0, and Bouncy Castle PKIX 1.87 stay as they are. Compose needs compileSdk 37.2 and minSdk 24, so Android 6.0 is no longer supported. The third-party notice lists the APK libraries.

## Bug Fixes
- Linux: the Ubuntu installer and the Debian and Arch packages depend on a color emoji font, so the window icons can fall back to it.
- Linux source installer: uses a private cache directory, validates the release version, builds as the invoking user, and installs the published files with sudo. Package installation no longer stops at the apt confirmation prompt when the script is run with `wget ... | bash`, and Ubuntu 26.04 `/tmp` quota limits do not stop the install.
- Linux: settings secrets and the generated certificate password are encrypted with a per-user key file instead of a key derived from world-readable machine-id. Existing files are rewritten on first read after the update.

# 2026.11.13

## Changes
- Console, Windows, Avalonia: the applications target .NET 11, and runtime async is enabled. Avalonia is 12.1.6. NLog.Extensions.Logging is 6.3.0. NLog stays 6.2.2. The third-party notices list those versions.
- Library: the NuGet package targets .NET 10 and .NET 11. An application that stays on .NET 10 can keep using it. The .NET 11 build enables runtime async.
- Android: Bouncy Castle PKIX 1.87 and Android Gradle Plugin 9.5.1. Kotlin 2.4.21 and Compose BOM 2026.09.00 are unchanged. The Android notice lists the APK libraries on their own.

## Bug Fixes
- Library, Android: a directory listing sends each name as it is read. Before, LIST, NLST, and MLSD built the whole list and wrote nothing until that finished. On Android each file was a separate documents query, so a Camera folder of about 1400 files produced no bytes for 20 seconds and the client closed the data connection (`MLSD failed`, broken pipe).
- Library: a Linux or macOS data connection can resume the control session again. Passing a cipher-suite policy made .NET turn the OpenSSL session cache off, `SSL_get0_session` is only a macro so the session could not be read, and the id length was read as 8 bytes so it came out empty. Schannel's TLS 1.2 resume keeps the master secret with an empty id, and that secret has to match. Schannel's TLS 1.3 resume replaces the id and then stops resuming, so a TLS 1.3 data connection is accepted as it is on Windows. A TLS 1.2 handshake that is not a resume is still refused. A suite that is not forward-secret AEAD is still rejected after the handshake.
- Android: the control connection and every protected data connection now use one SSLEngine from the same SSLContext. Before, login used SSLSocket and upload used SSLEngine, so those two caches never shared a session id. A TLS 1.2 client such as FluentFTP on Windows 10 could list and download, and STOR was rejected. A missing close_notify is still rejected.
- Console: a process with no console keeps running until it is stopped. Before, `Console.ReadKey` threw and the server shut down, so a test host or `wsl.exe` without a terminal could not keep it up.
- Library: the control connection and its data connections now share one SslStreamCertificateContext. A new context per handshake keeps a separate session cache, so a TLS 1.2 data connection can fail to resume the login session.
- Library: NUGet package version changes were incorrect.

# 2026.11.03

## Changes
- Console, Windows, Avalonia: NLog 6.2.2, Avalonia 12.1.4, and MessageBox.Avalonia 12.1.0. The third-party notices list those versions.
- Android: Compose BOM 2026.09.00, Kotlin 2.4.21, Android Gradle Plugin 9.5.0, and the libraries listed in the third-party notices.
- Console: localized.
- Windows, Avalonia, Android: the server log section starts collapsed. While it is collapsed the screen is not updated and only the last two lines are kept in memory. While it is open the screen shows the last 100 lines. Windows and Avalonia still write every line to the log file.

## Bug Fixes
- Android: Fix lost access to chosen paths.
- Library: an upload that closes TCP on a TLS record boundary without `close_notify` is rejected, and the partial file is removed. Before, that close looked like a normal end, the server answered `226 Transfer complete`, and the short file was kept.
- Android: the same truncated upload is rejected, and the partial file is removed. Before, Conscrypt reported that TCP close as the end of the file and the server answered `226 Transfer complete`.

# 2026.10.08

## New Features
- Library, Android: the default listen address accepts IPv4 and IPv6 at the same time. IPv6 clients use EPSV; PASV stays available for IPv4. The self-signed certificate includes the machine's stable IPv6 addresses, and the Android connection card lists them.

## Bug Fixes
- Android: a protected data connection no longer disables TLS session creation. BoringSSL rejects that handshake with `SESSION_MAY_NOT_BE_CREATED` when the client does not resume a ticket, so directory listings failed after login. TLS 1.2 still requires the control connection's session id. TLS 1.3 keeps the same-address check.
- Windows, Avalonia, Android: the connection instructions list IPv6 addresses when the server is listening for IPv6, including a link-local address without its zone id.
- Windows, Avalonia, Android: the Third-party notices menu label is translated.
- Library: truncate an existing file on upload so a shorter STOR does not keep the previous contents.
- Windows, Avalonia: the GitHub update check decompresses the response encoding it receives, including an uncompressed body.

## Security Hardening
- Library, Android: a client must log in within 60 seconds of connecting. Before, commands that need no login, such as NOOP, restarted the 30-second idle timer, so a client without a password could hold every connection slot for as long as it kept sending them.
- Library, Android: a connection opened before a login lockout can no longer log in during it. Before, PASS compared the password before checking the lockout, so each connection opened in advance got one more guess, and a correct one logged in. An address could make about 5 + (max connections − 1) guesses per minute instead of 5.
- Library: the active connection count is updated atomically. Before, connects and disconnects on different threads could lose updates, and the count could drift until the server refused every connection or went over the limit.
- Library, Android: failed logins are forgotten 60 seconds after the last one, and stale entries are removed from the login throttle. Before, an address that failed fewer than 5 times kept its entry, and its count, until the server stopped.
- Library: on Windows the self-signed certificate key is no longer written to a permanent key container. Before, every server start left a copy of the private key under %AppData%\Microsoft\Crypto\Keys, and every new certificate left one under %ProgramData%\Microsoft\Crypto\RSA\MachineKeys. The key is now held in a temporary container that is removed when the server stops.
- Android: the control connection is closed when the TLS handshake after AUTH TLS fails, as the .NET server already does. Before, the session went on in cleartext.
- Library, Android: control characters such as ESC and BEL in client text are replaced with `?` in replies and in the log. A client can no longer put terminal escape sequences into a log viewed in a terminal.
- Library, Android: a resumed data connection must now present the control connection's own TLS session id wherever the platform exposes a stable one — TLS 1.2 everywhere and TLS 1.3 on OpenSSL (Linux). A client on the same address that resumes a different session, for example its own, is refused there. Windows and Android keep accepting any resumed TLS 1.3 session: Schannel and Conscrypt report a fresh session id for a resumed TLS 1.3 connection, so no per-session value survives to compare (verified on Windows 11 with .NET 10). The peer-address check still applies on every platform. Android also no longer accepts two sessions that merely share a creation timestamp; millisecond equality is not proof of the same session.
- Library: path containment now respects the platform's case sensitivity. On Linux a symlink inside the share whose target matches the share path only by letter case (for example /srv/FTP when the share is /srv/ftp) was treated as inside the share; it is refused now. Windows keeps case-insensitive comparison.
- Library, Android: data connections are now bounded in time. A transfer command fails when no data connection arrives within 30 seconds, the TLS handshake on the data connection must complete within 30 seconds, and a transfer that moves no bytes for 60 seconds is aborted. An authenticated account can no longer hold every connection slot by opening transfers it never uses. The TLS handshake on the control connection is bounded by 30 seconds too.
- Android, Windows, Avalonia: mask the account password and the certificate password until the user chooses Show. On Android, the recent-apps thumbnail no longer captures the screen. The connection card, Copy, and Share still include the password, because that text is the setup guide.
- Library: allow only forward-secret AEAD cipher suites with TLS 1.2 and TLS 1.3. RC4, 3DES, CBC, and RSA key transport are refused. On Linux and macOS the server offers only those suites. On Windows and Android the operating system still chooses the suite, and the server closes the connection when the result is not one of those suites.
- Library: the generated certificate includes the machine's current IPv4 addresses, and it is replaced when one of those addresses is missing. The fingerprint changes when that happens. The server listens on IPv4, so IPv6 addresses are not added.
- Android: once the keystore key exists, a settings password that is not encrypted is refused and the file is left unchanged. A password saved by an older version is still read on the first start, before that key exists, and is encrypted then.
- Avalonia Android: same rule for settings passwords. Windows and Linux still accept a plaintext password.
- Library, Android: a protected data connection must resume the control connection's TLS session. A new handshake from another process on the same address is refused. The source address must still match.
- Android: the generated certificate includes the phone's current IPv4 addresses, and it is replaced when one of those addresses is missing. The fingerprint on the connection card changes when that happens.
- Library, Android: refuse to delete or move the shared folder. `RMD /` no longer removes the folder an account is rooted at. On Android, uploading a file onto a directory name no longer deletes that directory.
- Android: on the control and data connections, allow only forward-secret AEAD cipher suites with TLS 1.2 and TLS 1.3. RC4, 3DES, CBC, and RSA key transport are disabled.
- Android: close a control connection that sends nothing for 30 seconds before login, or sits idle for 5 minutes after login, and refuse a command line longer than 8192 characters. Simultaneous connections are capped at 100. An unauthenticated client can no longer hold every slot indefinitely or grow one command without a bound.
- Library, Android: stopping the server closes every open control and data connection. A transfer that has already started no longer keeps reading or writing the shared folder after Stop.
- Library: close a control connection that sends nothing for 30 seconds before login, or sits idle for 5 minutes after login, and refuse a command line longer than 8192 characters. Simultaneous connections are capped at 100. An unauthenticated client can no longer hold every slot indefinitely or grow one command without a bound.
- Android: the running server reads accounts from saved settings instead of the service start intent. Passwords are no longer visible in the activity manager, and a restarted service keeps the saved port and accounts.
- Android: store the generated certificate password with the Android Keystore key. An existing `Self-Signed.pfx` that still uses the password `test` is rewritten on the next start, and the certificate stays the same. A copied certificate file no longer opens with `test`.
- Avalonia Android: encrypt FTP passwords and the certificate password in `settings.json` with an Android Keystore key, using the same rules as the Kotlin app. A copied settings file cannot be read on another device, and an edited file is rejected. Passwords saved by an older version are encrypted the next time the app starts. If decryption fails, later saves do not replace the file.
- Library: on Android, store the auto-generated certificate password with that Keystore key. An existing `Self-Signed.pfx` that still uses the password `test` is rewritten on the next start, and the certificate stays the same.
- Android: encrypt FTP passwords and the certificate password in `settings.json` with an Android Keystore key. A copied settings file cannot be read on another device, and an edited file is rejected. Passwords saved by an older version are encrypted the next time the app starts. If decryption fails, the existing file is left in place.
- Android: release builds allow no cleartext HTTP and trust only system certificate authorities. A user-installed CA cannot read the app's own connections, and the unused emulator exception for `10.0.2.2` stays in debug builds only.
- Android: exclude app-private files from cloud backup and phone-to-phone transfer. `settings.json` and the server certificate are not copied to the user's Google account or onto another device. `allowBackup="false"` was already set; Android 12 and later also need these extraction rules, because device transfer can still run when that flag is off.
- Avalonia Android: turn backup and cleartext traffic off, and apply the same network and extraction rules. The manifest previously left backup at the platform default (on), and its network security config was not packaged, so a user-installed CA and Auto Backup could both reach app data.
- Library, Android: reject Windows reserved device names that include an extension, such as `con.txt`. On Windows, open share paths with the `\\?\` prefix so those names are files, not devices.
- Android: allow only TLS 1.2 and TLS 1.3 on the control and data connections.
- Library, Android: after 5 failed logins from one address, pause one second on each failure and refuse that address for 60 seconds. A successful login clears the count.
- Library: on Windows and Linux, store the auto-generated certificate password with an OS key. An existing `Self-Signed.pfx` that still uses the password `test` is rewritten on the next start. macOS keeps `test`.
- Library, Android: send a fixed error line to the FTP client. The exception, including the real path, stays in the log.
- Android: reject a `..` segment in the storage-picker folder walk instead of moving to the parent document.
- Library: reject a symlink or junction inside the share when its target is outside the user folder. Those links are also omitted from directory listings. A link that stays inside the share is still listed and can be opened.
- Console app does not allow to save account passwords in plaintext.
- Some tests were added to address security-critical code.

## New Features
- Support for Linux (not Ubuntu only)

## Changes
- Console, Windows, Avalonia: NLog 6.2.1 and Avalonia 12.1.3. The third-party notices list those versions.

# 2026.09.36

## Changes
- Android: Rebuild the release APK so F-Droid can match classes.dex and resources.arsc.

# 2026.09.35

## Changes
- Android: Another attempt to fix F-Droid build.

# 2026.09.33

## Changes
- Android: build the release APK with JDK 21.0.12.1 and the committed string resources so F-Droid can reproduce it.

## Bug Fixes
- Windows: follow Settings → Accessibility → Text size, and refresh fonts when the window moves to a display with a different scale.

# 2026.09.29

## Security
- Windows, Linux: encrypt FTPS account passwords and the certificate password in `settings.json` (DPAPI current-user on Windows, machine-bound AES on Linux). Passwords saved by an older version are encrypted the next time the app starts.

# 2026.09.26

## Changes
- Documents.

# 2026.09.21

## Changes
- Android: disable ART baseline profiles so F-Droid can reproduce the GitHub APK.
- Fixup ASO complaints.

# 2026.09.20

## Security
- Library, Android: require `AUTH TLS` before `USER`/`PASS` (and `PBSZ`/`PROT`) whenever a certificate is loaded, so a plain-FTP client cannot send the password on a clear control channel. Reported by [gitubpatrice](https://gitlab.com/gitubpatrice).
- Library, Android: reject a PASV data connection whose peer IP does not match the control connection, and bind the passive listener to that interface. Reported by [gitubpatrice](https://gitlab.com/gitubpatrice).

## Changes
- UI: Embed localized CC0 license text in Windows, Avalonia, and Android apps (no outbound license link).
- Android (China edition): require license agreement before use, allow withdrawal, and append China-market terms (developer identity, PRC law, no paid services, uninstall).
- Android: remove leftover in-app update strings from APK resources.
- UI: do not prefill `userN` / `passwordN` when adding an account.
- Windows Store (MSIX): do not check GitHub for updates; the Store delivers updates for that install.
- UI: Update texts for Windows Store package.

# 2026.09.14

## Changes
- UI: Add privacy documents to desktop apps.
- UI: Preparation for Microsoft Store.

# 2026.09.12

## Changes
- UI: Improve user experience.
- Update some libraries.

# 2026.09.06

## Changes
- Android: privacy policy names the app **FTPS Server** and the developer **Siarhei Kuchuk**.
- Android: launcher and in-app titles use **FTPS Server** in every language.

# 2026.09.04

## Changes
- Android: target API 36 (Google Play requirement).

# 2026.09.03

## Changes
- Android: removed in-app update checks and website / license links (store listing rules).
- Android: in-app Privacy policy (embedded, no links) (store listing rules).

# 2026.08.36

## Changes
- Android: Preparation for F-Droid, Google Store.
- UI: Possibility to share connection details over chat.

## Bug Fixes
- Android: Application was spawning other instances.

# 2026.08.31

## New Features
- Windows: Win-get support for all application languages (app is still under review process, so delivery will be skipped).

## Changes
- Android: the shipped app is now native Kotlin (`sources/android`) instead of Avalonia/.NET, so FOSS stores can build from source and stay under the 30 MB APK cap.
- Android: GitHub/RuStore APK uses the same package id and signing key as before, so it can update an existing install.
- Android: align `ApplicationId` with the RuStore package `com.siarheikuchuk.ftpsserver`.

# 2026.08.27

## Bug Fixes
- Android: build is unsighed.

# 2026.08.26

## New Features
- Library: MLSD and MLST listings (RFC 3659) include a full UTC timestamp (`yyyyMMddHHmmss`: year, time, and seconds).

## Changes
- UI: During work, sleep is prevented.
- Update libraries

## Bug Fixes
- Library: LIST dates for older than current year did not include year (!).
- Windows: system hidden folders from now on are excluded from returning by library to handle case when user shared entire hard drive.

# 2026.07.18

## Changes
- UI: Update some libraries.
- UI, console: Better handling of self-signed certificates.

# 2026.06.12

## Changes
- Android app is self-signed. Previously it was preventing installation of it to Android.
- Naming of build artefacts was improved.

## Bug Fixes
- Android: prevent sleep during server running.

# 2026.05.31

## New Features
- Android app.

## Changes
- UI: Update some libraries.

# 2026.05.19

## New Features
- UI: add more languages.

## Changes
- UI: Update some libraries.

# 2026.04.20

## Bug Fixes
- Library: On non-english locales dates were recorded encorrectly in List command, so users might see empty folders.
- Fix application crash on F12 press.
- Ubuntu: for specified certificate UI was not refreshing checkbox.

## New Features
- Library: Possibility to implement own file system.
- UI: Add some languages.
- UI: add github actions for publishing

## Changes
- Library: code simplification.
- Upgrade Avalonia to V12.
- Library will fail on attempt of unencrypted transfer.

# 2025.01.11

## New Features
- Localized to Russian, Spanish (Español), Chinese Simplified (简体中文), German (Deutsch), Japanese (日本語), Portuguese Brazilian (Português do Brasil), Korean (한국어) languages.

# 2025.12.26

## New Features

- Linux: Add UI application.

# 2025.12.25

## New Features

- Library, Console App: add Ubuntu support (and installation script).
- Windows App: add NLogs.
- Windows App: check for updates, possibility to get them.
- Console App: add interactive configuration with possibility
to save configuration into file so user might execute console
and then manually input configuration and have it saved for future use.
To run in interactive mode, simply launch console application without arguments.

## Changes

- Windows App: default directory is desktop.
- Console App: default directory is desktop.

# 2025.12.21

Initial version of FTPS Server UI for Windows on WPF platform.

# 2025.12.2

## New Features
- Library: Add compatibility with FluentFtp

# 2025.11.22

## New Features
- Library: First release to windows.
