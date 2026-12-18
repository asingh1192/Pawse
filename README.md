# Pawse 🐾

[![Build and test](https://github.com/asingh1192/Pawse/actions/workflows/build.yml/badge.svg)](https://github.com/asingh1192/Pawse/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/asingh1192/Pawse)](https://github.com/asingh1192/Pawse/releases/latest)

A pixel dog that lives on your Windows desktop and slaps your distracting
tabs closed. Meet Milo — rename him, set your own duration, guard your
own sites, all from a paper-collage dashboard.

**100% local. No account, no cloud, no AI judging your tabs.** Pause means
pause. The full design, including the privacy rules and performance budget,
is in [docs/DESIGN.md](docs/DESIGN.md).

![Pawse dashboard](docs/dashboard-mockup.webp)

![Pawse desktop mockup](docs/pawse-desktop-mockup.webp)

## Status: v0.6 — dashboard, custom duration & sites, Milo

- [x] Transparent overlay, click-through everywhere except the dog
- [x] Pixel dog wanders along the bottom of the screen
- [x] Drag the dog anywhere (he falls back to his lane), click to nap/wake
- [x] System-tray icon: Pause / Resume / Quit
- [x] Phase 2: watcher (foreground app + window title, local only), exclusion list,
      debug window (tray → Watcher debug…), dog sits up on distractions,
      hides during fullscreen non-browser apps, pause/nap stops the watcher
- [x] Phase 3: focus rules, strict-mode warning + shrinking snoozes,
      countdown bubble, "not a drift" whitelist (saved locally),
      tray patience picker (10s test / 60s strict / 5 min gentle).
      Dog is stationary while judging; warn pose is a distinct rearing pose.
- [ ] Phase 4: tab slap across Chrome/Edge/Brave/Opera/Firefox
- [ ] Phase 5: settings, duty hours, stats, installer

Default distractions (Phase 3+): Instagram, Twitter/X, YouTube, Netflix,
Prime Video. Strict mode: 60s patience, 3s warning, snoozes shrink
70s → 30s → 10s, then no more.

## Run it (Windows 10/11, 64-bit)

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build:

```powershell
git clone <this repo>
cd pawse
dotnet run --project src/Pawse.App
```

Or build a self-contained single file that runs without installing .NET:

```powershell
dotnet publish src/Pawse.App -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -o publish
.\publish\Pawse.exe
```

> The build is unsigned for now, so Windows SmartScreen may warn on first
> run. That is expected until code-signing is sorted (see design doc §8).

## Performance budget

Measured, not promised (design doc §7.4): **< 100 MB RAM, < 1% CPU idle.**
Check Pawse in Task Manager after a few minutes and open an issue if it
breaks budget on your machine.

## Privacy

Pawse makes **zero network connections**. The watcher reads only the
foreground app name + window title, matches them locally against your own
list, and discards them. Excluded apps (password managers by default)
have their titles discarded immediately. Pausing or napping stops the
watcher itself.
No titles or URLs are ever logged or sent anywhere.

## Layout

```
src/Pawse.App/       WPF overlay, tray, sprites
src/Pawse.Core/      Pure logic (dog brain, later focus rules) — unit-tested
src/Pawse.Windows/   Win32 interop (click-through, later UI Automation)
tests/               xUnit tests for Pawse.Core
docs/                Design doc, sprite concepts, desktop mockup
```

## Tests

```powershell
dotnet test
```

## Licence

Copyright © 2026 asingh1192. All rights reserved.

No open-source licence has been granted yet — this is a deliberate
decision, to be revisited before any wider or commercial release.
You may download and run the unmodified release for personal use.
Copying, modifying, redistributing, or commercial use of the code,
the Pawse name, or the artwork requires prior written permission.


## Install

Download `Pawse-win-x64.zip` from the latest GitHub Release, unzip, run
`Pawse.exe`. No admin rights, no account. Windows SmartScreen may warn
because the build is unsigned: **More info → Run anyway**. Pawse lives in
the system tray; right-click the tray icon for settings, pause, and quit.
Click the dog to nap (watcher fully off), drag him to move him, grab him
during a warning to snooze.

## Privacy claims, tied to code

| Claim | Where to check |
|---|---|
| No network use at all | No HTTP/socket code anywhere in `src/` — search it |
| Only foreground app name + window title are read | `src/Pawse.Windows/WindowWatcher.cs` |
| Titles are matched locally and discarded, never stored | `DistractionMatcher`, `FocusEngine` |
| Password managers: title discarded unread | `src/Pawse.Core/Exclusions.cs` + tests |
| Pause/nap/off-duty stops the watcher itself | `MainWindow.UpdateWatcher` |
| Shell flyouts never reset the timer | `src/Pawse.Core/ShellOverlays.cs` + tests |
| Slap only presses the selected tab's real close button, else aborts | `src/Pawse.Windows/TabCloser.cs` |
| Stats are counts only, never sites | `SettingsStore.BumpStat` |
| Only stored titles are whitelist entries you approved | `%AppData%\Pawse\settings.json` |
