# CLAUDE.md - YouTube Downloader Project Guide

## Project Overview

**YouTube Downloader** is a Windows, Linux, and macOS desktop application built with .NET 10 and Avalonia UI that enables users to download videos and audio from YouTube, including from multiple links in a single run. The application automatically manages its dependencies (yt-dlp, FFmpeg, and Deno runtime) and provides a user-friendly Polish and English interface for selecting download quality and format.

### Key Information
- **Technology Stack**: .NET 10, C# 13, Avalonia UI 12.2.1
- **Target Platform**: Windows, Linux, and macOS (x64/ARM64), `net10.0`. Built and published for all three OSes, and CI-smoke-tested on `ubuntu-latest` and `macos-latest` in addition to `windows-latest` - see [Development Workflows](#development-workflows). macOS binaries are unsigned (no Apple Developer account) - users see a one-time Gatekeeper warning on first launch, see [External Dependencies](#external-dependencies)
- **License**: Apache License 2.0
- **Primary Language**: C# with Polish and English UI text (see `Strings.cs`)
- **Architecture**: Avalonia UI application (XAML + code-behind, no MVVM) with external dependency management

## Repository Structure

```
YouTube-Downloader/
├── Program.cs                   # Application entry point (Avalonia AppBuilder, STAThread)
├── App.axaml                    # Application-level XAML (registers FluentTheme)
├── App.axaml.cs                 # Startup logic - creates and shows MainWindow
├── MainWindow.axaml             # Main window UI layout (XAML)
├── MainWindow.axaml.cs          # Main window logic - dependency management, download
│                                 # orchestration, URL handling, update mechanism (all business logic)
├── AboutWindow.axaml            # "About" dialog UI layout (XAML)
├── AboutWindow.axaml.cs         # "About" dialog logic - repo/author links
├── MessageDialog.axaml          # Reusable message/confirmation dialog UI layout (XAML)
├── MessageDialog.axaml.cs       # Reusable message/confirmation dialog logic
│                                 # (replaces WinForms MessageBox)
├── ThemeSettings.cs             # Loads/saves the Light/Dark/System theme choice (theme.txt)
├── AppPaths.cs                  # App folder vs per-user data folder, winget detection, legacy-file cleanup,
│                                 # MakeExecutable() and safe-delete helpers (no Avalonia)
├── AppUpdater.cs                # App self-update from GitHub Releases (no UI, no Avalonia)
├── GitHubApi.cs                 # GitHub REST API GETs; optional YTD_GITHUB_TOKEN auth (CI)
├── Strings.cs                   # Every UI text, Polish + English instances (required members)
├── LanguageSettings.cs          # Resolves/loads/saves the UI language (language.txt, data folder)
├── YtDlpArguments.cs            # yt-dlp format args from quality values (not display text)
├── ProcessRunner.cs             # Runs a tool with stdout/stderr drained while it runs (no Avalonia)
├── Assets/
│   └── app-logo.png             # Application icon, 64 px (rendered from icon.svg), shown in
│                                 # About and message dialogs
├── YouTubeDownloader.csproj     # .NET 10 project configuration (Avalonia packages)
├── app.ico                      # Application/window icon, 256/64/48/32/16 px (rendered from icon.svg)
├── icon.svg                     # Square application icon: the snap icon and the source of
│                                 # app.ico and Assets/app-logo.png
├── logo.svg                     # Wide logo banner with text, shown at the top of README.md (not an icon)
├── build.bat                    # Wraps `dotnet publish` for win-x64/win-arm64 (Windows)
├── build.sh                     # Wraps `dotnet publish` for linux-x64/linux-arm64/osx-x64/osx-arm64;
│                                 # appimage-x64/appimage-arm64 also pack the AppImage (Linux only)
├── appimage/                    # Linux AppImage (package.sh needs a Linux host)
│   ├── package.sh               # single-file binary -> YouTubeDownloader-<rid>.AppImage
│   ├── smoke-test.sh            # starts it through FUSE, waits for the tools, runs UnixSwapScript
│   └── youtube-downloader.desktop  # menu entry inside the AppImage
├── macos/                       # macOS installer (CI only - needs macOS tools)
│   ├── package.sh               # publish folder -> YouTube Downloader.app, -app.zip, .dmg
│   ├── smoke-test.sh            # installs from the .dmg, starts it, tests the bundle swap script
│   ├── Info.plist               # bundle Info.plist (package.sh sets the version keys)
│   ├── AppIcon.iconset/         # icon PNGs 16-1024 px rendered from icon.svg; package.sh runs iconutil
│   ├── dmg-settings.py          # dmgbuild layout: app, arrow, Applications link
│   └── {en,pl}.lproj/InfoPlist.strings  # Downloads-folder permission text
├── snap/
│   ├── snapcraft.yaml           # Snap Store package yt-downloader-bp (core24, strict, gnome extension)
│   └── gui/
│       └── yt-downloader-bp.desktop  # Menu entry inside the snap
├── winget/                      # winget package bauerpawel.YouTubeDownloader (microsoft/winget-pkgs)
│   ├── New-WingetManifests.ps1  # release tag -> filled manifests in winget-pkgs layout (pwsh 7)
│   └── templates/               # version, installer (portable), en-US and pl-PL locale manifests
├── README.md                    # Project documentation
├── LICENSE                      # Apache 2.0 license
└── CLAUDE.md                    # This file - AI assistant guide
```

### Runtime Structure (Created at Runtime)

The app keeps two locations apart (`AppPaths.cs`):

- **App folder** (`AppPaths.AppDirectory`, where the executable lives) holds only the app itself and `downloads/`. Self-update replaces files here and nothing else. Inside a snap the app folder (`$SNAP`) is read-only, so `AppPaths.DownloadsDirectory` points to the user's Downloads folder instead: the `XDG_DOWNLOAD_DIR` from `$SNAP_REAL_HOME/.config/user-dirs.dirs` (e.g. `~/Pobrane`), falling back to `~/Downloads`, plus `YouTube Downloader`. Without `SNAP_REAL_HOME` (old snapd) the base is `$SNAP_USER_COMMON`, never the snap's versioned `$HOME`, which snapd copies on every refresh. A macOS `.app` bundle (installed from the `.dmg`; `AppPaths.AppBundlePath`, detected from an app folder `<name>.app/Contents/MacOS`) must not be written into either - writing breaks its signature seal and self-update replaces it whole - so downloads go to `~/Downloads/YouTube Downloader` there. macOS asks once for Downloads-folder access (text from `macos/*.lproj/InfoPlist.strings`); the ad-hoc signature changes with every build, so it may ask again after an update. An AppImage runs from a read-only mount (`$APPDIR`, `/tmp/.mount_*`). `AppPaths.AppImagePath` is `$APPIMAGE` only when the exe runs from under `$APPDIR` (`AppPaths.FindAppImage()`): another AppImage's terminal (Cursor, Obsidian) leaks both variables into everything started from it, as with `SNAP`. Downloads then go to the XDG Downloads folder plus `YouTube Downloader`, read from `~/.config/user-dirs.dirs` in the real home. The data folder is the plain Linux one, shared with the plain binary. A winget install (`AppPaths.IsWinget`, see **winget** under Development Workflows) runs from the folder winget copied the exe into - hidden (`%LOCALAPPDATA%\Microsoft\WinGet\Packages\bauerpawel.YouTubeDownloader_<source>`) and deleted by `winget uninstall --purge` - so downloads go to the Windows Downloads known folder (`SHGetKnownFolderPath(FOLDERID_Downloads)`, follows a Downloads folder moved to another drive) plus `YouTube Downloader`.
- **Data folder** (`AppPaths.DataDirectory`) holds everything the app downloads or writes: `%LOCALAPPDATA%\YouTubeDownloader` (Windows), `~/.local/share/YouTubeDownloader` (Linux, honours `XDG_DATA_HOME`), `~/Library/Application Support/YouTubeDownloader` (macOS), `$SNAP_USER_COMMON` inside a snap. Falls back to the app folder if the per-user location is unavailable. The lookup uses `SpecialFolderOption.DoNotVerify`: without it .NET returns `""` when `~/.local/share` (or `XDG_DATA_HOME`) does not exist yet, and the app fell back to its own folder - a read-only mount in an AppImage, where no tool could be installed (found by the AppImage smoke test's fresh `XDG_DATA_HOME`).

On Windows:
```
Application Directory/
├── YouTubeDownloader.exe       # The app (any file name - often the release asset name)
├── node.exe                    # Optional, user-supplied; also looked up in the data folder first
└── downloads/                  # Default download location
    └── (downloaded videos)

Data Directory/
├── yt-dlp.exe                  # YouTube downloader CLI tool
├── deno.exe                    # Deno runtime (auto-downloaded if not in PATH)
├── deno_version.txt            # Tracks installed Deno version for update checks
├── node.exe                    # Optional, user-supplied alternative runtime
├── ffmpeg_bin/                 # FFmpeg binaries directory
│   ├── ffmpeg.exe
│   ├── ffprobe.exe
│   ├── ffplay.exe
│   └── *.dll                   # FFmpeg shared libraries (win64-gpl-shared build)
├── ffmpeg_version.txt          # Tracks current FFmpeg version
├── theme.txt                   # Light/Dark/Default theme choice
└── language.txt                # UI language: pl or en
```

**Migration from older versions:** versions before 2.0.280926 kept the tools next to the exe. `AppPaths.CleanupLegacyFiles()` (called at the end of `CheckAndDownloadComponents()` once working copies exist in the data folder) deletes exactly `yt-dlp(.exe)`, `deno(.exe)`, `deno_version.txt`, `theme.txt`, `ffmpeg_bin/`, `ffmpeg_temp/` and finally the marker `ffmpeg_version.txt` - but only when that marker exists (proof the folder was managed by an old version; the app folder may be the user's Downloads folder). `node`, `downloads/` and the old temp archives are never touched.

On Linux, the data-folder layout is identical but every binary lacks the `.exe` extension (`yt-dlp`, `deno`, `node`), and `ffmpeg_bin/` holds `ffmpeg`/`ffprobe`/`ffplay` - no `*.so` companions, because the Linux download is the **static** FFmpeg build rather than `-shared` (see Dependency Management below for why). All downloaded/extracted binaries are marked executable via `MakeExecutable()` - strictly required for the raw HTTP download (yt-dlp has no archive to carry a Unix mode), and applied defensively after `tar`/`ZipFile` extraction too, since archive-recorded permissions can't always be relied on.

On macOS, the data-folder layout is structurally different for FFmpeg specifically: the macOS FFmpeg source (`eugeneware/ffmpeg-static`) publishes two loose, already-executable binaries (`ffmpeg`, `ffprobe`) rather than an archive containing a `bin/` folder, so `ffmpeg_bin/` on macOS never holds anything beyond those two files - there is no `ffplay`, since `eugeneware/ffmpeg-static` doesn't publish one. yt-dlp on macOS, by contrast, is a single `universal2` binary (`yt-dlp_macos`) covering both x64 and ARM64 - unlike Deno and FFmpeg, there is no separate per-architecture asset to pick between.

## Codebase Architecture

### Application Structure
The application is split across a small number of Avalonia UI files, rather than the single-file WinForms design used previously:
- **Program.cs**: Entry point. Configures and starts the Avalonia `AppBuilder` under `[STAThread]`.
- **App.axaml / App.axaml.cs**: Application-level XAML (registers `FluentTheme`) and startup logic that creates `MainWindow` via `IClassicDesktopStyleApplicationLifetime`.
- **MainWindow.axaml / MainWindow.axaml.cs**: The main window - UI layout in XAML, with essentially all business logic in the code-behind: dependency management, download orchestration, URL handling/validation, progress parsing, and the component-update mechanism.
- **AboutWindow.axaml / AboutWindow.axaml.cs**: The "About" dialog - app name/version/license and clickable repo/author links.
- **MessageDialog.axaml / MessageDialog.axaml.cs**: A reusable message-box/confirmation dialog, replacing WinForms' `MessageBox.Show()`.

### Key Components

#### 1. UI Components (`MainWindow.axaml`)
Named elements (`Name`) become strongly-typed, non-nullable code-behind fields automatically - see Key Conventions:
- `TxtUrl`: TextBox for the first/primary YouTube URL
- `BtnAddUrl` / `ExtraUrlRowsPanel`: adds dynamic extra URL rows for multi-URL downloads
- `CbContentType`: ComboBox for Video+Audio or Audio-only selection
- `CbQuality`: ComboBox for quality selection (Best, 4K, 1080p, 720p, 480p, 360p, 240p)
- `CbFormat`: ComboBox for format selection (mp4, webm, mkv)
- `BtnDownload`: triggers the download
- `ProgressBarDownload`: ProgressBar for download progress
- `LblStatus`: TextBlock for status messages and real-time progress
- `MiAktualizujKomponenty` / `MiInformacje`: menu items for "Aktualizuj komponenty" (Update Components) / "Informacje" (About)
- `MiSprawdzAktualizacje`: menu item "Sprawdź aktualizacje aplikacji" (Check for app updates), next to "Aktualizuj komponenty"
- `MiLanguage` -> `MiLangPolish` / `MiLangEnglish`: View -> Language radio items ("Polski", "English" - always in their own language)
- `LblUrl`, `LblContentType`, `LblQuality`, `LblFormat`: labels whose text is set from `Strings` in `ApplyTexts()`

#### 2. Multi-URL Handling (`MainWindow.axaml.cs`)
**BtnAddUrl_Click() / RemoveUrlRow()**
- Dynamically add/remove extra URL rows (TextBox + remove Button) inside `ExtraUrlRowsPanel`, tracked in the `extraUrlBoxes` / `removeUrlButtons` lists

**GetAllUrls()**
- Collects and trims the primary URL plus every extra row, filtering out blanks

**SetUrlRowsEnabled()**
- Enables/disables all URL inputs and the add button while a download is running

#### 3. Dependency Management (`MainWindow.axaml.cs`)

All three dependency downloaders are OS-conditional (checked via `OperatingSystem.IsWindows()` and, on non-Windows, `RuntimeInformation.ProcessArchitecture` to distinguish x64 vs ARM64). Windows behavior is unchanged from the original WinForms/single-OS app; Linux (x64 + ARM64) and macOS (x64 + ARM64) are parallel code paths added alongside it, not a replacement.

**CheckAndDownloadComponents()**
- Checks Deno/Node.js, yt-dlp, FFmpeg and ffprobe by running their version commands
- Repairs missing or unusable tools and enables downloading only after every required check passes
- All operations are async and report progress via `UpdateStatus()`

**GetRuntimePathAsync() / CheckAndUpdateDeno()'s external runtime check**
- `FindSystemDeno()` shells out to `where deno` (Windows) / `which deno` (Linux/macOS) and returns the first hit that **exists and lies outside the app folder** (`AppPaths.PickFirstPathOutside()`): `where` searches the current directory first, which for a double-clicked app is the app folder - an old `deno.exe` left there by a pre-2.0.280926 version must not count as system-wide. A GUI app also receives `where` output in the OEM code page decoded as ANSI, so a non-ASCII path (`C:\Users\Michał\Downloads`) comes back mangled and would no longer match the app folder - the `File.Exists` check drops such lines. `where` also prints every match on its own line, so the raw output is never used as a path
- `GetRuntimePathAsync()` checks the data-folder Deno, Node (data folder first, then app folder), and system Deno in that order, returning the first usable runtime. A successful version command is required; file existence alone is insufficient
- `YtDlpArguments.JsRuntime()` always passes that runtime **with its path** (`--js-runtimes "deno:<path>"` / `"node:<path>"`): outside Windows yt-dlp looks for `deno`/`node` only on `PATH` (on Windows also next to `yt-dlp.exe`), and the data folder is not on `PATH`. Without the path yt-dlp reported `JS runtimes: none` on Linux, macOS and in the snap (versions 2.0.280926-2.0.300926 build 28)
- `CheckAndUpdateDeno()` skips the managed Deno update only when its binary is absent and another runtime passes its version check

**GetDenoAssetName() / DownloadDeno() / GetLatestDenoInfo()**
- Queries the GitHub API for the latest Deno release, picks the matching asset by name via `GetDenoAssetName()`:
  - Windows: `deno-x86_64-pc-windows-msvc.zip`
  - Linux x64: `deno-x86_64-unknown-linux-gnu.zip`; Linux ARM64: `deno-aarch64-unknown-linux-gnu.zip` (pattern: `deno-*-unknown-linux-gnu.zip`)
  - macOS x64: `deno-x86_64-apple-darwin.zip`; macOS ARM64: `deno-aarch64-apple-darwin.zip` (pattern: `deno-*-apple-darwin.zip`)
- Extracts the entry named `deno.exe` (Windows) or `deno` (Linux and macOS - verified the internal zip entry name is `deno` on macOS too, so no extraction-logic difference is needed) from the zip via `ZipFile` (Deno's release asset is always a zip on every OS, so this path doesn't need the `tar` handling FFmpeg needs)
- Calls `MakeExecutable(denoPath)` after extraction (no-op on Windows)
- Writes the installed version to `deno_version.txt` so `CheckAndUpdateDeno()` can detect updates later
- Handles errors gracefully via `MessageDialog`, with fallback instructions

**GetYtDlpAssetName() / DownloadYtDlp()**
- Downloads the latest yt-dlp release asset chosen by `GetYtDlpAssetName()` (direct file download, no unpacking - yt-dlp publishes single binaries per OS/arch):
  - Windows: `yt-dlp.exe`
  - Linux x64: `yt-dlp_linux`; Linux ARM64: `yt-dlp_linux_aarch64`
  - macOS: `yt-dlp_macos` - a single `universal2` binary covering both x64 and ARM64, not split by architecture like the Linux/Deno assets
- Calls `MakeExecutable(ytDlpPath)` after download, since a raw HTTP download has no executable bit on Linux/macOS

**IsMatchingFFmpegAsset() / DownloadFFmpeg() / GetLatestFFmpegInfo()** - Windows and Linux only; macOS uses a separate download path (see the next bullet)
- Uses the GitHub API to find the latest FFmpeg autobuild (FFmpeg-Builds/FFmpeg-Builds, maintained by BtbN) and picks the release asset matching `IsMatchingFFmpegAsset()`:
  - The repository was `BtbN/FFmpeg-Builds` until it moved to the `FFmpeg-Builds` organization (2026-11-07, same repository id 292087234). The API answers the old name with `301`, and `HttpClient` drops the `Authorization` header when it follows a redirect, so the lookup silently became anonymous: CI smoke tests then hit the 60/hour per-IP limit despite `YTD_GITHUB_TOKEN` (`403 (rate limit exceeded)` on FFmpeg only, builds 43 and 45). Keep every API URL on the repository's current owner/name - check with `curl -sI https://api.github.com/repos/<owner>/<repo>` for a `301`
  - Windows: name contains `win64-gpl-shared` and ends with `.zip`
  - Linux x64: ends with `linux64-gpl.tar.xz`; Linux ARM64: ends with `linuxarm64-gpl.tar.xz`
- **The Linux variant is deliberately the static `gpl` build, not `gpl-shared`.** BtbN's Windows `-shared` build puts `ffmpeg.exe`/`ffprobe.exe` and their `*.dll`s together in one `bin/` folder, which Windows' DLL search order resolves automatically. BtbN's Linux `-shared` build instead splits the executables (`bin/`) from their `*.so` libraries (`lib/`), which requires setting `LD_LIBRARY_PATH` (or embedding an rpath) for the executables to find their shared libraries at runtime. The static `gpl` build sidesteps that entirely: `ffmpeg`/`ffprobe` are single self-contained binaries with everything linked in, so the same "find `bin/`, copy every file in it into `ffmpeg_bin/`" logic that already works for Windows works unmodified for Linux, with no `lib/`-copying or environment-variable step needed
- Extracts via `ExtractArchive()`: on Windows, `ZipFile.ExtractToDirectory` (unchanged); on Linux, shells out to the system `tar` command (`tar -xf <archive> -C <destination>`) since the download is a `.tar.xz`, which `System.IO.Compression.ZipFile` cannot open
- After copying each file from the extracted `bin/` into `ffmpeg_bin/`, calls `MakeExecutable()` on it
- Stores version information in `ffmpeg_version.txt` for update checks

**GetFFmpegMacAssetName() / GetLatestFFmpegInfoMac() / DownloadFFmpeg() on macOS**
- macOS FFmpeg comes from a different upstream entirely: `eugeneware/ffmpeg-static` (FFmpeg-Builds/FFmpeg-Builds does not publish macOS binaries)
- `GetFFmpegMacAssetName()` matches assets by **exact name equality**, not substring/suffix matching: `ffmpeg-darwin-x64`/`ffmpeg-darwin-arm64` and `ffprobe-darwin-x64`/`ffprobe-darwin-arm64`. Exact equality is required specifically because the real `eugeneware/ffmpeg-static` release also publishes `.gz`/`.LICENSE`/`.README` sidecar assets whose names contain the target asset name as a substring - a substring/suffix check would false-match those
- The two matched assets are raw executable binaries, not an archive. Both are downloaded into a staging folder, marked executable and verified before the complete `ffmpeg_bin/` folder is replaced
- `DownloadFFmpeg()` and `CheckAndUpdateFFmpeg()` both branch to this path via `OperatingSystem.IsMacOS()` before reaching any BtbN-specific code

**AppPaths.MakeExecutable()**
- No-op on Windows. On Linux/macOS, calls `File.SetUnixFileMode()` to set `rwxr-xr-x` (user read/write/execute, group/other read/execute) on the given path. Needed because neither a plain HTTP download nor `ZipFile`/`tar` extraction preserves (or sets) the Unix executable bit, so every downloaded yt-dlp/Deno/FFmpeg binary would otherwise be non-executable on first run
- Moved out of `MainWindow` so `AppUpdater` can use it too

**DownloadFileWithProgress()**
- Shared helper: uses `AtomicDownload` to stream to a temporary file, validate length and any published hash, and promote the complete file while reporting progress on `ProgressBarDownload`

#### 4. Download Operations (`MainWindow.axaml.cs`)
**BtnDownload_Click()**
- Main download handler, wired to `BtnDownload.Click` in the constructor
- Validates every URL (see URL Handling) and dependency availability up front
- Runs URLs serially through `DownloadBatch` and `DownloadSingleUrlAsync()`, tracking completed files
- Reports an aggregate success/failure summary via `MessageDialog` when finished
- A per-batch cancellation token reaches both readiness checks and yt-dlp. `BtnCancelDownload` cancels the active process tree and prevents the next URL from starting; cancellation gets its own status without a success/error dialog
- Download settings are locked during the batch and restored in `finally`. Completed files and yt-dlp partial files are retained. Closing the window during downloading cancels and awaits the batch before closing

**DownloadSingleUrlAsync()**
- Builds the yt-dlp command line for one URL and executes yt-dlp as an external process
- Parses real-time progress from stdout, handles errors and updates the UI

**YtDlpArguments.Build() / BuildYtDlpStartInfo()**
- Constructs yt-dlp CLI arguments based on user selections
- Audio-only mode: `-f bestaudio --extract-audio --audio-format mp3 --audio-quality 192`
- Video modes: selects video+audio with height constraints on both separate video and combined-stream fallback
- MP4 selects MP4 video and M4A audio; WebM selects WebM video/audio so H.264/AAC cannot be remuxed into WebM. MKV accepts streams from either container
- Both `--merge-output-format` and `--remux-video` ensure the chosen output container, including a single combined stream. Missing compatible formats are reported by yt-dlp; there is no automatic lossy video transcoding

**ParseDownloadProgress()**
- Parses yt-dlp output lines containing `[download]`
- Extracts: percentage, file size, download speed, ETA
- Updates the progress bar and status label in real time via regex

#### 5. URL Handling (`MainWindow.axaml.cs`)
**NormalizeUrl()**
- Adds `https://` prefix if missing
- Handles various YouTube URL formats (youtube.com, youtu.be, m.youtube.com)
- Converts 11-character video IDs to full URLs

**ValidateUrl()**
- Ensures the URL is not empty, contains a YouTube domain, and parses as a valid HTTP(S) URI
- Run for every URL row before a multi-URL download starts

#### 6. Update Mechanism (`MainWindow.axaml.cs`)
**AktualizujKomponenty_Click()**
- Menu handler for "Aktualizuj komponenty", wired to `MiAktualizujKomponenty.Click`
- Prompts for confirmation via `MessageDialog.ShowConfirmAsync()`
- Updates yt-dlp from GitHub release metadata through a verified staging file, preserving the installed binary on failure
- Delegates to `CheckAndUpdateDeno()` and `CheckAndUpdateFFmpeg()`
- Disables downloading during updates and reports success only when every update succeeds and all required tools pass their version checks

**CheckAndUpdateDeno()**
- Compares the locally recorded Deno version (`deno_version.txt`) against the latest GitHub release
- Skips the update when managed Deno is absent and an external runtime is usable
- Re-downloads Deno if the version differs or the installed executable fails its version check; binary and version marker are committed together

**CheckAndUpdateFFmpeg()**
- Compares local version with latest GitHub release
- Stages and verifies FFmpeg and ffprobe if the version differs or either installed executable is unusable. API errors leave the existing installation untouched; commit errors restore the previous directory and version marker

**CheckForAppUpdate(bool silent) / InstallAppUpdate()** (app self-update, logic in `AppUpdater.cs`)
- Runs silently at the end of `CheckAndDownloadComponents()` and loudly from `MiSprawdzAktualizacje`. Silent mode never shows errors (offline, GitHub API rate limit)
- Off inside a snap (`AppPaths.IsSnap` - the Snap Store updates it), in a winget install (`AppPaths.IsWinget` - `winget upgrade` updates it; winget's uninstall refuses a portable exe whose SHA-256 differs from the installed one, so the app must never replace it) and for local builds (no `BuildNumber` metadata). `IsSnap` is true only when the exe runs from under `$SNAP` (`AppPaths.IsRunningFromSnap()`), not merely when `SNAP` is set: a snap terminal (VS Code, ...) leaks its `SNAP*` variables into the plain Linux build started from it, which would otherwise turn self-update off and use that other snap's `SNAP_USER_COMMON` as its data folder
- Compares `AppUpdater.GetLocalBuildNumber()` with the number after the last `-` in the latest release tag (`v<Version>-<run_number>`). `<Version>` itself (`2.0.ddMMyy`) is not monotonic and is never compared. Every CI build with a higher run number counts as a new version
- Picks the asset by exact name (`AppUpdater.GetAssetName()`): `YouTubeDownloader-{win-x64,win-arm64}.exe`, `YouTubeDownloader-{linux-x64,linux-arm64}`, `YouTubeDownloader-{linux-x64,linux-arm64}.AppImage` (AppImage), `YouTubeDownloader-{osx-x64,osx-arm64}.zip` (macOS plain folder) or `YouTubeDownloader-{osx-x64,osx-arm64}-app.zip` (macOS `.app` bundle from the `.dmg`). A release still being published (asset missing) is treated as "no update yet". The plain `.zip` must stay in every release: macOS installs from before the `.dmg` know only that name. The plain Linux binary must stay in every release too: installs from before the AppImage know only that name
- If the install folder is not writable (`AppUpdater.GetInstallDirectory()`: the app folder; for the `.app` bundle the folder holding it, e.g. `/Applications` - not writable when it runs from the mounted `.dmg` or translocated by Gatekeeper; for an AppImage the folder holding the `.AppImage`, e.g. not `/opt`), offers the release page in the browser instead
- Downloads to `<target>.new` (Windows/Linux; the target is `AppUpdater.UpdateTargetPath` - the `.AppImage` file for an AppImage, else `Environment.ProcessPath`), `YouTubeDownloader-update.zip` extracted to `YouTubeDownloader-update/` in the app folder (macOS plain folder) or in the data folder (macOS `.app` - nothing goes into the bundle), verifies size (and SHA-256 when the API gives a `digest`)
- Windows/Linux (single-file): `AppUpdater.StartSwapAfterExit()` starts a shell that replaces the exe only after the app has exited, then starts it; the app itself just shuts down. Linux: `/bin/sh` waits for the app's PID (`kill -0`), then `mv -f <exe>.new <exe>` and `exec`s it. Windows: `cmd.exe` retries `move /y <exe>.new <exe>` once a second - Windows refuses to replace a running exe, so the move succeeds exactly once the app is gone - then `start`s it; after 2 minutes it starts whatever exe is there. The paths reach sh as positional parameters and cmd as environment variables read with delayed expansion (`!VAR!`), so no path is ever quoted into a script (tested with `(1)`, `%i`, `!b!`, `^`, `&`, `'` in the folder name). The sh script is a raw string literal between `BEGIN/END UnixSwapScript` lines (passed through `ReplaceLineEndings("\n")`), because `appimage/smoke-test.sh` extracts and runs that exact text against a real AppImage with the app's PID. For an AppImage it replaces the `.AppImage` file - its runtime's FUSE daemon may still hold the old one open, which Linux allows - and `exec`s the new one
- **Never replace the running single-file exe in-process.** The runtime reopens the bundle by path every time it loads an assembly for the first time (CoreCLR `PEImage::TryOpenFile` -> `Bundle::AppBundle->Path()`), so after an in-process swap the next new assembly is read from the new file at the old file's offsets and fails with `FileNotFoundException`. That is how 2.0.280926's updater (in-process `.old` swap, then relaunch) failed on Ubuntu: `Process.Start` needed `System.IO.Pipes`, which startup never loads when Deno is already in the data folder, and the relaunch died with "Could not load file or assembly 'System.IO.Pipes'". Reproduced on Windows too with a test app (a different build swapped under a running single-file exe breaks the next first-time assembly load; an identical file does not)
- macOS plain folder (not single-file): `AppUpdater.ApplyUpdate()`: every existing target -> `.old`, every new file -> target, full rollback on any failure, then relaunches `Environment.ProcessPath` and shuts down
- macOS `.app` bundle: `AppUpdater.ExtractBundleZipAsync()` extracts with `/usr/bin/ditto -x -k`, never .NET's `ZipFile`: codesign treats every file in `Contents/MacOS` as code and keeps the signatures of the non-Mach-O ones (`.dll`, `.json`) in extended attributes, which `ditto` carries through the zip (AppleDouble entries) and `ZipFile`/`unzip` drop - the extracted bundle then fails `codesign --verify` ("code object is not signed at all, In subcomponent: ...dll", first CI run of the `.dmg`). `FindExtractedBundle()` checks the zip held exactly one `.app`; `StartBundleSwapAfterExit()` runs `MacBundleSwapScript` with `/bin/sh` like the Linux swap: wait for the PID, `<bundle>` -> `<bundle>.old`, new bundle -> `<bundle>` (old one moved back if that fails), `open` the bundle. Swapping the whole bundle keeps its signature intact and the running app never loads an assembly from the new version. The script is a raw string literal between `BEGIN/END MacBundleSwapScript` lines because `macos/smoke-test.sh` extracts and runs that exact text; it is passed through `ReplaceLineEndings("
")` since a Windows checkout gives the literal CRLF. App Management (macOS 13+) protects only notarized apps, so it does not block this ad-hoc signed one
- `AppUpdater.CleanupLeftovers()` removes `<exe>.new`, `<exe>.old` (left on Windows by the older in-process updater) and the macOS update zip/folder on every start; `CleanupBundleLeftovers()` removes `<bundle>.old` and the data-folder update zip/folder
- The exe file name is never assumed
- `SetBusy(true)` disables `BtnDownload`, `MiSprawdzAktualizacje` and `MiAktualizujKomponenty` during startup tool downloads, component updates, video downloads and app installation. The app-update check runs after `SetBusy(false)` and skips itself while `isBusy` is true. Downloading also requires verified component readiness

#### 7. About & Message Dialogs
**AboutWindow** (`AboutWindow.axaml` / `.axaml.cs`)
- Modal window shown from `Informacje_Click()` (the `MiInformacje.Click` handler) via `ShowDialog(this)`
- Displays the app logo, name, version, and license, plus clickable repo/author links opened with `Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })`

**MessageDialog** (`MessageDialog.axaml` / `.axaml.cs`)
- Reusable modal that replaces WinForms `MessageBox`: `MessageDialog.ShowAsync(owner, message, title)` for info/error messages, `MessageDialog.ShowConfirmAsync(owner, message, title)` for Yes/No confirmations
- Used throughout `MainWindow.axaml.cs` for every user-facing error and confirmation

## Development Workflows

### Building the Application

```bash
# Restore dependencies and build
dotnet restore
dotnet build

# Build release version
dotnet build -c Release

# Run the application
dotnet run

# Publish single-file executable (x64)
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

# Publish single-file executable (ARM64, e.g. Windows on ARM)
dotnet publish -c Release -r win-arm64 --self-contained true -p:PublishSingleFile=true

# Or use build.bat, which wraps the above (defaults to win-x64):
build.bat win-arm64

# Publish single-file executable (Linux x64)
dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true

# Publish single-file executable (Linux ARM64)
dotnet publish -c Release -r linux-arm64 --self-contained true -p:PublishSingleFile=true

# Or use build.sh, which wraps the above (defaults to linux-x64):
./build.sh linux-arm64

# Publish single-file executable (macOS x64, Intel)
dotnet publish -c Release -r osx-x64 --self-contained true -p:PublishSingleFile=true

# Publish single-file executable (macOS ARM64, Apple Silicon)
dotnet publish -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true

# Or use build.sh, which wraps the above (defaults to linux-x64):
./build.sh osx-arm64

# Linux only: publish linux-<arch>, then pack the AppImage into publish/appimage-<arch>/
# (appimagetool and the runtime are downloaded once to ~/.cache/ytd-appimage):
./build.sh appimage-x64
./build.sh appimage-arm64

# Build all six RIDs in one run (either script, both cross-compile every RID
# from either OS): win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64
build.bat all
./build.sh all
```

CI (`.github/workflows/dotnet-desktop.yml`) builds and publishes all six RIDs - `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64` - on every push to `main`, running across `windows-latest`, `ubuntu-latest`, and `macos-latest` runners and attaching all six artifacts to the automated GitHub Release; the Linux jobs additionally run a headless launch smoke-test under `xvfb-run` (see Testing Changes below). The publish step passes `-p:BuildNumber=${{ github.run_number }}`, which the self-updater compares against release tags. Both the Linux and macOS smoke tests assert that the tools landed in the data folder (`~/.local/share/YouTubeDownloader`, `~/Library/Application Support/YouTubeDownloader`) and not next to the exe. They poll for up to 180 s (every 5 s) instead of a fixed 60 s wait, which failed whenever a tool download was slow (run 36767345431). Never run the workflow via `workflow_dispatch` from a feature branch - the publish job creates a real GitHub Release that the self-updater offers to every user. Both smoke tests set `YTD_GITHUB_TOKEN: ${{ secrets.GITHUB_TOKEN }}`: every GitHub API call in the app goes through `GitHubApi.GetStringAsync()`, which sends that token (to `api.github.com` only) when set. Anonymous calls share a 60/hour limit per runner IP; shared macOS runners exhaust it, the Deno lookup then gets `403 (rate limit exceeded)` and the headless app stops at an error dialog nobody can click (run 36451352366). Users never set the variable. `UpdateStatus()` and every `MessageDialog` also print to stdout (`[status] ...`, `[dialog] ...`), so a smoke test's `app.log` shows where startup stopped. The `macos-latest` runner is ARM64, so the `osx-x64` leg builds via cross-compilation and is smoke-tested there through Rosetta 2, which CI installs explicitly as its own step since it is not preinstalled on the runner image. After the plain-folder smoke test each macOS leg runs `macos/package.sh` (bundle `YouTube Downloader.app` with `Info.plist`, `AppIcon.icns` built by `iconutil` from `macos/AppIcon.iconset` - a hand-packed `.icns` with PNG data in the 16/32 px slots showed noise in Finder's title bar - and the `.lproj` texts, ad-hoc `codesign --deep` over the whole bundle plus `--verify --strict`, `ditto` zip, `.dmg` via `dmgbuild` pinned in a venv - it writes the window layout itself, no Finder/AppleScript) into `./dist/<rid>`, then `macos/smoke-test.sh` (mounts the `.dmg`, copies the app out, verifies signature/`Info.plist`/icon, starts it with `open` and waits up to 180 s for the tools, checks nothing was written into the bundle, extracts the `-app.zip` with `ditto -x -k` and verifies its signature, and runs `MacBundleSwapScript` verbatim for a swap and a rollback), and attaches the `.dmg`, the `-app.zip` and the plain `.zip`. Dependency downloads and runtime detection are now OS-conditional rather than Windows-only: Windows targets `yt-dlp.exe`/`deno.exe`/the `win64-gpl-shared` FFmpeg build and shells out to `where`; Linux targets the `yt-dlp_linux*`/`deno-*-unknown-linux-gnu.zip`/static-`gpl` FFmpeg assets and shells out to `which`; macOS targets `yt-dlp_macos`/`deno-*-apple-darwin.zip`/the `eugeneware/ffmpeg-static` binaries and also shells out to `which` (see Dependency Management above for the full OS split).

**Snap Store (`snap` job).** After `publish`, a two-leg job (`amd64` on `ubuntu-latest`, `arm64` on `ubuntu-24.04-arm`) packs the `YouTubeDownloader-linux-x64`/`-linux-arm64` artifacts with `snap/snapcraft.yaml` (`dump` plugin over the single-file binary, `core24`, strict confinement, `gnome` extension, plugs `home` + `network`, plus `removable-media` that the user connects by hand for a Downloads folder on another drive; version `<Version>-<run_number>` via `snap-bin/version.txt`), installs the result with `snap install --dangerous`, checks that `home` and `network` are connected, runs it under `Xvfb :99 -ac` (a snap cannot read `xvfb-run`'s Xauthority in `/tmp`) and waits up to 120 s for `yt-dlp` and `ffmpeg_bin/ffmpeg` in `~/snap/yt-downloader-bp/common`. It then runs `yt-dlp`, `deno`, `ffmpeg` and `ffprobe` inside the app's confinement (`snap run --shell yt-downloader-bp`, without the GitHub token), reads a test `~/.config/user-dirs.dirs` (desktop interface) and writes `~/Pobrane/YouTube Downloader` (home interface), and only then releases it to `stable` with `snapcore/action-publish`. The job runs with a read-only token (`permissions: contents: read`, checkout with `persist-credentials: false`), because the smoke test runs third-party binaries next to the workspace. The workflow has `concurrency: release-<ref>` (one run per ref at a time, never cancelled midway), so two quick pushes reach `stable` in push order. On failure the smoke test prints the kernel's AppArmor/seccomp denials (`apparmor="DENIED"`, `type=1326` with the syscall number). The Store login is the repository secret `SNAPCRAFT_STORE_CREDENTIALS`; only the publish step sees it - the job env carries just `HAS_SNAP_CREDENTIALS`, because the smoke test runs yt-dlp and Deno downloaded from the internet. Without the secret the snap is still built and tested and a warning replaces the publish. The credentials expire (by default after a year): renew them on any Linux with `snapcraft export-login --snaps=yt-downloader-bp --acls=package_access,package_push,package_update,package_release creds.txt` and replace the secret. `workflow_dispatch` from a feature branch would also push a snap to `stable`. Inside the snap: data in `$SNAP_USER_COMMON`, self-update off (`AppPaths.IsSnap`), downloads in `AppPaths.DownloadsDirectory`. **`tar` inside the snap is `bsdtar`** (`libarchive-tools`, organized to `$SNAP/usr/bin/tar`, first in the snap's `PATH`): `core24`'s GNU tar 1.35 extracts through `openat2`, which snapd's seccomp profile denies outright (`~openat2`, `EPERM`, no fallback - FFmpeg's `.tar.xz` failed with "Cannot mkdir: Operation not permitted"), and `core24` has no `xz` either; bsdtar (libarchive 3.7) uses no `openat2` and reads xz itself. Anything new the app shells out to must be checked against that profile the same way.

**AppImage.** Each Linux leg of `publish` (both on `ubuntu-latest` - either host packs either architecture) runs `appimage/package.sh` into `./dist/<rid>` and attaches `YouTubeDownloader-<rid>.AppImage` next to the plain binary. The smoke test runs in its own job, `linux-startup` (linux-x64 on `ubuntu-latest`, linux-arm64 natively on `ubuntu-24.04-arm`, on pull requests too, `publish` needs it): it publishes the same commit with the same flags, packs it with the same script and runs `appimage/smoke-test.sh` with a read-only token - the app runs the latest yt-dlp, Deno and FFmpeg, which inherit the environment, so they never sit next to the publish job's `contents: write` token (same reason as the snap job). `package.sh` builds an AppDir: the single-file binary as `usr/bin/YouTubeDownloader`, an `AppRun` symlink to it, `youtube-downloader.desktop` with `StartupWMClass=YouTubeDownloader` (Avalonia's X11 `WmClass` is the entry assembly name) and the 256 px icon from `macos/AppIcon.iconset`. appimagetool 1.9.1 packs it with `--runtime-file` type2-runtime 20251108; both are pinned by SHA-256 and cached in `~/.cache/ytd-appimage`. The static runtime needs no libfuse2 on the user's system, only `fusermount3`. appimagetool runs with `APPIMAGE_EXTRACT_AND_RUN=1`, so building needs no FUSE. `appimage/smoke-test.sh` uses a renamed copy in a folder with a space and Polish letters, its own Xvfb (so `$!` is the app) on a display it picks itself with `-displayfd` - an earlier `xvfb-run` on the runner may still hold `:99`, and the app then failed with "Authorization required" - and a fresh `XDG_DATA_HOME`. It checks that the app runs from a `/.mount_` FUSE mount and that the runtime passed `APPIMAGE` (this file) and `APPDIR` (a parent of the exe) - the inputs of `AppPaths.FindAppImage()` - waits up to 180 s until the app has verified its tools (ffprobe and the "All components are available" status line, as in the other smoke tests), checks nothing was written next to the `.AppImage` and runs `UnixSwapScript` verbatim with the app's PID. An AppImage started with `--appimage-extract-and-run` (`APPDIR` = `$TMPDIR/appimage_extracted_<md5>`, `AppPaths.IsAppImageExtractAndRun`) restarts after an update with `APPIMAGE_EXTRACT_AND_RUN=1` (`AppUpdater.CreateUnixSwap()`): the runtime takes the flag out of the arguments, and without it the restart would try FUSE, fail and never come back.

**winget.** The package `bauerpawel.YouTubeDownloader` in `microsoft/winget-pkgs` is a **portable** package of the existing `YouTubeDownloader-win-x64.exe`/`-win-arm64.exe` release assets - no installer. winget copies the exe into `%LOCALAPPDATA%\Microsoft\WinGet\Packages\bauerpawel.YouTubeDownloader_<source>` (machine scope: `%ProgramFiles%\WinGet\Packages`, or anywhere with `--location`), adds the command alias `youtube-downloader` (a hardlink next to the exe plus a symlink in `WinGet\Links`; without Developer Mode it puts the package folder on `PATH` instead) and creates **no Start menu shortcut** - users start it from Win+R or a terminal. `PackageVersion` is `<Major>.<Minor>.<run_number>` (tag `v2.0.091026-49` -> `2.0.49`): `<Version>` (`2.0.ddMMyy`) does not grow, and winget upgrades to the highest version. `AppPaths.IsWinget` reads winget's portable Uninstall entry (key `bauerpawel.YouTubeDownloader_<source>` in HKCU, or HKLM in both registry views - `PortableARPEntry` in microsoft/winget-cli) and compares its `InstallLocation` with the app folder and the folder of the resolved `Environment.ProcessPath`; a copy of the same exe elsewhere stays a plain install. `winget/New-WingetManifests.ps1 -Tag <tag>` fills `winget/templates` (descriptions are edited there, not in winget-pkgs) with the release's date and the assets' SHA-256 (GitHub's `digest`, else it downloads and hashes them) and writes `winget/out/manifests/b/bauerpawel/YouTubeDownloader/<PackageVersion>/` (git-ignored); check it with `winget validate --manifest <folder>`. The `winget` job (after `publish`, `windows-latest`, read-only token) runs the script for the run's tag, then - only if winget-pkgs already has the package (GitHub API `200`; `404` gives a notice, anything else fails the job) - downloads `wingetcreate.exe` 1.28.1.0 pinned by SHA-256 and runs `wingetcreate submit`, which forks winget-pkgs into the token's account and opens the pull request; Microsoft's moderators merge it, usually within days. The token is the repository secret `WINGET_TOKEN`: a **classic** personal access token with the `public_repo` scope (wingetcreate does not support fine-grained tokens). It reaches only the submit step, through `WINGET_CREATE_GITHUB_TOKEN` rather than `--token`, which wingetcreate may log; the job env carries just `HAS_WINGET_TOKEN`, and without the secret a warning replaces the submission. **The first version is submitted by hand** (generate its manifests with the script, validate, `wingetcreate submit` or a PR from a fork) and must be a build that contains `AppPaths.IsWinget` - an older exe would self-update and keep downloads in the hidden package folder. Every push to `main` then submits one pull request; `workflow_dispatch` from a feature branch would submit one too.

### Testing Changes

Component installation and updates use `AtomicDownload` and `ComponentInstaller`.
Downloads go to unique `.part-*` files; length and any published SHA-256 digest
are checked before promotion. Deno, yt-dlp and the complete FFmpeg/ffprobe folder
are staged and checked by running version commands before the installed files are
replaced. Version markers are part of the same commit; a commit failure restores
the previous files, retaining backups if recovery itself fails. An API lookup
failure must not delete an installation or become an empty "new version".
`ComponentHealth` validates all required tools at startup and before downloading;
file/directory existence alone is insufficient. Download stays disabled until
these checks pass. Component-update failures are reported even when preserved
old components still work. Regression tests cover interrupted transfers, hashes,
failed extraction/probes, file/directory rollback and unsuccessful process exit codes.
CI smoke tests also require the application's verified readiness status, including
the JavaScript runtime and ffprobe, instead of passing on file existence alone.
Version checks normally have a 15-second deadline. macOS x64 uses 90 seconds
because initial tool startup under Rosetta can exceed 15 seconds; caller
cancellation still interrupts it. Failed probes log exit status and bounded
output, or the elapsed timeout, for diagnosis. The `macos-startup` CI job checks
both architectures before publication and reports failed application logs as
GitHub Actions annotations through `tests/macos_smoke.sh`.

The application embeds its fonts: `Avalonia.Fonts.Inter` is registered by
`WithInterFont()` in `Program.BuildAvaloniaApp()`, and the status TextBlock uses
`Assets/Fonts/DejaVuSansMono.ttf` through its `avares://` URI. Keep the font license
in `Assets/Fonts/LICENSE.txt` with the font; it is embedded for single-file releases
and copied to published output. Do not replace
these with system-only font names: missing Inter or Courier New previously crashed
startup on Linux. `FontManagerOptions.DefaultFamilyName` explicitly selects the
embedded Inter family so startup also works with no system fonts. After changing
font configuration, launch the actual application
(under Xvfb on a headless Linux host) and check rendering and startup status.
The Linux CI smoke test uses an empty Fontconfig configuration so system fonts
cannot hide missing embedded fonts or registration.

Run the URL, component, process and download-batch regression tests with
`dotnet test tests/YouTubeDownloader.Tests/YouTubeDownloader.Tests.csproj`.
They include a harmless child process that verifies argument boundaries on each
OS. The tests use xunit v3 (`xunit.v3.mtp-off`: run through VSTest by
`xunit.runner.visualstudio`, so `dotnet test` and its TRX logger work unchanged on
the .NET 10 SDK). A v3 test project is an executable, and the test assembly
doubles as that child process: `tests/YouTubeDownloader.Tests/Program.cs` is its
own entry point (`XunitAutoGeneratedEntryPoint=false`), serves the switches the
tests and `tests/media_smoke.py` use (`--process-probe`, `--probe-component`,
`--media-arguments`, `--data-directory`, `--winget-paths`, `--echo-arguments`) and hands every other
command line to `ConsoleRunner.Run()`. A new child-process mode needs its own
switch there; unknown arguments start the test runner. Calls that accept a
`CancellationToken` get `TestContext.Current.CancellationToken` (analyzer rule
xUnit1051). Process tests cover large stdout/stderr, pre-cancellation and stopping child
processes; batch tests verify completed counts and that cancelled queues do not
start another URL. CI runs these for Debug and Release on Windows, Linux and
macOS, uploads TRX results, and blocks publication on failure.
`YouTubeUrl.TryNormalize()` checks the parsed hostname (youtube.com and its
subdomains, or youtu.be), rejects malformed input and returns a canonical URL.
All download arguments are passed separately through `ProcessStartInfo.ArgumentList`;
do not concatenate or manually quote user input in `Arguments`.
These tests do not exercise GUI interaction or real YouTube downloads.

`tests/media_smoke.py` additionally exercises the actual application format
arguments with yt-dlp and FFmpeg, serving short generated clips and extractor
metadata on loopback. It checks WebM codec compatibility, height limits, MP4/MKV,
single-stream MKV remuxing, MP3 extraction and unavailable WebM streams. The
`media-tests` CI job must pass before publishing and needs no YouTube access.
See `tests/README.md` for tool requirements and commands. GUI interaction and
real YouTube downloads still require separate validation.

1. **UI Changes**: Modify the relevant `.axaml` file (`MainWindow.axaml`, `AboutWindow.axaml`, or `MessageDialog.axaml`)
2. **Business Logic**: Update the relevant method in `MainWindow.axaml.cs` (dependency management, download orchestration, URL handling, or update mechanism)
3. **Dependency Management**: Modify the download methods in `MainWindow.axaml.cs` (`DownloadDeno()`, `DownloadYtDlp()`, `DownloadFFmpeg()`)
4. **Download Logic**: Update `BtnDownload_Click()` / `DownloadSingleUrlAsync()` and related methods

This environment has no full GUI test automation - there is no headless/CI-runnable UI *interaction* test suite on any OS. On Windows, verification is a successful `dotnet build` plus a manual smoke-launch of the app; actual UI rendering and yt-dlp/FFmpeg download behavior can only be confirmed by running the app locally (see Testing Checklist below). On Linux, CI additionally runs a headless launch-only smoke-test under `xvfb-run` on `ubuntu-latest`, which confirms the app starts without crashing but does not exercise real downloads or interactive UI - narrower coverage than the Windows manual pass, not a substitute for it. macOS gets the same category of coverage as Linux: a CI launch-and-dependency-download smoke-test on `macos-latest`, not a manual interactive QA pass. Unlike the Linux job, the macOS smoke-test does not use a virtual-display wrapper like `xvfb-run` - it assumes `macos-latest` provides a usable GUI session out of the box. CI runs have confirmed it: the app launches and downloads its tools there. The snap gets the same launch-and-tool-download smoke test, run against the installed snap under strict confinement (see the `snap` job above). The AppImage gets the same launch-and-tool-download smoke test through a real FUSE mount, plus a run of the self-update swap script (see **AppImage** above).

### Debugging Tips

- Use Visual Studio or VS Code with C# extensions
- Set breakpoints in async methods to trace flow
- Monitor `LblStatus.Text` updates (via `UpdateStatus()`) for user feedback
- Check process output in the `OutputDataReceived` event handler
- Run the app from a terminal to see `[status] ...` / `[dialog] ...` lines on stdout (mirrors of `UpdateStatus()` and `MessageDialog`) - on Linux/macOS directly; on Windows the GUI build has no console, so redirect stdout to a file (e.g. `Start-Process YouTubeDownloader.exe -RedirectStandardOutput out.txt`)
- Verify file paths in application directory

## Key Conventions

### Code Style
- **Nullable Reference Types**: Enabled (`<Nullable>enable</Nullable>`)
- **Implicit Usings**: Enabled for common namespaces
- **Naming**:
  - XAML-named elements: PascalCase (`TxtUrl`, `CbQuality`, `BtnDownload`) per Avalonia/XAML convention
  - Methods: PascalCase with descriptive names
  - Event handlers: `ControlName_EventType` pattern (e.g. `ContentType_Changed`, `BtnAddUrl_Click`)
- **UI text lives only in `Strings.cs`**, in both `Strings.Polish` and `Strings.English`. Every property is `required`, so a text missing from either language is a compile error; parameterized texts are `Func<>` properties. Code reads them via `Strings.Current` (`Ui` in `MainWindow`). Polish texts use proper diacritics; menu access keys (`_`) are chosen per language. XAML holds no user-facing text - windows set it in code (`MainWindow.ApplyTexts()`, the `AboutWindow`/`MessageDialog` constructors)

### Avalonia UI Conventions
- **Framework**: Avalonia UI 12.2.1 (XAML + code-behind, no MVVM) - controls are declared in a `.axaml` file, and all logic lives in the paired `.axaml.cs` code-behind class
- `Name="TxtUrl"` in XAML generates a strongly-typed, **non-nullable** `TxtUrl` field on the code-behind class automatically - there is no manual field declaration step, unlike the old WinForms `private TextBox? txtUrl;` pattern
- Event handlers are wired up explicitly in the constructor, after `InitializeComponent()`, e.g. `BtnDownload.Click += async (s, e) => await BtnDownload_Click();` - **not** via XAML `Click="..."` attributes. This keeps XAML parsing and code-behind compilation order independent and is the pattern used throughout this codebase
- Property renames from WinForms: `IsEnabled` replaces `Enabled`; `ComboBox.SelectionChanged` replaces `ComboBox.SelectedIndexChanged`

### Async Patterns
- All I/O operations use `async/await`
- File downloads use `HttpClient` with progress reporting
- Process execution uses `WaitForExitAsync()`
- UI updates from background threads use `Dispatcher.UIThread.Post()` (Avalonia), not WinForms' `Invoke()`

### Error Handling
- Try-catch blocks around all external operations
- `MessageDialog.ShowAsync()` / `ShowConfirmAsync()` for user-facing errors and confirmations (replaces WinForms `MessageBox.Show()`)
- Status label (`LblStatus`, via `UpdateStatus()`) updates for progress and errors
- Graceful fallbacks for missing dependencies

### Process Execution
- Run tools whose output is redirected through `ProcessRunner.RunAsync(startInfo, onOutputLine)`: it redirects both streams, hands stdout lines to the callback (`OutputDataReceived`) and reads stderr **while** the tool runs, then returns `(ExitCode, StandardError)`. Never redirect a stream and read it only after `WaitForExitAsync()` (or not at all): the pipe fills (a few KB on Windows) and the tool blocks forever - yt-dlp downloads, `tar` and `yt-dlp -U` all did that before 2.0.300926 build 29
- `CreateNoWindow = true` for background processes
- The one exception is `FindSystemDeno()`: it redirects stdout only and reads it to the end before `WaitForExit()`, which is safe

## Important Implementation Details

### Security Considerations
1. **Command Injection Prevention**: URL and path arguments are quoted and validated
2. **File Path Validation**: All paths use `Path.Combine()` for safety
3. **GitHub API**: Uses User-Agent header as required by GitHub API
4. **HTTPS Only**: All downloads use HTTPS (GitHub, yt-dlp)

### Dependency Versions
- **yt-dlp**: Always latest from GitHub releases (Windows: `yt-dlp.exe`; Linux: `yt-dlp_linux`/`yt-dlp_linux_aarch64`; macOS: `yt-dlp_macos`, a single `universal2` binary for both architectures)
- **FFmpeg**: Windows/Linux - latest autobuild from FFmpeg-Builds/FFmpeg-Builds (Windows: `win64-gpl-shared`; Linux: static `gpl` build - `linux64-gpl.tar.xz`/`linuxarm64-gpl.tar.xz`, see Dependency Management above for why static rather than shared). macOS - latest release from `eugeneware/ffmpeg-static` (BtbN does not publish macOS builds): loose binaries `ffmpeg-darwin-x64`/`ffmpeg-darwin-arm64` and `ffprobe-darwin-x64`/`ffprobe-darwin-arm64`, downloaded directly with no archive/extraction step
- **Deno**: Latest release from denoland/deno (Windows: `x86_64-pc-windows-msvc`; Linux: `x86_64-unknown-linux-gnu`/`aarch64-unknown-linux-gnu`; macOS: `x86_64-apple-darwin`/`aarch64-apple-darwin`)
- **Runtime Detection**: Checks for a system Deno/Node install in PATH using `where deno` (Windows) or `which deno` (Linux/macOS)

### yt-dlp Integration
The application passes specific arguments based on user selections:

**Audio-only (MP3)**:
```
-f bestaudio --extract-audio --audio-format mp3 --audio-quality 192
```

**Video (Best quality)**:
```
-f bestvideo[ext=mp4]+bestaudio[ext=m4a]/best[ext=mp4] --merge-output-format mp4 --remux-video mp4
```

**Video (Specific resolution)**:
```
-f bestvideo[ext=mp4][height<=1080]+bestaudio[ext=m4a]/best[ext=mp4][height<=1080] --merge-output-format mp4 --remux-video mp4
```

Common arguments:
- `--ffmpeg-location "path/to/ffmpeg_bin"` - FFmpeg location
- `--progress --newline` - Progress reporting
- `-o "<AppPaths.DownloadsDirectory>/%(title)s.%(ext)s"` - Output pattern
- `--js-runtimes "deno:<path>"` (or `"node:<path>"`) - The JS runtime from `GetRuntimePathAsync()`, always with its path (`YtDlpArguments.JsRuntime()`)

### Progress Parsing
The application parses yt-dlp output using regex patterns:
- Percentage: `([0-9]+(?:\.[0-9]+)?)%`
- File size: `of\s+([0-9.]+)(MiB|GiB|KiB|B)`
- Speed: `at\s+([0-9.]+)(MiB|GiB|KiB|B)/s`
- ETA: `ETA\s+([0-9]{2}:[0-9]{2}:[0-9]{2}|[0-9]{2}:[0-9]{2})`

## Working with This Codebase

### Adding New Features

1. **New Download Options**:
   - Quality: add the value to `YtDlpArguments.QualityHeights` (the list is rebuilt from it in `MainWindow.ApplyTexts()`); `YtDlpArguments.Build()` turns values into yt-dlp arguments
   - Format: add it to the `CbFormat` items in the `MainWindow()` constructor and a case in `YtDlpArguments.Build()`
   - Any label for the option goes into `Strings.cs` in both languages - never branch on display text

2. **New UI Elements**:
   - Add the element to the appropriate `.axaml` file with a `Name` - Avalonia's XAML compiler generates the code-behind field automatically, no manual field declaration needed
   - Wire any event handlers in the constructor after `InitializeComponent()`

3. **New Dependency**:
   - Add a download method following the `DownloadDeno()` pattern
   - Call it from `CheckAndDownloadComponents()`
   - Add version tracking if needed
   - Download it into `dataDirectory`, never `appDirectory`

### Modifying Existing Features

1. **Change Download Location**:
   - `AppPaths.DownloadsDirectory` is the only place that decides it (`ResolveDownloadsDirectory()` - next to the app, the XDG Downloads folder inside a snap or an AppImage, `~/Downloads` for a macOS `.app` bundle, the Windows Downloads folder for a winget install); `BtnDownload_Click()` and `DownloadSingleUrlAsync()` both read it
   - The success message reports whatever path it returns

2. **Update UI Text/Language**:
   - Add/change the property in `Strings.cs` and set it in **both** instances
   - Main-window static texts are applied in `MainWindow.ApplyTexts()` (runs at startup and on every language switch); dialogs/About read `Strings.Current` when constructed
   - A new language = a new `Strings` instance, a code in `LanguageSettings`, a case in `Strings.For()` and a menu item

3. **Change Quality Options**:
   - Edit `YtDlpArguments.QualityHeights` (value per list position) and, if needed, `QualityLabel()`; only the "best" label is translated (`Strings.QualityBest`)
   - `YtDlpArguments.Build()` turns the value into yt-dlp arguments - never branch on display text

### Common Tasks

**Adding a new menu item**:
```xml
<!-- In MainWindow.axaml, inside MiTools / MiView / MiHelp - no Header here, it comes from Strings -->
<MenuItem Name="MiNewFeature"/>
```
```csharp
// Strings.cs - required property, set in BOTH instances (access key per language):
public required string MenuNewFeature { get; init; }
//   Polish:  MenuNewFeature = "_Nowa funkcja",
//   English: MenuNewFeature = "_New feature",

// MainWindow.ApplyTexts():
MiNewFeature.Header = Ui.MenuNewFeature;

// In the MainWindow() constructor, after InitializeComponent():
MiNewFeature.Click += async (s, e) => await NewFeature_Click();
```

**Updating status message**:
```csharp
UpdateStatus(Ui.StatusSomething);          // plain text: a string property in Strings.cs
UpdateStatus(Ui.StatusFileCount(n));       // with values: a Func<> property in Strings.cs
```

**Executing external command**:
```csharp
var startInfo = new ProcessStartInfo
{
    FileName = "executable.exe",
    Arguments = "args",
    CreateNoWindow = true
};
// Both streams are drained while it runs - see Process Execution.
var (exitCode, error) = await ProcessRunner.RunAsync(startInfo, line => { /* stdout line */ });
if (exitCode != 0)
    throw new Exception(error);
```

## AI Assistant Guidelines

### When Adding Features
1. **Keep the existing file split** - UI in the appropriate `.axaml`/`.axaml.cs` pair; avoid introducing new architectural layers (e.g. MVVM/ViewModels) unless the user asks for it
2. **Follow existing async/await patterns** for all I/O operations
3. **Add every new user-facing text to `Strings.cs` in both languages** (Polish with diacritics)
4. **Update progress indicators** for long-running operations
5. **Handle errors gracefully** with `MessageDialog` and status updates
6. **Test dependency availability** before executing external tools

### When Fixing Bugs
1. **Remember XAML-named elements are non-nullable** - Avalonia generates strongly-typed fields for every `Name`, so defensive null checks on them are unnecessary (unlike the old WinForms `txtUrl?` pattern); still apply normal nullable-reference-type discipline to everything else
2. **Verify paths** - ensure `Path.Combine()` usage
3. **Test process execution** - check redirected output handling
4. **Validate regex patterns** - test with actual yt-dlp output
5. **Consider both Windows and Linux specifics** when touching dependency-management or process-execution code - file paths, process commands, and the OS-conditional branches (`OperatingSystem.IsWindows()`, per-OS asset names/extraction - see Dependency Management above)

### When Refactoring
1. **Preserve Avalonia patterns** - event handlers wired in the constructor (not XAML `Click=` attributes), `Dispatcher.UIThread.Post()` for cross-thread UI updates
2. **Keep UI responsive** - use async for long operations
3. **Maintain backward compatibility** - existing downloads folder, configs
4. **Test with actual downloads** - yt-dlp behavior can change
5. **Document changes** - update this CLAUDE.md file

### Code Quality Standards
- **No compiler warnings**: Fix all nullable warnings
- **Proper disposal**: Use `using` statements for IDisposable objects
- **Exception handling**: Catch specific exceptions where possible
- **User feedback**: Always inform user of operation status
- **Layout**: Use Avalonia layout containers (`Grid`, `StackPanel`, `DockPanel`) with `HorizontalAlignment`/`Margin`/`Width`, matching the patterns already used in `MainWindow.axaml`
- **No GUI test automation exists here**: verification is `dotnet build` plus a manual smoke-launch (see Testing Checklist) - don't claim a UI or download change "works" without that, or without the user confirming

## Testing Checklist

This project has no full GUI interaction test automation. There is no headless/CI-runnable UI interaction test suite, so verification of anything below beyond a clean build requires a manual smoke-launch and QA pass on Windows; on Linux, CI covers only a headless launch-only smoke-test (see Testing Changes above), so most items below are effectively Windows-verified only unless someone confirms them manually on Linux too. macOS has the same coverage shape as Linux - a CI-only launch-and-dependency-download smoke-test on `macos-latest`, not a manual interactive QA pass - so most items below are effectively Windows-verified only unless someone confirms them manually on macOS as well.

Before committing changes, verify:
- [ ] Application builds without warnings
- [ ] UI loads correctly and all controls are visible (manual smoke-launch)
- [ ] Dependencies download successfully on first run
- [ ] Video+Audio download works for various qualities
- [ ] Audio-only download produces MP3 file
- [ ] Multiple URLs (added via the `+` button) all download, with an aggregate success/failure summary shown at the end
- [ ] Progress bar updates during download
- [ ] Error/confirmation dialogs (`MessageDialog`) display correctly
- [ ] Update components menu item functions
- [ ] About dialog opens and its repo/author links work
- [ ] URL validation accepts valid YouTube URLs
- [ ] URL normalization handles edge cases
- [ ] Files save to downloads directory
- [ ] Process cleanup occurs on errors
- [ ] Tools download into the data folder, not next to the exe; an old install's copies next to the exe are removed
- [ ] Theme choice survives a restart (theme.txt in the data folder)
- [ ] "Sprawdz aktualizacje aplikacji" on a local build shows the "aktualizacje wylaczone" message
- [ ] A CI build older than the latest release offers the update, installs it and restarts
- [ ] Language switch (View -> Language) updates menu, labels and lists immediately; the choice survives a restart
- [ ] A download works with the English UI ("Best" and a fixed quality)
- [ ] macOS `.dmg` (on a real Mac): the window shows the app, the arrow and Applications; after the drag and "Open Anyway" the app starts with its icon in the Dock, a download lands in `~/Downloads/YouTube Downloader`, a CI build older than the latest release updates and reopens itself
- [ ] Snap (`sudo snap install yt-downloader-bp` on Ubuntu): the app starts, a download lands in `~/Pobrane/YouTube Downloader` (or `~/Downloads/...` on an English system), "Sprawdź aktualizacje aplikacji" says the Snap Store updates it, the About links open
- [ ] winget (`winget install bauerpawel.YouTubeDownloader`, once winget-pkgs has the package): `youtube-downloader` starts the app from Win+R and a terminal, a download lands in `Pobrane\YouTube Downloader` (`Downloads\...`), "Sprawdź aktualizacje aplikacji" says winget updates it, `winget uninstall bauerpawel.YouTubeDownloader` succeeds without `--force`
- [ ] AppImage (`chmod +x` and start on a Linux desktop): the app starts, AppImageLauncher/Gear Lever show its name and icon in the menu, a download lands in `~/Pobrane/YouTube Downloader` (or `~/Downloads/...`), a CI build older than the latest release replaces the `.AppImage` and restarts it

## External Dependencies

### Runtime Dependencies (Auto-downloaded)
- **yt-dlp**: YouTube video/audio downloader
  - Source: https://github.com/yt-dlp/yt-dlp
  - License: Unlicense

- **FFmpeg**: Audio/video processing
  - Source (Windows/Linux): https://github.com/FFmpeg-Builds/FFmpeg-Builds
    - License: GPL (Windows: `gpl-shared` build; Linux: static `gpl` build - see Dependency Management above)
  - Source (macOS): https://github.com/eugeneware/ffmpeg-static
    - License: GPL (BtbN does not publish macOS builds; this is a separately-maintained project also used as the `ffmpeg-static` npm package)

- **Deno**: JavaScript/TypeScript runtime for yt-dlp
  - Source: https://github.com/denoland/deno
  - License: MIT
  - Alternative: Node.js (if available in PATH)

### NuGet Dependencies
Four pinned Avalonia 12.2.1 packages (see `YouTubeDownloader.csproj`):
- `Avalonia` (12.2.1) - core framework
- `Avalonia.Desktop` (12.2.1) - desktop platform backend
- `Avalonia.Fonts.Inter` (12.2.1) - the embedded Inter font registered by `WithInterFont()`
- `Avalonia.Themes.Fluent` (12.2.1) - the `FluentTheme` registered in `App.axaml`

Future dependency/CVE audits must cover these NuGet packages in addition to the external yt-dlp/FFmpeg/Deno binaries listed above.

### App Version

`<Version>` in `YouTubeDownloader.csproj` is the single source of truth for the app's version number (format: `Major.Minor.<ddMMyy>`, e.g. `2.0.110926` for 2026-09-11 - a date-based build number, not semantic versioning). `AssemblyVersion`/`FileVersion` are pinned separately to `2.0.0.0` in the same file, since .NET requires each of their four components to fit in 16 bits (max 65535) and a `ddMMyy` build number regularly exceeds that - only `AssemblyInformationalVersionAttribute` (populated from `<Version>` with no such limit) can hold the full date-based string. `AboutWindow.axaml.cs`'s `GetAppVersion()` reads that attribute via reflection at runtime, so the About dialog always matches `<Version>` without a second manual edit. CI's `publish` job reads the same property (`dotnet msbuild ... -getProperty:Version`) to name the GitHub Release (`v<version>-<run_number>`) - bump `<Version>` here and every consumer (About dialog, release tag/name) picks it up automatically; `README.md`'s version badge and "What's New" section are the one place that still needs a manual edit per release, since they're prose, not something a build step can regenerate.

Separately, CI passes `github.run_number` as the MSBuild property `BuildNumber`, which `YouTubeDownloader.csproj` turns into `AssemblyMetadata("BuildNumber", ...)` only when set. That number - not `<Version>` - is what the self-updater compares, and the About dialog shows it as "(build N)". Local builds have no build number, so self-update is off for them.

## macOS Gatekeeper Notice

The macOS builds of this application are **not code-signed or notarized** (that requires a paid Apple Developer Program account, which this project does not currently have). On first launch, macOS Gatekeeper will refuse to open the downloaded binary with a warning that it is "from an unidentified developer" or "cannot be verified." Users must explicitly allow it once:

1. **Recommended (works on macOS 15 Sequoia and later, and on older versions too)**: attempt to open the app - it will be blocked - then go to **System Settings -> Privacy & Security**, scroll down to the blocked-app notice, and click **"Open Anyway"**. (The older right-click/Control-click -> "Open" workaround no longer shows an "Open anyway" option starting with macOS 15 Sequoia, since this project's CI already targets `macos-latest` - a Sequoia-class image - this is the method most readers will need.)
2. **Terminal alternative**: clear the quarantine attribute directly: `xattr -dr com.apple.quarantine "/Applications/YouTube Downloader.app"` (plain `.zip`: `xattr -d com.apple.quarantine <path-to-binary>`).

This is a one-time step per download; it does not need to be repeated on subsequent launches of the same binary. The `.dmg` keeps file modes. Separately, note that the plain release `.zip` asset (built via `Compress-Archive` in CI) does not preserve the Unix executable bit - after unzipping on macOS or Linux, run `chmod +x <path-to-binary>` before the binary can be launched at all, regardless of the Gatekeeper step above.

## Useful References

- [yt-dlp Documentation](https://github.com/yt-dlp/yt-dlp#readme)
- [FFmpeg Documentation](https://ffmpeg.org/documentation.html)
- [Avalonia UI Documentation](https://docs.avaloniaui.net/)
- [.NET 10 Documentation](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10)
- [C# Async/Await Patterns](https://learn.microsoft.com/en-us/dotnet/csharp/asynchronous-programming/)

## Git Workflow

This project follows standard Git practices:
- **Branch**: Work on feature branches (e.g., `claude/feature-name-sessionid`)
- **Commits**: Use descriptive commit messages in English
- **Push**: Always push to your feature branch with retry logic
- **Pull Requests**: Target the main branch when ready


## Future Improvements to Consider

1. **Multi-language Support**: Resource files for UI text
2. **Settings Persistence**: Save quality/format preferences
3. **Playlist Support**: Download entire playlists
4. **Custom Output Directory**: Let users choose download location
5. **Thumbnail Preview**: Show video thumbnail before download
6. **Download Queue**: Support multiple simultaneous downloads
7. **Format Conversion**: Post-download conversion options
8. **Portable Mode**: Config file for portable installations
9. **Subtitle Download**: Option to download subtitles/captions

---

**Last Updated**: 2026-12-10
**For**: AI Assistants (Claude, etc.)
**Project**: YouTube Downloader for Windows, Linux, and macOS (.NET 10)
