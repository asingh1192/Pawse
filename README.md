# Pawse 🐾

[![Build and test](https://github.com/asingh1192/Pawse/actions/workflows/build.yml/badge.svg)](https://github.com/asingh1192/Pawse/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/asingh1192/Pawse)](https://github.com/asingh1192/Pawse/releases/latest)

Milo is a pixel dog who lives on your Windows desktop. When you spend too
long on a site you’ve marked as distracting, he warns you and tries to close
the active tab. Grab him during the warning to snooze.

## Install on Windows 10 or 11 (x64)

1. Download [Pawse-win-x64.zip](https://github.com/asingh1192/Pawse/releases/latest/download/Pawse-win-x64.zip) from the [latest release](https://github.com/asingh1192/Pawse/releases/latest).
2. If Pawse is running, right-click its tray icon and choose **Quit Pawse**.
3. Extract the ZIP and run **Pawse.exe**. The download includes the .NET runtime.
4. Right-click the tray icon and choose **Open dashboard** to customize Milo.

The build is unsigned, so Windows SmartScreen may display a warning.
To verify the download, compare the output of `Get-FileHash .\Pawse-win-x64.zip`
with the SHA-256 value in `SHA256SUMS.txt` from the same release.

## Startup fix in v0.7.1

If v0.7.0 closed immediately after launch, download the latest ZIP above
and extract it to a new folder. The updated executable includes the native
Windows desktop libraries that were missing from the original ZIP.
Your settings carry over automatically.

## What’s new in v0.7.0

| Gesture | What Milo does |
| --- | --- |
| Double-click Milo or choose **Pet** | Raises a paw, sends up a heart, and says something different in his desktop speech bubble. |
| Choose **Fetch**, then flick the ball | Watches it spin, bounce above its shadow, and ricochet off the four edges of the primary desktop work area. Once it settles, he runs to catch it. |
| Click once | Naps or wakes after the Windows double-click interval. |
| Drag Milo | Switches to the grabbed pose once you move him, then drops back to his lane on release. |

**Guarding comes first.** Fetch is available when Milo is awake, on duty,
and free to play. If a distraction starts mid-throw or mid-chase, the ball
disappears and Milo starts guarding immediately.

The dashboard keeps its familiar controls and adds patterned tape, paper
labels, star stickers, a paw trail, and a little yellow focus tip.

![Pawse dashboard design mockup](docs/dashboard-mockup.webp)

## Set up your guard list

Use the dashboard to rename Milo, set duty hours, and choose which sites
to guard. Pawse matches text in the foreground window title. The default
list includes Instagram, Twitter/X, YouTube, Netflix, and Prime Video.
Add your own title keywords or whitelist a page from the tray.

By default Milo waits 60 seconds, then gives you a 3-second warning.
Strict snoozes last 70, 30, then 10 seconds. Gentle snoozes last 5, 2,
then 1 minute. If the warning expires, Pawse tries to close the selected
browser tab. If it cannot identify the close button, it cancels the action.

![Pawse desktop mockup](docs/pawse-desktop-mockup.webp)

## Privacy

Pawse runs locally without an account. The [watcher](src/Pawse.Windows/WindowWatcher.cs)
stops during naps, pauses, and off-duty hours. [Settings](src/Pawse.App/SettingsStore.cs),
including your chosen whitelist titles and daily counts, live in
`%AppData%\Pawse\settings.json`. See the [design notes](docs/DESIGN.md)
for the focus rules and performance targets.

## Build and test

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

```powershell
git clone https://github.com/asingh1192/Pawse.git
cd Pawse
dotnet test Pawse.slnx
dotnet run --project src/Pawse.App
```

For a local Windows ZIP and checksum, run `.\scripts\publish.ps1` from the
repository root. The [release workflow](.github/workflows/release.yml)
builds, tests, and publishes the Windows package on version tags.

## Licence

Copyright © 2026 asingh1192. All rights reserved.

No open-source licence has been granted yet — this is a deliberate
decision, to be revisited before any wider or commercial release.
You may download and run the unmodified release for personal use.
Copying, modifying, redistributing, or commercial use of the code,
the Pawse name, or the artwork requires prior written permission.
