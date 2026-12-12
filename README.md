# Make my Web Compressor

A simple, modern video and image compressor for Windows 10/11. It is the compression step of
[Make my Web Screen Recorder](https://github.com/shivoulis/Make-my-Web-Screen-Recorder) turned into its own app, with image compression added.

- **Drag and drop** videos, images or whole folders onto the window, or right-click them in File Explorer → **Send to → Make my Web Compressor**
- **Videos** → MP4 (H.264 + AAC) that plays everywhere:
  - **High quality** (CRF 18, visually lossless), **Small** (CRF 24) or **Smallest** (CRF 28). High quality and Small use exactly the recorder's settings
  - Optional size limit: **1080p**, **720p** or **480p** (works for portrait phone videos too)
  - **Remove sound**: handy for silent background videos on websites
  - HDR phone videos are converted to normal colours; files are web-ready (fast start)
  - Uncompressed recordings from Make my Web Screen Recorder get their microphone and system sound mixed, like the recorder does
- **Images** → JPEG, PNG or WebP:
  - **High / Medium / Small** quality: JPEG and WebP at about 90 / 80 / 65; PNG lossless, or reduced to 256 / 128 colours (like TinyPNG)
  - Keep the format, or convert everything to **JPEG** or **WebP** (great for websites)
  - Optional size limit for the longest side: **2560**, **1920** or **1280** pixels
  - Photos are turned upright, and location and camera details are removed
  - Reads JPEG, PNG, WebP, BMP, TIFF, HEIC and AVIF (HEIC/AVIF need the free *HEIF/AV1 Image Extensions* from the Microsoft Store, or are read by FFmpeg)
- **Originals are never changed.** Each result is saved next to the original (or in a folder you choose) as `name (compressed).ext`. If a file can't be made smaller, the original is kept and nothing is saved
- Runs entirely on your PC. **Automatic updates** from GitHub Releases (verified with the SHA-256 checksum GitHub publishes)

## Install

Download `MakeMyWebCompressor-Setup-x.y.z.exe` from the Releases page and run it. No admin rights needed.
Windows may show "Windows protected your PC" because the installer isn't code-signed: click **More info → Run anyway**.

## Build from source

Requirements (no Visual Studio needed):

- Windows 10/11 with .NET Framework 4.8 (built in); the C# compiler `csc.exe` that ships with Windows is used
- FFmpeg on `PATH`: `winget install Gyan.FFmpeg`
- Inno Setup for the installer: `winget install JRSoftware.InnoSetup`

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1               # app + installer -> dist\
powershell -ExecutionPolicy Bypass -File build.ps1 -NoInstaller  # app only -> build\
```

The build copies `ffmpeg.exe` next to the app, so the installer works on PCs without FFmpeg.
Use a *full* FFmpeg build (`Gyan.FFmpeg`, not the essentials build): it includes `libwebp` and `zimg`, which WebP output and HDR conversion need.

## Releasing an update

1. Bump `AssemblyVersion` / `AssemblyFileVersion` in `src/Program.cs` (the only place the version lives) and commit.
2. Write release notes in a Markdown file.
3. Run `powershell -ExecutionPolicy Bypass -File release.ps1 -NotesFile notes.md`. It saves the notes to `release-notes/`, tags the version and pushes; GitHub Actions then builds, signs (see [CODE_SIGNING.md](CODE_SIGNING.md)) and publishes the release.

Installed copies that allow update checks offer the update with one click.

## How it works

| File | What it does |
| --- | --- |
| `src/Program.cs` | Entry point and error log |
| `src/MainWindow.cs` | Main window (WPF): drop zone, options, file list, compressing one file after another |
| `src/Encode.cs` | FFmpeg arguments for videos and images, and the quality presets |
| `src/ImageReader.cs` | Reads pictures with Windows' own codecs (WIC), turns them upright and converts colours to sRGB |
| `src/FFmpeg.cs` | Finding and running FFmpeg, progress, probing files |
| `src/Settings.cs` | Settings file |
| `src/Theme.cs` | Dark theme and control styles (shared look with the screen recorder) |
| `src/Updater.cs` | Checks GitHub Releases, downloads and verifies the installer, runs it silently |
| `release.ps1` | Publishes a GitHub release |
| `installer.iss` | Inno Setup installer script (also adds the "Send to" shortcut) |

Images are decoded by Windows, then the pixels are piped into FFmpeg, which resizes (Lanczos) and encodes them. Files Windows can't read are read by FFmpeg directly.

Settings are stored in `%APPDATA%\MakeMyWebCompressor\settings.ini`; crashes are logged to `error.log` in the same folder.

## Code signing and privacy

See [CODE_SIGNING.md](CODE_SIGNING.md).

## Licence

Copyright (C) 2026 shivoulis

This program is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY. See [LICENSE](LICENSE) for the full text.

## Third-party software

The installer bundles [FFmpeg](https://ffmpeg.org) (GPL build by [gyan.dev](https://www.gyan.dev/ffmpeg/builds/)); its licence is installed in `ffmpeg\LICENSE.txt`.
