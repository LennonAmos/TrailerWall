# Publishing Guide

This is the simple step-by-step publishing checklist for TrailerWall.

## 1. GitHub Repository Details

Use these when creating the GitHub repository.

Repository name:

```text
TrailerWall
```

Short description:

```text
A Windows multi-monitor VLC trailer wall control panel with status screens, hotkeys, logs, and monitor selection.
```

Suggested topics:

```text
windows
vlc
winforms
csharp
dotnet
multi-monitor
media-player
trailer-wall
```

## 2. Files To Upload To The Repository

Upload these files:

```text
Program.cs
TrailerWall.csproj
app.manifest
README.md
.gitignore
PUBLISHING.md
LICENSE
```

Do not upload these files or folders:

```text
bin/
obj/
TrailerWall.exe
```

The repository should contain source code. The compiled `.exe` should go in a GitHub Release.

## 3. Create The GitHub Repository

1. Go to GitHub.
2. Click `New repository`.
3. Name it `TrailerWall`.
4. Paste the short description from step 1.
5. Choose `Public` or `Private`.
6. Do not tick `Add a README file`.
7. Do not add a `.gitignore` on GitHub.
8. Click `Create repository`.

## 4. Upload The Source Files

1. In the empty repository, click `uploading an existing file`.
2. Drag in the files from step 2.
3. Commit message:

```text
Initial TrailerWall release
```

4. Click `Commit changes`.

## 5. Build The EXE

From the project folder, run:

```powershell
dotnet publish -c Release
```

The exe will be here:

```text
bin\Release\net8.0-windows\win-x64\publish\TrailerWall.exe
```

## 6. Create A GitHub Release

1. Open your GitHub repository.
2. Click `Releases`.
3. Click `Create a new release`.
4. Click `Choose a tag`.
5. Type:

```text
v1.0.0
```

6. Click `Create new tag`.
7. Release title:

```text
TrailerWall v1.0.0
```

8. Release description:

```text
Initial release of TrailerWall.

TrailerWall is a Windows control panel for running VLC trailer playback across multiple monitors.

Highlights:
- Multi-monitor VLC playback.
- Full-screen offline and starting status screens.
- F8 global start/stop hotkey.
- Monitor selection.
- VLC and trailer folder health checks.
- Live status log.
- Emergency stop button.
- Random, loop, mute, always-on-top, and title-display controls.

Requirements:
- Windows 10/11 64-bit.
- VLC Media Player installed.

The app is self-contained, so the .NET runtime is not required for people downloading this exe.
```

9. Upload this file as the release asset:

```text
bin\Release\net8.0-windows\win-x64\publish\TrailerWall.exe
```

10. Click `Publish release`.

## 7. What To Tell People

Use this short install note:

```text
Download TrailerWall.exe from Releases, install VLC Media Player, then open TrailerWall.exe. Choose your trailer folder, click Find VLC, select your monitors, then press Start Wall or F8.
```

## 8. Safety Check Before Publishing

Before publishing, check that you are not uploading:

```text
bin/
obj/
TrailerWall.exe
personal notes
private videos
settings.json
```

TrailerWall settings are stored locally in:

```text
%APPDATA%\TrailerWall\settings.json
```

That settings file should not be uploaded to GitHub.
