# Pawse 🐾

[![Build and test](https://github.com/asingh1192/Pawse/actions/workflows/build.yml/badge.svg)](https://github.com/asingh1192/Pawse/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/asingh1192/Pawse)](https://github.com/asingh1192/Pawse/releases/latest)

Pick a dog, cat, or panda to keep you company on your Windows desktop.
When you spend too long on a site you’ve marked as distracting, your pet
gives you a warning. Grab your pet to snooze, or let it close the active tab.

![Pawse’s startup picker with Dog, Cat, and Panda](docs/companion-picker.png)

## Install or update on Windows 10 or 11 (x64)

1. Download [Pawse-win-x64.zip](https://github.com/asingh1192/Pawse/releases/latest/download/Pawse-win-x64.zip) from the [latest release](https://github.com/asingh1192/Pawse/releases/latest).
2. If Pawse is running, right-click its tray icon and choose **Quit Pawse**.
3. Extract the ZIP into a new folder and run **Pawse.exe**. The Windows desktop runtime is included.
4. Choose your animal. Pawse remembers your choice and keeps your existing name, guard list, and timers.

The build is unsigned, so Windows SmartScreen may display a warning.
To verify the download, compare the output of `Get-FileHash .\Pawse-win-x64.zip`
with the SHA-256 value in `SHA256SUMS.txt` from the same release.

## New in v0.8.0

Hover over a card to preview your pet’s happy pose. To change companions
later, right-click the tray icon, choose **Open dashboard**, then select
**Switch animal** below the portrait.

| Companion | When you pet them | When time runs out |
| --- | --- | --- |
| Dog | Raises a paw with a smile | Swats the tab closed |
| Cat | Rolls over for a belly rub | Swipes with claws and leaves three fading scratches where the tab closed |
| Panda | Nibbles sugar cane | Swings the cane at the tab |

![All 27 poses, from standing and sleeping to warning, swatting and celebrating](docs/companion-poses.png)

## Desktop controls

| Action | Result |
| --- | --- |
| Click once | Nap or wake after the Windows double-click interval. |
| Double-click your pet or choose **Pet** | See a heart and a random message from your companion. |
| Drag your pet | Move it around the screen. Release to drop it back to its lane. |
| Choose **Fetch** and flick the ball | The ball bounces and ricochets off the desktop edges. Your pet chases it once it settles. |
| Grab your pet during a warning | Use one snooze. |

**Guarding comes first.** Fetch is available when your companion is awake,
on duty, and free to play. If a distraction starts during fetch, the ball
disappears and your pet starts guarding immediately.

## Set up your guard list

Use the dashboard to rename your pet, set duty hours, and choose which sites
to guard. Pawse matches text in the foreground window title. The default
list includes Instagram, Twitter/X, YouTube, Netflix, and Prime Video.
Add your own title keywords or whitelist a page from the tray.

By default Pawse waits 60 seconds, then gives you a 3-second warning.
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
checks startup from a fresh extraction before publishing each release.

## Licence

Copyright © 2026 asingh1192. All rights reserved.

No open-source licence has been granted yet — this is a deliberate
decision, to be revisited before any wider or commercial release.
You may download and run the unmodified release for personal use.
Copying, modifying, redistributing, or commercial use of the code,
the Pawse name, or the artwork requires prior written permission.
