# Chiikawa Desktop Pets

A small native Windows x64 desktop companion written in C#/.NET 10 LTS. Two independent pets roam, jump, fall, stand on exposed application window tops, react to one another and can be dragged. There is no browser, WPF, WinForms, game engine, downloaded content or network access at runtime.

## Run

Open **`dist/ChiikawaDesktopPets.exe`**. The single EXE contains the .NET runtime, both sprite atlases, animation definitions, tray icon and default configuration. No .NET installation or administrator privileges are required for normal operation.

Right-click the tray icon **or an active pet** for Show/Hide, Pause/Resume, Eco/Balanced/Active, the **Characters** menu, Settings, recovery to a connected display, and Exit. Double-clicking the EXE again opens Settings in the existing instance. Hold the left mouse button on a visible character pixel to watch the pet struggle, and move the mouse to carry it. Transparent pixels pass through to applications below. Pause freezes autonomous behavior and leaves grab feedback active. Hide suspends simulation. Exit releases windows, hooks, timers, bitmaps and the tray icon.

The app discovers character packs at startup. Use **Characters** to enable or disable each installed character. Settings controls **Maximum active pets**, with a default of 16 and a supported range of 0–64. Enabled characters beyond the limit wait for a slot. The cap applies to the active simulation and overlays. The catalog has no fixed definition-count limit. See the [character pack guide](docs/EXTENDING.md) for the JSON and folder layout.

Pets may briefly flee from an approaching cursor. Rapid approaches raise the chance. Clicking, grabbing, and ongoing interactions take priority. The [mouse avoidance settings](docs/EXTENDING.md#tune-mouse-avoidance) let you tune or disable it per character.

While holding a pet, shake the cursor rapidly back and forth, then release. The pet will become dizzy after landing and recover after a few seconds. See [shake sensitivity and sprite settings](docs/EXTENDING.md#shake-and-dizzy-reactions).

Fast runs and jumps into exposed window sides can trigger Wall Bonk. Pets recoil while gravity continues, and a strong hit can cause dizziness after landing. See the [per-character Wall Bonk settings](docs/EXTENDING.md#wall-bonk).

The program stores settings in **`%AppData%\ChiikawaDesktopPets\settings.json`** and bounded error logs beside it. Missing/corrupt settings use validated defaults. Settings include per-character scale, movement speeds, jump impulse/chance/cooldown, rest durations, interaction/approach probability, gravity, rendering cap and fullscreen behavior. Startup is **off by default**; enabling it in Settings explicitly adds only the current EXE path to the current user's Run registry key. Move the EXE before enabling startup. No audio is played.

## Current artwork

**Usagi uses the supplied artwork** for Idle, Run, Jump, Fall, Land, Sit, Sleep, React, Climb, Hang, PullUp, DropDown, Grabbed, Release, Dizzy, Dizzy Recovery, and Wall Bonk. Frames preserve transparency and share a foot anchor. Walk reuses Run at 8 FPS. The original uploads are in `assets/usagi/source`.

Open **`assets/preview.html`** to inspect every animation against light/dark backgrounds and flip its facing direction. This is a development-only browser preview, separate from the native app.

**Momonga uses supplied artwork for Idle, Walk, Run, Jump, Fall, Land, Sit, Sleep, React, DropDown, Grabbed, Release, two Dizzy variants, Dizzy Recovery, Wall Bonk, backward knockback fall, and Back Land**, plus a six-frame side-climbing cycle and separate ledge-hanging and pull-up poses. Source sheets are in `assets/momonga/source`, with short action names. Additional Momonga reactions and a dedicated Usagi walk/drag set remain artwork milestones. The app does not scrape or download third-party artwork. Supplied artwork is not represented as licensed for public redistribution; obtain the appropriate rights before distributing character artwork.

Upload future sheets into:

* `assets/usagi/`
* `assets/momonga/`

See [the asset format and replacement guide](assets/README.md). The release embeds the packed atlases, animation metadata, supported optional clip sheets, icon and default settings. Original source sheets stay in the workspace. Install local overrides under `%AppData%\ChiikawaDesktopPets\assets\usagi` and `...\momonga`. Invalid overrides fall back to embedded sprites.

See [the extension guide](docs/EXTENDING.md) for the character-prefixed sheets, new animation IDs, character registration, synchronized interaction rules and window climbing settings.

## Build, test and publish

Install a supported .NET 10 SDK, or use the workspace-local `.tools/dotnet/dotnet.exe` if present. Visual Studio must support .NET 10. Open `ChiikawaDesktopPets.sln` for all projects. The application has no third-party runtime packages.

```powershell
.\build-release.ps1
```

The script restores, builds Release, runs the dependency-free executable test suite, publishes **self-contained win-x64 as a compressed single file**, verifies bundled character definitions and sprites, and runs Windows integration checks. It reports the EXE size and rejects extra distribution files. Use `-SkipWindowsSmokeTest` on noninteractive build agents. Use `-OutputDirectory` to publish to a separate folder while a copy in `dist` is running. Select an SDK with `-DotNet 'C:\path\to\dotnet.exe'`.

Equivalent individual commands:

```powershell
dotnet restore ChiikawaDesktopPets.sln
dotnet build ChiikawaDesktopPets.sln -c Release --no-restore
dotnet run --project tests/ChiikawaDesktopPets.Tests -c Release --no-build
dotnet publish src/ChiikawaDesktopPets.Windows -c Release -r win-x64 --self-contained true -o dist
```

**The test project is an executable harness, not a VSTest/xUnit project.** Use the `dotnet run` command above; `dotnet test` is not the test command for this solution. This keeps build/test dependencies small and supplies deterministic pass/fail exit codes.

Optional framework-dependent alternative (requires the .NET 10 runtime):

```powershell
dotnet publish src/ChiikawaDesktopPets.Windows -c Release -r win-x64 --self-contained false -p:PublishTrimmed=false -p:PublishSingleFile=false -o artifacts/framework-dependent
```

The release uses trimming with source-generated JSON metadata, and embeds debug symbols rather than producing loose PDBs. Native CoreCLR libraries inside the single-file bundle are extracted by the .NET host to its per-user bundle cache (normally `%TEMP%\.net`); `DOTNET_BUNDLE_EXTRACT_BASE_DIR` can override that location. This is expected .NET behavior: one distribution file does not mean no runtime cache or user settings. No administrator-only installation or separate service is used. **A clean Windows installation has not yet been tested; full portability is not claimed.**

## Rendering decision

The application uses **one pet-sized `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` HWND per character**. Windows Imaging Component decodes RGBA PNGs once to premultiplied BGRA. Scaled/flipped frames are cached. `UpdateLayeredWindow` uploads only a small changed pet bitmap; position-only movement repositions its cached window surface. DWM composites the surfaces. There is no fullscreen software bitmap and no continuous GPU redraw of an entire desktop.

This is a **CPU bitmap / DWM-composited renderer, not a Direct2D GPU sprite renderer**. For two roughly 100px pets it is a simpler, reliable alternative, especially for native alpha-based hit testing. A correct fully GPU route would use a premultiplied-alpha composition swap chain plus DirectComposition, with a separate accurate input-region strategy; a normal HWND swap chain does not by itself supply per-pixel desktop transparency. That route adds graphics device recovery and interop complexity without a demonstrated benefit for this workload. A future many-pet version could justify it.

Native layered-window alpha hit testing lets fully transparent pixels fall through across processes. `WS_EX_TRANSPARENT` is intentionally absent because it would also disable dragging on the pets. `WM_NCHITTEST` provides a matching cached alpha test, and `WM_MOUSEACTIVATE` returns `MA_NOACTIVATE`. `HTTRANSPARENT` alone is not relied on for cross-process pass-through. Extremely faint edge alpha is removed from the render cache to avoid invisible input-catching fringes.

References: [Microsoft layered windows and hit testing](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features), [UpdateLayeredWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow), [DirectComposition HWND targets](https://learn.microsoft.com/en-us/windows/win32/api/dcomp/nf-dcomp-idcompositiondesktopdevice-createtargetforhwnd), [WIC premultiplied conversion](https://learn.microsoft.com/en-us/windows/win32/api/wincodec/nf-wincodec-iwicformatconverter-initialize), [.NET single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview).

## Architecture and behavior

* **Core:** platform-independent settings, animation timelines, seeded weighted behavior, fixed-step clock, foot-based swept collisions and moving platform attachment. Physics runs at 60 Hz with bounded catch-up; elapsed times over 250 ms are discarded after stalls/resume. Animation advances independently at 8–12 FPS (reduced in Eco).
* **Windows:** raw Win32 message loop, tray and settings controls, two overlay HWNDs, WIC, bitmap caches, event hooks and platform tracking. There is one coordinated simulation thread, not a thread per pet.
* **Tracking:** DWM visible frame bounds, visibility/minimization/cloaking filters, shell/tool/own-window exclusion, top-edge occlusion clipping in Z order. Geometry refreshes on relevant events with 50 ms coalescing and 2-second reconciliation, never unconditionally at rendering frequency. Usable monitor bottoms are fallback floors. Ordinary moves carry supported pets; very large moves release them to gravity rather than teleporting them.
* **Fullscreen:** foreground client bounds and monitor geometry plus shell notification state detect borderless/F11 and some exclusive modes. Pets hide and suspend within approximately 500 ms. Ordinary captioned maximized windows do not automatically pause pets. Driver-specific exclusive games remain a manual test item.
* **DPI/displays:** per-monitor-v2 awareness, physical screen coordinates, DPI-scaled size with rounded final bitmap positions, monitor work areas for taskbars and recovery when a pet leaves connected screens. Recovery bounds drag positions too.
* **Efficiency:** no per-frame sprite decode, no mouse polling except mouse events during a drag, no busy waits, no network requests, bounded frame cache/log files. Hidden/fullscreen/paused operation uses a 500 ms heartbeat without physics/animation. Standard coalesced Windows timers avoid globally raising timer resolution; actual FPS can be lower than mode caps.

## Validation and limitations

See [test results and manual checklist](docs/TESTING.md) and [performance measurement notes](docs/PERFORMANCE.md). Tested on the available Windows 10 x64 host, under a non-administrator token. Automated checks use real native HWNDs and the published EXE. Windows 11, mixed-DPI physical monitor changes, Explorer restart, lock/sleep, long-duration unattended operation and exclusive fullscreen games need broader manual coverage. Screenshot automation was unavailable for the live settings window in this session; accessibility inspection succeeded.

Useful diagnostics:

```powershell
.\dist\ChiikawaDesktopPets.exe --settings
.\dist\ChiikawaDesktopPets.exe --exit
.\dist\ChiikawaDesktopPets.exe --verify-resources C:\temp\resources.txt
.\dist\ChiikawaDesktopPets.exe --smoke-test C:\temp\smoke.txt
.\dist\ChiikawaDesktopPets.exe --data-dir C:\temp\pet-test --exit-after 60 --report C:\temp\run.json
```

Create the report's parent directory first. `--data-dir` isolates settings for development. `--exit` gracefully closes the running instance in this user's session. Diagnostic runs are local and do not upload telemetry.
