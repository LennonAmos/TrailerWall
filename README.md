# TrailerWall

TrailerWall is a Windows control panel for running VLC trailer playback across multiple monitors.

It was built as a more powerful replacement for a small AutoHotkey trailer-wall script. Instead of editing script variables by hand, TrailerWall gives you a proper GUI with monitor selection, VLC checks, status screens, logs, playback options, and a big start/stop button.

TrailerWall does not include, download, or provide trailers. You need to supply your own video files and place them in a folder for the app to play.

## Features

- Launches VLC trailer playback across selected monitors.
- Skips the primary monitor by default.
- Shows full-screen offline and starting screens.
- Uses `F8` as a global start/stop hotkey.
- Includes an emergency stop button.
- Detects VLC automatically when possible.
- Shows setup health checks for VLC, trailer folder, videos, monitors, and hotkey.
- Shows a live status log.
- Lets you control random playback, looping, muting, video title display, and VLC always-on-top mode.
- Saves settings automatically.
- Builds into a self-contained Windows `.exe`.

## Requirements

For running the published app:

- Windows 10 or Windows 11, 64-bit.
- VLC Media Player.

For building from source:

- Windows 10 or Windows 11, 64-bit.
- VLC Media Player.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

People who download the self-contained release `.exe` do not need to install the .NET runtime.

## License

TrailerWall is released under the MIT License. See `LICENSE`.

## How To Use

1. Download `TrailerWall.exe` from the latest GitHub Release.
2. Install VLC Media Player if it is not already installed.
3. Open `TrailerWall.exe`.
4. Choose your trailer folder.
5. Click `Find VLC` or browse to `vlc.exe`.
6. Choose which monitors should be used.
7. Click `Check` to confirm everything is ready.
8. Click `Start Wall` or press `F8`.
9. Press `F8` again or click `Emergency Stop` to stop playback.

## Build From Source

Clone the repository, then run:

```powershell
dotnet build -c Release
```

## Publish A Single EXE

Run:

```powershell
dotnet publish -c Release
```

The published app will be created here:

```text
bin\Release\net8.0-windows\win-x64\publish\TrailerWall.exe
```

## Files In This Repository

```text
Program.cs
TrailerWall.csproj
app.manifest
README.md
.gitignore
PUBLISHING.md
LICENSE
```

Build folders and compiled executables are ignored by Git:

```text
bin/
obj/
TrailerWall.exe
```

## Notes

TrailerWall uses VLC for playback. It does not include VLC itself.

TrailerWall does not provide any trailer files. Users are responsible for acquiring their own videos and making sure they have permission to use them.

If your antivirus warns about the app, that can happen with new unsigned self-contained Windows executables. Building from source with the commands above produces the same app.
