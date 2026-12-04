# Sprite format and artwork pipeline

Put Usagi source artwork in `assets/usagi/source/` with short action names such as `idle.png`, `run.png`, and `wall-bonk.png`. Keep packed sprites and manifests in `assets/usagi/`. Source subfolders are excluded from the EXE. The packed strips listed in a manifest use names such as `tumble.clip.png`; automatically discovered strips use the existing character-prefix convention, such as `usagi_grabbed.png`.

Open `assets/preview.html` in a browser to play each packed animation, flip direction, and compare light/checkerboard and dark backgrounds. Regenerate it with `tools/Build-SpritePreview.ps1` after changing the manifests or sheets. This development preview is not part of the desktop app and is not embedded in its EXE.

To rebuild all built-in character art with consistent head scale, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Normalize-PetSprites.ps1`. It repacks from the source PNGs, then applies the per-frame measurements in `tools/PetHeadMeasurements.json`. Each row entry contains the target head span (one value for the row or one per pose) and the measured spans in atlas pixels. Targets account for perspective and intentional squash. It scales each full pose around the foot, wall, or ledge contact and limits scaling to the frame bounds. Update the corresponding measurements after replacing artwork, then run the full repack to regenerate the normalized sheets and preview.

## Supplied Usagi sheets

The current importer understands the eight supplied files by action name, including the 4×2 running sheet and 3-frame falling/landing sheets:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1
.\build-release.ps1
```

The importer uses Windows' built-in development-time drawing APIs. It does **not** generate or repaint the character. It crops transparent padding, preserves alpha, uses a single scale per animation, aligns frame centers and feet, and produces `assets/usagi/sprites.png`, `animations.json`, and `import-report.txt`. It leaves the originals untouched. The atlas has 128×128 cells, 8 columns and 10 rows. Frame counts can differ by row; unused cells are transparent. Run has eight frames, Fall/Land three, most other actions four. Walk reuses Run at 8 FPS until a walk sheet is supplied; Dragged holds Fall's final frame. Supplied art differs slightly in proportions between source sheets; packing cannot eliminate drawn differences.

To pack the eight newer Usagi action sheets, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1 -ActionsOnly
.\tools\Build-SpritePreview.ps1
.\build-release.ps1
```

This mode writes the standalone `usagi_*.png` strips for Climb (6), Hang (4), PullUp (4), DropDown (3), Grabbed (6), Release (3), Dizzy (6), and Dizzy Recovery (4). It leaves the base atlas, base manifest, source sheets, and Momonga assets intact.

`source/climb.png` is the active six-frame sheet. Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1 -ClimbOnly` to pack it with the lowest foot touching the window edge at column 94. `climb.animation.json` sets one cycle per 36 logical pixels of ascent and reverses the same frames on descent. The previous sheet is in `source/climb-original.png`.

The six poses in `source/grab-alt.png` supply `GrabbedAlternate`. Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1 -GrabAlternateOnly` to repack the sheet. When a character defines `GrabbedAlternate`, its first pickup uses `Grabbed` and each new pickup switches clips. The selected clip loops until release.

`source/grab-shake.png` and `source/grab-alt-shake.png` supply the six-frame `GrabbedShake` and `GrabbedAlternateShake` clips. Repack them with `tools/Import-UsagiSprites.ps1 -GrabShakeOnly` and `tools/Import-UsagiSprites.ps1 -GrabAlternateShakeOnly`, respectively. After two rapid reversals on one axis, the corresponding shake clip plays until the mouse motion settles.

`source/wall-bonk.png` is the 1536×1024 source with six 512×512 cells in a 3×2 grid. Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1 -WallBonkOnly` to pack it in row order as the 768×128 `usagi_wall_bonk.png` runtime strip. The first two poses face the collision boundary, and the strip shares the existing foot anchor and horizontal flip. The EXE embeds the packed strip. The local preview lists it as **Wall Bonk**.

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-UsagiSprites.ps1 -MotionOnly` to repack the supplied motion sheets. `motion.animation.json` registers **Window Drop** for an intentional hop off a window, **Wall Tumble** as the alternate Wall Bonk reaction, and **Wall Get Up** for standing up on support after a tumble. The four-frame drop and tumble and the five-frame get-up play once at 10 FPS. The packer splits the tumble at its transparent gutters because the artwork is unevenly spaced.

Momonga's supplied movement sheets are in `assets/momonga/source` as `idle.png`, `walk.png`, `run.png`, `jump.png`, `fall.png`, `land.png`, `sit.png`, `sleep.png`, and `react.png`. Repack them with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-MomongaSprites.ps1`. They produce `movement.clip.png` with four Idle and Sleep frames at 8 FPS, six Walk frames at 10 FPS, eight Run frames at 12 FPS, four Jump, Fall, and React frames at 10 FPS, three Land frames at 12 FPS, and four looping Sit frames at 10 FPS. Sleep loops with the shared Zzz effect. Jump, Fall, and React play once, and Fall holds its final pose until landing. `tools/Generate-Placeholders.ps1` exists for development recovery and refuses to overwrite without `-Force`.

Pack `source/drop.png`, `source/grab.png`, and `source/release.png` with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-MomongaSprites.ps1 -ActionsOnly`. They produce `momonga_dropdown.png` (three frames), `momonga_grabbed.png` (six frames), and `momonga_release.png` (three frames). DropDown supplies the WindowDrop fallback for deliberate hops off a window. Grabbed loops while the mouse is held. Release plays once through the existing mouse-release interaction.

Momonga's `source/dizzy.png` and `source/dizzy-alt.png` are separate six-frame Dizzy cycles; `source/dizzy-recovery.png` is the shared four-frame recovery. Repack with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-MomongaSprites.ps1 -DizzyOnly`. The outputs are `momonga_dizzy.png`, `dizzy-alt.clip.png`, `momonga_dizzy_recovery.png`, and `dizzy.animation.json`. The two cycles alternate between dizzy episodes and stay selected during a re-grab or loss of support. Both loop at 10 FPS with the existing stars effect; recovery plays once at 10 FPS. Characters may supply the optional `DizzyAlternate` identifier; without it they keep their normal Dizzy clip.

Momonga's `source/wall-bonk.png`, `source/wall-fall.png`, `source/back-land.png`, and `source/get-up.png` supply the sequential collision reaction. Repack with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-MomongaSprites.ps1 -WallOnly`. The outputs are `momonga_wall_bonk.png` (six frames at about 11 FPS), `wall-fall.clip.png` (four frames at 10 FPS), `back-land.clip.png` (four frames at 10 FPS), `get-up.clip.png` (five frames at 10 FPS), and `wall.animation.json`. The 90-pixel width limit retains the wide tail inside every cell and aligns the impact face with the fixed collision boundary. All clips play once. The last backward-fall frame holds until real support is reached; Back Land then plays on that support, followed by Get Up. A strong impact can enter the existing Dizzy reaction afterward. Ordinary jump and landing artwork stays separate.

Momonga's `source/climb.png` contains a six-frame side-climbing cycle in a 3×2 grid. Pack it with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Import-MomongaClimb.ps1`. This produces `momonga_climb.png` and `climb.animation.json`, with per-frame lower-foot alignment for Climb, ClimbUp, and ClimbDown. The foot overlaps the wall by 1.25 atlas pixels to avoid a filtering gap. Foot regions exclude the lower tail; vertical hand-height timing stays unchanged. One cycle follows 30 logical pixels of travel; descent reverses the poses and flipping mirrors the contacts. The original four-pose ledge sequence is preserved as `source/corner.png` and packed separately into `climb.clip.png` and `corner.animation.json`. Its first pose supplies ledge hanging; PullUp uses the remaining three poses over the existing 0.6-second physical pull-up. Corner contacts keep the gripping paws against the top and place the final feet on it. Use `-SideOnly` to repack only the six-frame cycle.

## Runtime contract

Each character folder contains:

```text
sprites.png        transparent RGBA atlas
animations.json    cell dimensions, foot anchor, size and clips
```

Example excerpt (the real manifest must include every state):

```json
{
  "sheet": "sprites.png",
  "frameWidth": 128,
  "frameHeight": 128,
  "anchorX": 64,
  "anchorY": 120,
  "displayHeight": 110,
  "animations": {
    "Idle": { "row": 0, "startFrame": 0, "frameCount": 4, "frameDuration": 0.125, "loop": true, "offsetX": 0, "offsetY": 0 },
    "Walk": { "row": 1, "startFrame": 0, "frameCount": 8, "frameDuration": 0.125, "loop": true, "offsetX": 0, "offsetY": 0 }
  }
}
```

The base atlas needs at least one usable clip. Include **Idle** as the general fallback. Existing art provides Walk, Run, Jump, Fall, Land, Sit, Sleep, React, and Dragged. IDs are extensible, including the new Grabbed and window climbing states. Each clip occupies one horizontal atlas row and contains 1–32 frames. `startFrame` is a column, `row` is zero-based, and `frameDuration` is in seconds. Nonlooping clips hold the last frame until the simulation changes state. Offsets shift the artwork relative to the anchor. Leave enough canvas padding. Horizontal flipping uses the same anchor. See the [extension guide](../docs/EXTENDING.md) for separate `grabbed.png` sheets and other optional clips.

`displayHeight` is the complete canvas height at 100% DPI and scale 1; Usagi's approximately 110-pixel content within a 128-pixel cell appears about 95 pixels tall with displayHeight 110. Keep feet at `(anchorX, anchorY)` for every grounded pose. Jump/fall motion is produced by physics, so do not encode large vertical translation in those frames. Leave transparent room above ears and around motion arcs. Face right in side-view source art; the app flips for leftward travel. No text, grid borders, background or baked checkerboard.

Limits: frame dimensions 16–1024, atlas sides at most 4096, atlas at most 8 megapixels, local PNG at most 16 MiB. The importer produces a much smaller atlas to keep decoding and caches economical. Alpha and dimensions are verified by the release script.

## Local replacement without rebuilding

Copy a complete validated pair to:

```text
%AppData%\ChiikawaDesktopPets\assets\usagi\sprites.png
%AppData%\ChiikawaDesktopPets\assets\usagi\animations.json
%AppData%\ChiikawaDesktopPets\assets\momonga\sprites.png
%AppData%\ChiikawaDesktopPets\assets\momonga\animations.json
```

Restart the app. Invalid or incomplete overrides are logged and the embedded atlas remains available. Remove the override pair to return to embedded art. To distribute a new single EXE, replace the repository's packed pair and rerun `build-release.ps1`; the animation engine needs no code changes.
