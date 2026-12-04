# Measured performance

The mouse-avoidance build is **12,596,018 bytes (12.01 MiB)**. A short Balanced background sample after a four-second warm-up used **49.1–51.4 MiB** and **1.08% of one logical core** over 10.1 seconds. The full run recorded 380 timer ticks and 11 cached geometry refreshes over 18 seconds and exited normally. Balanced still caps rendering at 30 FPS. This sample measures overall process cost on the test desktop. It does not isolate the cost of cursor sampling or measure repeated escape jumps.

The advanced grab and window physics release is **12,523,224 bytes (11.94 MiB)**. A 15-second Balanced sample after warm-up used **49.4–53.1 MiB** and approximately **0.93% of one logical core** (0.046% of the 20-logical-processor host). Its 25-second run recorded 529 timer ticks, 59 cached geometry refreshes, and a pet in `ClimbUp` at exit. Eco used 48.6–51.1 MiB and Active used 48.4–50.9 MiB. All three exited cleanly. The sample reflects the window events present during this run. The earlier samples below describe previous releases.

The window-climbing and animation-pack release is **12,155,591 bytes (11.59 MiB)**. A follow-up run on the same Windows 10 host warmed up for 8 seconds and sampled for 18 seconds per mode. Balanced used **48.7–53.3 MiB** and approximately **0.26% of one logical core**. Its 29-second run recorded 613 timer ticks and 17 geometry scans. Eco used 48.9–50.9 MiB and Active used 49.1–52.5 MiB. All three exited cleanly. These short runs measure default two-pet background operation. They do not isolate climbing, saturate the window tracker, or establish scaling at the configured character limit. The longer samples below describe the preceding release.

Measured on the available Windows 10 x64 build 19045 host, with 20 logical processors. The final **trimmed, compressed, self-contained** EXE contains supplied Usagi art and temporary Momonga art. File size: **12,075,216 bytes (11.52 MiB)**.

## Reproducible background measurements

Close existing pet instances, then run:

```powershell
.\tools\Measure-Performance.ps1
```

The script starts a fresh native process for each mode with isolated settings, disables fullscreen pausing for the measurement, warms up for 10 seconds, samples for 30 seconds and waits for graceful exit. The settings window is closed and UI automation is not attached. Both characters simulate and animate independently. The observed desktop had one usable monitor and two cached platform segments. Results are stored locally in `artifacts/performance-final.json` and `artifacts/profile-*/`.

| Mode | Sample duration | CPU as % of one logical core | CPU divided by 20 logical processors | Sampled working set |
| --- | ---: | ---: | ---: | ---: |
| Eco | 30.37 s | 0.051% | 0.0026% | 47.8–50.5 MiB |
| Balanced | 30.28 s | 0.103% | 0.0052% | 47.9–51.9 MiB |
| Active | approximately 30 s | 0.206% | 0.0103% | 48.3–52.7 MiB |

These are **short mixed-activity background samples**, not guaranteed limits or separately controlled idle/active workloads. Process CPU time is quantized, especially noticeable in short low-CPU samples. The per-core number is included so a many-core host does not obscure CPU cost. Working-set samples exclude initial bundle extraction and do not establish an hours-long upper bound. Balanced's final exit report was about 53.9 MiB, with 270 process handles. GPU utilization was not measured. Physical mixed-DPI displays, games and rapid window movement need further measurement.

Each mode exited with code 0 and left no test pet process. Reports record elapsed time, timer ticks, platform scans, bitmap uploads, memory, handles and final character states. The 43-second Balanced run performed 24 scans, rather than scanning on every render tick. Standard Windows timer coalescing produced approximately 21 simulation/render opportunities per second in Balanced on this host (mode cap 30); Eco was about 13. Mode limits are maxima, not promised frame rates. Global timer resolution is not raised for this background app.

## Optimization and comparison limits

The first untrimmed bundle was roughly 36.5 MiB after original upload files were excluded. Its observed background working set was around 80–81 MiB. Full trimming and source-generated JSON serialization reduced the final EXE to 11.52 MiB and the short background working set to roughly 48–53 MiB. Runtime verification covers decoding all embedded animations and JSON serialization/deserialization from the exact trimmed EXE.

An instrumented run with Settings open and screenshot/accessibility automation attached reached 58.6–61.1 MiB and consumed about 0.54% machine CPU. It is not comparable to the clean background measurements above. Screenshot capture timed out, and the capture/provider threads are a confounding factor. Opening settings and diagnostics incurs work beyond the background companion workload.

Implemented controls include cached premultiplied frames, WIC decode once, bitmap upload only when the frame/facing changes, position-only HWND updates, bounded caches, fixed simulation steps, discarded large elapsed time, event-coalesced geometry and two-second reconciliation, and no physics/animation when hidden, paused or fullscreen. No per-character OS thread, busy-wait loop, per-frame LINQ, software desktop-sized surface, network polling, or audio subsystem is used.

Further profiling should use several-minute warmed-up samples, explicit idle versus continuous movement, GDI/USER counters, GPU engine counters and an hours-long leak soak. A larger number of pets could justify a DirectComposition renderer; it is not implemented in this release.
