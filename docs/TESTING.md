# Validation record and manual smoke checklist

Test host: Windows 10 22H2, build 19045, x64; .NET SDK 10.0.404. Native app launch was checked under a non-administrator token. Clean-machine/Windows 11 coverage is not implied.

## Automated core tests

Run `dotnet run --project tests/ChiikawaDesktopPets.Tests -c Release`.

The 95 tests cover physics, deterministic simulation, settings, animation playback, group interactions, and mouse avoidance. Climb playback tests verify vertical travel, reversed descent, and valid per-frame corner anchors. Shake tests cover reversals, jitter, animation timing, release, landing, and recovery. Wall Bonk tests cover light contact, fast running and jumping, upper corners, rebound, gravity, cooldown and separation, grabbing and existing ledge states, independent reactions on both faces, and alternating Dizzy and get-up recovery paths. Follow-up wall falls are tested with grounded and airborne impacts, early and late landing, strong-impact dizziness, disappearing landing support, and grab interruption.

## Published Windows EXE checks

`build-release.ps1` runs both verification commands against the self-contained EXE:

* `--verify-resources`: embedded PNGs decode through WIC; both visible and transparent pixels exist; all ten states and bounds validate; icon/default settings exist.
* `--smoke-test`: monitor enumeration; actual HWND top detection; supported character follows a moved real window; minimized/hidden windows excluded; unsupported character falls; swept landing on DWM bounds; native visible-alpha hit and transparent-alpha pass-through via `WindowFromPoint`; drag capture/release via messages sent to the test's own HWND; all states/flips render; hide and HWND teardown work.

The Windows integration test passed **145 assertions**, plus resource checks. It exercises climbing, Wall Bonk, intentional window jumps, and grab release on real window geometry. On both real window sides, Momonga renders six impact frames followed by four backward-fall frames while gravity continues, waits for actual support, then renders four Back Land frames and five Get Up frames before returning to Idle. Missing follow-up artwork retains the existing fallback behavior. Momonga's deliberate hops resolve to the supplied DropDown strip rather than ordinary Fall; her embedded DropDown, Grabbed, and Release strips load with inferred frame counts. It verifies Usagi's lower-foot contact, visible lower-foot contact in all six Momonga side-climbing poses in both travel directions on both window edges, and Momonga's separate gripping paws, intermediate pull-up poses, and final feet position against both upper corners. It also checks local climb overrides, 1.5 seconds of Dizzy after the first impact, the longer tumble pose, five get-up frames, and the four forward-fall frames in Eco mode. Momonga's two Dizzy cycles alternate between episodes, survive re-grabs and lost support without switching variants, and render all four recovery frames before returning to Idle. Characters lacking the optional alternate clip retain their usual Dizzy art. Dizzy Stars and Sleep Zzz both animate, follow the pet and pass native hit testing. Native mouse messages verify both distinct shake clips, the return to the corresponding grab after the mouse stops, and the transition to Dizzy after release. Manual testing with different mice and DPI settings is still needed to judge shake sensitivity. Logs are in `artifacts/embedded-resources.txt` and `artifacts/windows-smoke.txt`.

A native application run also produced live physics/animation activity, cached platform scans and a diagnostic report, and `--exit` terminated its process. Settings controls and the Balanced/Eco selector were read/changed through accessibility; screenshot capture timed out and pointer-click geometry was unavailable in that tool. Saving through that UI was not established by that attempt. JSON save/load is covered by the core tests. Do not interpret those results as a completed visual/manual checklist.

## Manual checklist — outstanding unless marked during a future session

1. Launch by double-clicking the EXE from Explorer. Verify Usagi and Momonga are visible, backgrounds are transparent, no taskbar button appears and focus stays in the current application.
2. Click through transparent space inside each pet's bounding rectangle to a different process's app. Drag visible pixels in each direction, outside the original HWND, across monitors; release and verify no focus theft or underlying-window drag. Cancel capture with Alt+Tab and confirm recovery.
3. Drag a pet above a nonmaximized browser/Notepad window. It lands with feet on the visible DWM top edge. Walk off either side, jump to another reachable top and land. Check overlapping windows expose only uncovered top segments.
4. Move and resize that window slowly and rapidly. Minimize, restore, maximize and close it. Pets follow practical moves and fall after support disappears; large jumps should not teleport them.
5. Exercise every tray menu command: show/hide, pause/resume, all modes, each pet visibility, settings, recover and Exit. No companion processes remain after Exit. Relaunch twice and confirm one instance, with the second invocation opening Settings.
6. Save each mode and a size/speed change, restart, and verify persistence. Corrupt settings JSON and relaunch to verify defaults. Confirm startup remains disabled unless checked explicitly. If testing startup, disable it afterward.
7. Test 100%, 125%, 150% and 200% DPI across two physical monitors, including negative desktop coordinates. Change resolution, taskbar edge, auto-hide, primary monitor and disconnect a display. Pets recover visibly and retain aligned feet.
8. Exercise browser F11, a borderless game and an exclusive fullscreen game. Pets hide and stop simulation, restore after focus changes, and continue normally with fullscreen pausing disabled. Ordinary maximized apps should remain pet platforms.
9. Sleep/resume, lock/unlock, disconnect/reconnect Remote Desktop if applicable, and restart Explorer. No accumulated physics jump; tray icon returns; timers/hit testing continue working.
10. Test missing/corrupt custom PNG/JSON, all animation states at each size, left/right flips, ears/tails at frame borders and stable feet. Check Walk/Dragged replacement art when supplied.
11. Run for several hours. Record CPU, private/working set, GDI/USER handles and GPU utilization, including mostly idle, frequently moving windows and paused/fullscreen. Compare equivalent warmed-up runs.
12. Copy **only** `dist/ChiikawaDesktopPets.exe` to a clean Windows 10/11 x64 account with no .NET installed. Confirm initial runtime extraction, resources, settings, fullscreen, tray and clean Exit. An unsigned binary may be subject to normal Windows reputation prompts; sign releases for distribution.
