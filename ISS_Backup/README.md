<div align="center">

# 🌵 CACTUS_GAME_ISS

### A simple, one-way backup monitor for Windows

Watch a folder. Back up completed changes. Keep your copies in a destination you choose.

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-6B4FBB)

</div>

---

## ✨ What it does

CACTUS_GAME_ISS monitors a source folder and copies **new or changed, completed files** to a destination folder. It is designed for straightforward, user-controlled backups on Windows.

| Behavior | What to expect |
| --- | --- |
| Start or resume monitoring | Existing completed files become a baseline and are not copied automatically. |
| New or changed files | Copied while preserving their relative folder structure. |
| Source file deleted | The existing backup is kept; deletions are never mirrored. |
| File still downloading or being written | Temporary files are deferred until stable. |
| Destination already has that name | Choose whether to keep both, skip, or replace only when the source is newer. |

> **Heads up:** This is a one-way backup utility, not a two-way sync tool. Check the selected source and destination before starting a backup.

## 🔐 First unlock

The dashboard is behind the Cactus Runner screen. Select the small cactus in the bottom-left corner, then enter the initial player code:

<div align="center">

### `1245`

</div>

The code is stored as a salted PBKDF2 hash. Hiding the window locks the dashboard again. This is an app unlock screen; it does not protect your Windows account or encrypt backed-up files.

## 🚀 Quick start

1. Install and open **CACTUS_GAME_ISS**.
2. Select the cactus and enter **`1245`**.
3. Choose a **source folder** to monitor and a separate **destination folder** for copies.
4. Pick a conflict policy. **Keep both** preserves the existing destination file and gives the new copy a numbered name.
5. Select **Save settings**, then **Start monitoring**.
6. New files and changes will be picked up by the watcher and periodic scans. Use **Run backup now** for an immediate scan while monitoring is active.

Files already present when monitoring starts are intentionally skipped. To include an existing collection, create or change those files after starting, or choose another backup approach that explicitly copies existing contents.

## 🧭 Dashboard at a glance

- **Start / Pause monitoring** — control background monitoring.
- **Run backup now** — scan immediately while monitoring is running.
- **Recent activity** — view copy operations and errors.
- **Open destination** — open the selected backup folder in File Explorer.
- **Copy diagnostics** — copy a privacy-reduced troubleshooting summary; it excludes paths and file names.
- **Auto-lock** — return to the lock screen after inactivity while backup work continues.
- **Auto-stop and exit** — stop monitoring and close the app after the chosen idle time.

Closing the window hides the app in the Windows notification area. Monitoring continues until you pause it or choose **Exit** from the dashboard or tray menu.

## 🛡️ Safety and privacy

- Runs as the signed-in Windows user; automatic startup is optional and per-user.
- No network services or telemetry are used.
- Source and destination must be separate, non-overlapping folders.
- Destination paths are checked before writes; copies use temporary files before being finalized.
- Source deletions do not remove destination files.
- Settings, logs, and the local file index are stored under `%LOCALAPPDATA%\CACTUS_GAME_ISS`.
- Uninstalling removes the application, not your destination backups or local settings.

## 🧱 Project layout

```text
CACTUS_GAME_ISS.slnx
├── src/
│   ├── DownloadBackup.Core/       Backup, monitoring, validation, settings, and logging
│   └── DownloadBackup.App/        WPF interface, tray behavior, and app startup
├── tests/DownloadBackup.Tests/    Unit and temporary-directory integration tests
├── installer/                     WiX installer definition and build script
└── artifacts/                     Published app and built MSI packages
```

The application targets **.NET 8 for Windows** and uses WPF. Runtime dependencies are supplied by .NET; the project has no third-party runtime packages.

## 🧑‍💻 Build from source

In PowerShell at the repository root:

```powershell
dotnet restore CACTUS_GAME_ISS.slnx
dotnet build CACTUS_GAME_ISS.slnx --configuration Release --no-restore
```

To launch the app:

```powershell
dotnet run --project src/DownloadBackup.App/DownloadBackup.App.csproj
```

The repository includes tests for path validation, conflict naming, incomplete-file filtering, index comparison, nested copies, unavailable destinations, and deletion retention. Run them with:

```powershell
dotnet run --project tests/DownloadBackup.Tests/DownloadBackup.Tests.csproj --configuration Release
```

## 📦 Build the installer

The project pins WiX Toolset 5.0.2 as a local .NET tool. Build the per-user MSI with:

```powershell
powershell -ExecutionPolicy Bypass -File installer/build-installer.ps1
```

The installer is written to `artifacts/installer/CACTUS_GAME_ISS.msi` and bundles the Windows Desktop runtime for offline installation.

## ⚙️ Defaults and limits

- Default scan interval: **60 seconds**; supported range: **10–86,400 seconds**.
- Temporary download extensions such as `.crdownload`, `.part`, `.partial`, `.tmp`, and `.download` are deferred.
- A rename is treated as a new path, so the previous backup remains.
- Files that stay locked or inaccessible are logged and retried during later scans.
- Use a normally mounted local or external destination drive. Reconnect an unavailable drive so later scans can retry.

---

<div align="center">

**Back up deliberately. Keep your files under your control.**

</div>
