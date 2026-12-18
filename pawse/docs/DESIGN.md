# Pawse — Design Document

**Name:** Pawse *(“paw” + “pause” — confirmed by the user 17 Dec 2026; trademark/domain check still TO VERIFY before any public/business launch)*
**Version:** 0.4 — 17 December 2026 (name + purpose confirmed; all design questions answered)
**Status:** Phases 1-3 in use on the user's Windows PC. Phase 4 built 18 Dec 2026 (UI Automation tab close: dog runs to the close button during the warning, aborts if missing/tab changed; tray test-close item; shell-flyout ignore so Start/calendar/volume never reset the timer, timer keeps running; drag-fidget fix; build clean, logic 12/12 harness checks) — awaiting user test across browsers. Repo: `~/workspace/pawse`.
**Platform for v1:** Windows 10/11, 64-bit

---

## 1. One-line idea

A small dog lives on your desktop. When you drift to a site or app **you** chose as a distraction and stay there too long, the dog runs over and slaps the tab closed — unless you grab it in time.

## 2. Why build our own?

The inspiration is Bisqit (bisqit.app), a desktop dog that closes distracting tabs. Checking it on 16 Dec 2026 found:

- It reads the foreground app, window title, and browser tab title/URL every few seconds, including private/incognito windows.
- Unrecognised pages are sent to its server and on to an AI model (Gemini via OpenRouter) to judge.
- Pausing stops the dog closing things, but **not** the judging/sending. Only quitting stops it.
- The Windows installer is unsigned, and the domain was registered on 30 Oct 2026, so it has almost no track record yet.

**Our difference, in one sentence: the same cute dog, but 100% local, open source, and pause means pause.**

| | Bisqit | Pawse (ours) |
|---|---|---|
| Where judging happens | Their server + cloud AI | On your PC, simple rules you wrote |
| Account / subscription | Yes, paywall/trial | No account. Free, open source |
| Pause | Dog stops, judging continues | Everything stops |
| Source code | Closed | Open — anyone can verify the privacy claims |
| Dog art | Lifelike / from your photo | Pixel-art dog (chosen 17 Dec 2026; photo dog = later, if ever) |

We copy the *idea* (desktop pets and focus blockers are decades old), never Bisqit's name, art, text, or code.

## 3. Who it is for

**Purpose (user's words, 17 Dec 2026):** first, an app the user and a friend actually use; second, a good GitHub project; and if it works well, possibly a chargeable app and a small business later. That order matters for decisions:

1. **Personal + friend use first** — it must be genuinely pleasant on two real PCs before anything else. The friend is the first outside tester (Phase 5 exit test).
2. **GitHub portfolio second** — clean repo, README with verifiable privacy claims, tests, screenshots/mockup, releases with checksums. The engineering story (local-only, UI Automation, performance budget) is part of the product.
3. **Business later, only if earned** — no accounts/payments/ads in v1. If it grows: charge for convenience and extras (signed installer, custom pets, pro rules) while keeping the core honest. Before charging anything: trademark/domain check for “Pawse”, code-signing certificate, and a licence review — MIT (proposed below) lets anyone reuse the code, including commercially, so decide then whether the core stays MIT with paid extras around it, or the licence changes before public release. Do not let a hypothetical business complicate v1.

- Students who open YouTube/Instagram “for one minute” during study sessions.
- Anyone who wants a gentle, funny nudge instead of a strict site blocker.
- People who like the Bisqit idea but will not install a closed-source app that watches their tabs.

**Not for:** parental control, employee monitoring, exam proctoring, or blocking a determined user. The user can always grab the dog, pause it, or quit it. It is a nudge, not a lock.

## 4. Scope

### MVP (v0.1) — the smallest thing that is fun
1. Dog walks along the bottom of the screen, on top of other windows.
2. Drag the dog anywhere. Click it: it naps. Click again: it wakes.
3. System-tray icon with Pause / Resume / Settings / Quit.
4. A distraction list the user edits (site/app name keywords).
5. If a distraction stays in front longer than the patience limit (strict default 60 s), the dog gives a **short 3-second warning**, runs to the tab, and closes it. Works in all major browsers (see §7.2).
6. Grabbing the dog during the warning buys a snooze — but in strict mode snoozes shrink and run out (see §5.2).
7. “Not a drift” — whitelist the current site/app so it is never closed again.
8. Settings saved locally. No network use at all.

### v1.0 — make it pleasant
- Duty hours (e.g. only 9:00–18:00), snooze for 15/30/60 minutes.
- Dog size slider, reduce-motion option, sound off by default.
- Daily stats kept locally: drifts caught, tabs closed, snoozes used.
- Distracting non-browser apps (games) are minimised by default, never quit — no unsaved work lost. Closing apps is a later opt-in (see §5.3).
- Installer + first-run setup in under a minute.

### Later (only if MVP is loved)
- Dog made from a photo of your own dog.
- Optional browser extension for exact URL matching (see §7.3).
- More pets (cat, capybara…), skins, seasonal outfits.
- macOS version.
- Optional local-only “smart” suggestions for the distraction list. No cloud AI.
- **App actions:** per-app choice of minimise (default) or close, for distracting desktop apps — designed for now, built later (see §5.3).

### Explicit non-goals
- No keylogging, screenshots, page-content reading, or browsing-history collection.
- No accounts, telemetry, ads, or analytics in the MVP.
- No admin rights, no drivers, no injecting into other apps.
- No trying to stop the user uninstalling or quitting it.

## 5. User experience

### 5.1 The dog's states

| State | What the user sees | Leaves when |
|---|---|---|
| **Wander** | Dog walks/sits/sleeps along the bottom of the screen | A distraction rule matches |
| **Watching** | Dog sits up, looks at you; small timer ring appears | Limit reached → Warning; you switch away → Wander |
| **Warning** | Dog runs toward the tab, paw raised, ~3 s to react | You grab it → Snoozed; timer ends → Slap |
| **Slap** | Paw lands, tab closes, dog looks proud | Immediately → Wander |
| **Snoozed** | Dog lies down with a shrinking-seconds bubble (strict mode) | Time up and still drifting → Warning again |
| **Napping** | User clicked the dog; it sleeps, watching stops | Clicked again |
| **Paused / off duty** | Dog sleeps in its bed in a corner; **watcher fully off** | Resume / duty hours start |

### 5.2 Rules the user controls
- **Distraction list (user's list, 17 Dec 2026):** **Instagram, Twitter/X, YouTube, Netflix, Prime Video.** Matched as title keywords, with care for false positives: match “Prime Video” (not bare “Prime”, which would hit Amazon shopping), and match Twitter/X via patterns like “ / X” or “Twitter” (never a bare “X”, which appears in countless titles). The list stays editable; these five are the shipped defaults.
- **Strict mode (user's pick, 17 Dec 2026) — the default preset:**
  - Patience limit 60 s of continuous time on a distraction (adjustable 15 s – 10 min; switching away resets it).
  - **Short warning:** 3 seconds from the dog's warn pose to the slap. Grab the dog in that window or lose the tab.
  - **Snooze costs you:** each grab buys less time — 70 s, then 30 s, then 10 s — and after 3 snoozes in one drift session there are no more; the next warning always ends in a slap. Snooze count resets after 10 minutes away from distractions. The dog's bubble shows the price (“30 s — 1 snooze left”).
  - A gentle preset (longer warning, flat 70 s snoozes, unlimited) remains available in settings, but strict is what ships as default.
- **Whitelist (“Not a drift”):** exact title/app the user approved; never warned again.
- **Exclusions:** apps that are never even looked at — password managers, banking apps, exam software. Default exclusions ship built in.
- **Duty hours and snooze**, as above.

### 5.3 Safety rules for closing tabs
These are hard rules, not settings:
1. Only act on a window that still matches the rule **at the moment of the slap**. If the title/app changed during the warning, abort.
2. Prefer invoking the tab's real close button through UI Automation. If it cannot be found, **abort** — never click blindly at guessed coordinates, never send a blind Ctrl+W.
3. **Tabs first, apps later.** v1 acts on browser tabs only. The architecture keeps the action behind one interface (`TabCloser` today, an `AppAction` beside it later), so switching to desktop apps later is an addition, not a rewrite. When app actions arrive: **minimise is the default**; closing an app is per-app opt-in only, uses a graceful close request (never kill the process), and is never offered for apps with unsaved-work risk (editors, IDEs, Office). Reason: a closed tab is one Ctrl+Shift+T from back; a closed app can lose real work.
4. Never act while a fullscreen app, presentation, or screen-share is in front (dog hides instead).
5. A closed tab is recoverable with Ctrl+Shift+T, and the dog's bubble says so the first few times.

## 6. Privacy and security design

This is the product's main selling point, so it is designed first, not bolted on.

- **No network in the MVP.** The app makes zero network connections. This is testable: block it in Windows Firewall and nothing changes; watch it in Resource Monitor and see no connections.
- **What it reads:** foreground app name + window title, only while on duty, only to match the user's own list. It does not read page content, typed text, files, or history.
- **What it stores:** settings, lists, and daily counters in one local JSON file under `%AppData%\Pawse\`. No titles/URLs are logged. Stats store counts, not sites.
- **Pause means pause:** pausing, napping, snoozing, and off-duty hours all stop the watcher itself, not just the dog.
- **No admin rights.** Runs as the normal user. Nothing is installed outside its own folder and settings file.
- **Open source** (MIT licence proposed) so every claim above can be checked in the code.
- **Honest limits, stated in the README:** window titles can contain personal text (email subjects, document names); Pawse sees the title of the foreground window while on duty, matches it locally, and discards it. Anyone who is not comfortable with that should not run any app of this kind, including ours.

## 7. Technical design

### 7.1 Stack decision

| Option | Pros | Cons | Verdict |
|---|---|---|---|
| **C# + WPF on .NET 10 LTS** | Native Windows, direct access to UI Automation and Win32, light, C# feels familiar from Java, .NET 10 is the current LTS (supported to Nov 2028) | Windows-only | **Chosen for v1** |
| Electron (JS/TS) | Fastest to build, easy animation | Heavy (150–300 MB RAM is typical), big installer — likely why Bisqit's is ~94 MB | Rejected: we want light |
| Tauri (Rust + web UI) | Lightest, cross-platform later | Rust learning curve, Windows UI Automation from Rust is more work | Revisit for a macOS port |

### 7.2 Architecture

```
┌────────────────────────────────────────────────────────┐
│                        Pawse                           │
│                                                        │
│  PetOverlay ──► DogAnimator (sprite states, movement)  │
│      ▲                                                 │
│      │ state changes                                   │
│  FocusEngine ── rule matching, patience timer,         │
│      ▲          whitelist, duty hours, snooze          │
│      │ foreground app + title                          │
│  WindowWatcher ── WinEventHook + fallback polling,     │
│                   exclusions, fullscreen detection     │
│                                                        │
│  TabCloser ── UI Automation: find + invoke the tab's   │
│               close button; minimise apps instead      │
│                                                        │
│  SettingsStore ── local JSON in %AppData%\Pawse\       │
│  TrayIcon ── pause / snooze / settings / quit          │
└────────────────────────────────────────────────────────┘
        No server. No account. No network.
```

- **PetOverlay:** transparent, always-on-top, borderless WPF window covering the working area. Click-through everywhere except the dog's own bounding box (toggle `WS_EX_TRANSPARENT` based on cursor position over the dog). Must handle multiple monitors and per-monitor DPI scaling — the fiddliest part of the whole app.
- **WindowWatcher:** `SetWinEventHook` for foreground-window and title-change events, so we react to changes instead of polling constantly. A slow 1-second poll is only a fallback. Excluded apps and fullscreen windows short-circuit immediately.
- **FocusEngine:** pure logic, no Windows APIs — takes (app, title, timestamp) events and emits state changes. This separation means the core rules can be unit-tested without a real desktop, the same way Vestige's core logic was testable.
- **TabCloser:** UI Automation (UIA3, optionally via the FlaUI library) searches the browser window for the active tab's close button and invokes it. **All major browsers are in scope from day one (user's call, 17 Dec 2026):** Chrome, Edge, Brave, Opera and other Chromium browsers share one finder; Firefox gets its own, since it exposes a different UIA tree. Each browser is in the Phase 4 test matrix, and a browser where the close button cannot be found safely is reported as unsupported rather than clicked at blindly. If not found: abort (see §5.3).
- **DogAnimator:** pixel-art sprite sheets — chosen by the user on 17 Dec 2026 over a cartoon puppy and a Shiba concept. States: idle, walk, sit, sleep, warn, run, slap, grabbed. Pixel art suits this app: tiny files, crisp at integer scales (render with nearest-neighbour scaling, never smoothed), easy to animate frame-by-frame, and it reads clearly at small sizes on top of busy windows. Base sprite target ~64×48 px, displayed at 2×–3× with a size slider snapping to integer scales. Art must be ours or properly licensed — never Bisqit's. First pose concepts (idle/walk/sit/sleep/warn/run/slap/grabbed) are in `pawse-pixel-sprite-concepts.webp` beside this doc — concept art to approve the direction, not final production sprites.

### 7.3 The URL problem (known limitation)
Window titles give us “- YouTube - Google Chrome”, which is enough for keyword rules. They do **not** reliably give the exact URL/domain. Reading the address bar via UI Automation is possible in Chromium browsers but brittle, and it increases what the app sees. Decision: **MVP uses titles only.** An optional browser extension (exact domain, proper tab-close API, still local-only) is the clean v2 answer if title matching proves too weak.

### 7.4 Performance budget
The answer to “does it slow my PC?” must be measurable:

| Metric | Budget | How we check |
|---|---|---|
| RAM, idle | < 100 MB | Task Manager, 10 min idle |
| CPU, idle | < 1% average | Task Manager / Performance Monitor |
| CPU, dog animating | < 3% | Same, while wandering |
| Installer size | < 30 MB | Release build |
| Startup | Dog visible < 2 s | Stopwatch on a mid-range laptop |

Techniques: event-driven watching instead of fast polling, animation frame-rate cap, pause animation when the dog is off-screen/fullscreen app in front/on battery saver.

### 7.5 Project layout (proposed)

```
pawse/
├── src/
│   ├── Pawse.App/          WPF app: overlay, tray, settings UI
│   ├── Pawse.Core/         FocusEngine, rules, settings model (no Windows APIs)
│   └── Pawse.Windows/      WindowWatcher, TabCloser, Win32 interop
├── tests/
│   └── Pawse.Core.Tests/   Rule/timer/state-machine tests
├── assets/dog/             Sprite sheets + licence notes
├── DESIGN.md               This document
└── README.md               Privacy claims, each pointing to code/tests
```

## 8. Risks and open problems

| Risk | Impact | Mitigation |
|---|---|---|
| Antivirus/SmartScreen flags an unsigned app that watches windows and clicks buttons | Users cannot/will not install | Open source, no admin rights, publish SHA-256 checksums, submit false-positive reports, code-signing certificate later if it grows |
| Browser updates change the UIA tree; close button not found | Slap silently fails | Abort safely, log locally (no titles), per-browser finder tests, quick patch releases |
| Multi-monitor / DPI scaling bugs; dog in wrong place or unclickable | Feels broken | Test matrix: 100%/125%/150% scaling, second monitor left/right, taskbar positions |
| Dog blocks clicks or steals focus | Infuriating; uninstall | Click-through by default, never takes keyboard focus, fullscreen auto-hide |
| Title matching false positives (e.g. a lecture *about* YouTube) | Closes wanted tabs | Warning + grab-to-snooze, “Not a drift” whitelist, patience limit |
| Games/anti-cheat dislike overlays | Dog hidden or game complains | Auto-hide on fullscreen; exclusion list; never inject into other processes |
| Name/art too close to Bisqit | Legal/reputation trouble | Own name, own art, own text; check name before public release |

## 9. Build plan (phases, each ends with something testable)

1. **Phase 1 — The dog exists.** Transparent overlay, dog walks along the bottom, drag it, click to nap, tray icon with Quit. *Exit test: runs 30 min, click-through works, RAM/CPU within budget.*
2. **Phase 2 — The watcher.** Foreground app/title detection, exclusion list, debug window showing what it sees (local only). *Exit test: correctly reports app/title changes in Chrome, Edge, Firefox, VS Code, a game.*
3. **Phase 3 — The brain.** FocusEngine rules, patience timer, warning state, grab-to-snooze, whitelist. No closing yet — dog just warns. *Exit test: unit tests for the state machine; manual test of false positives.*
4. **Phase 4 — The slap.** UI Automation tab-close across all major browsers (Chromium family + Firefox), strict-mode warning/snooze rules, all §5.3 safety rules. *Exit test: closes the right tab 20/20 times in each supported browser, aborts when the title changes mid-warning.*
5. **Phase 5 — Make it shippable.** Settings UI, duty hours, stats, installer, README with privacy claims tied to code, checksums, GitHub release. *Exit test: a friend installs it unaided in under 2 minutes.*

Each phase is one sitting-sized chunk, explained as we go, committed separately — same working style as the Vestige build.

## 10. Decisions made / still open

**Decided:** Windows first · C# + WPF on .NET 10 LTS · local-only, no network in MVP · title-keyword rules, no URL reading · pixel-art dog · **all major browsers, tabs first, app actions later** · **distraction defaults: Instagram, Twitter/X, YouTube, Netflix, Prime Video** · **strict mode default (3 s warning, shrinking snoozes)** · open source · pause stops the watcher. (User's picks, 17 Dec 2026.)

**Open — need your call before/while building:**
1. ~~Name~~ — **answered 17 Dec 2026: keep “Pawse”.**
2. ~~Dog look~~ — **answered 17 Dec 2026: pixel-art dog.**
3. ~~Browsers~~ — **answered 17 Dec 2026: all major browsers; focus on tabs now, app-closing possible later (minimise by default).**
4. ~~Distraction list~~ — **answered 17 Dec 2026: Instagram, Twitter/X, YouTube, Netflix, Prime Video.**
5. ~~Strictness~~ — **answered 17 Dec 2026: strict — short warning, snooze costs you.**
6. ~~Purpose~~ — **answered 17 Dec 2026: personal + friend use first, good GitHub project second, possibly chargeable/business later if it works well (see §3).**

---

*All design questions are answered. Next step: Phase 1 — scaffold the solution and get the pixel dog walking.*
