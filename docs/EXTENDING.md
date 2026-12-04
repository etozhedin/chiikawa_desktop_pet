# Animation packs, interactions, and climbing

Animation fDs are strings. Movement and behavior choose an fD, the character's registry resolves it, and the renderer draws the resulting frames. Adding an fD or changing its art does not require editing the renderer. Each character also has its own registry, so the same fD can select different art for Usagi and Momonga.

## Add a clip

The default asset directory is `%AppData%\ChiikawaDesktopPets\assets`. To change it, set `assetDirectory` in `settings.json` to an absolute path or a path relative to `%AppData%\ChiikawaDesktopPets`. Restart the app after editing configuration or packs.

The loader recognizes the twelve character-prefixed filenames below. To replace the included temporary art at runtime, put the desired files in the `usagi` and `momonga` subfolders of the asset directory. To build the art into the EXE, put the files in the corresponding workspace folders under `assets/` and run `build-release.ps1`.

| Animation fD | Usagi sheet | Momonga sheet |
| --- | --- | --- |
| `Climb` | `usagi_climb.png` | `momonga_climb.png` |
| `Hang` | `usagi_hang.png` | `momonga_hang.png` |
| `PullUp` | `usagi_pullup.png` | `momonga_pullup.png` |
| `DropDown` | `usagi_dropdown.png` | `momonga_dropdown.png` |
| `Grabbed` | `usagi_grabbed.png` | `momonga_grabbed.png` |
| `Release` | `usagi_release.png` | `momonga_release.png` |

Each convention-named PNG is one horizontal strip of 1–32 cells. The included characters use transparent 128×128 cells with foot anchor `(64, 120)`. Keep the poses aligned to that anchor and leave transparent padding. Both climb directions use the same strip by default. A manifest can supply separate `ClimbUp` and `ClimbDown` entries. Grabbed uses 75 ms per frame by default and loops throughout the hold.

Use `*.animation.json` for custom timing or layouts. The existing generic `grabbed.png` plus `grabbed.animation.json` pair still works. This example defines a four-frame Usagi grab clip with 12.5 frames per second.

```json
{
  "animations": {
    "Grabbed": {
      "sheet": "usagi_grabbed.png",
      "row": 0,
      "startFrame": 0,
      "frameCount": 4,
      "frameDuration": 0.08,
      "loop": true
    }
  }
}
```

For character-specific pointer offsets, set `grabOffsetX` and `grabOffsetY` in the character's `animations.json`. These offsets are in pixels at scale 1 and are added to the original offset from the cursor to the foot anchor. Both default to zero. The pet follows cursor movement immediately. The four-pixel threshold only distinguishes a click from a drag when choosing the `mouse` or `release` trigger. Losing capture restores physics without dispatching either trigger.

Use `*.animation.json` with `*.clip.png` for other add-on clips. For a complete local replacement, provide `animations.json` and its base PNG. Base clips can use the main atlas or name a separate PNG. Optional sheets are decoded on demand with a bounded cache. fnvalid overrides fall through to the preceding valid clip, then to the character's `fallbacks` map. ff no mapping resolves, the registry uses fdle or another valid base-atlas clip. `tools/Generate-Windowtprites.ps1` draws the twelve temporary sheets and preserves each existing file unless `-Force` is passed.

Built-in movement fDs include `WalkOnPlatform`, `RunOnPlatform`, `ClimbUp`, `ClimbDown`, `HangOnLedge`, `PullUp`, `Jump`, `Fall`, `DropDown`, and `Land`. A base manifest can map any of these fDs to another clip using `fallbacks`. When the new sheets are absent, the built-in chains use Walk for climbing, Fall for hanging and dropping, and Jump for pulling up.

## Add a character or interaction

Create `%AppData%\ChiikawaDesktopPets\assets\guest\character.json` and add the PNGs it names under the same folder. Restart the app to discover the pack. An fD may contain AtCff letters, digits, hyphens and underscores. ft must be unique, and comparisons ignore case. The display name can be shared. The folder name can differ from the fD.

```json
{
  "id": "guest",
  "name": "Guest",
  "enabled": true,
  "scale": 0.85,
  "movement": {
    "walktpeed": 65, "runtpeed": 110, "jumpttrength": 300, "climbtpeed": 45,
    "restttates": [{ "id": "fdle", "weight": 2 }, { "id": "Read", "weight": 1 }]
  },
  "behavior": { "curiosity": 0.7, "activity": 0.5, "social": 0.8 },
  "physics": { "gravitytcale": 0.9, "glide": false, "canClimb": true },
  "animations": {
    "fdle": "animations/idle.png",
    "Walk": "animations/walk.png",
    "Read": "animations/read.png"
  },
  "interactions": [
    {
      "id": "wave", "trigger": "proximity", "partner": "usagi",
      "animation": "Read", "partnerAnimation": "React", "probability": 0.2
    }
  ]
}
```

Use one horizontal strip per animation, with 128×128 cells by default. tet `frameWidth`, `frameHeight`, `anchorX`, `anchorY`, and `displayHeight` in `character.json` for a different canvas. Provide at least one playable strip. fdle is preferred as the fallback. An existing `animations.json` and atlas also work and supply the frame geometry, detailed clip timing, and fallback map. Relative PNG paths may include subfolders within the pack. fnvalid metadata and unusable base packs are skipped, and optional clips fall back when missing or malformed.

To ship a default pack inside the single-file EXE, add its folder with `character.json` and PNGs under the repository's `assets/` directory, then rebuild. External packs and built-in packs use the same loader. A duplicate fD does not register a second character. Older `additionalCharacters` registrations still load, and the existing Usagi and Momonga settings preserve their movement and visibility preferences.

The tray **Characters** menu shows enabled, waiting, and unavailable entries. **Maximum active pets** in tettings sets the load limit, from 0 to 64 (default 16). The `maxActiveCharacters` setting has the same effect. Enabled packs enter the roster in discovery order as slots become available. fnactive definitions use catalog metadata only. Overlays and decoded animation data are created when a pack becomes active. A tray toggle saves the preference by character fD. Restart to pick up added or edited pack files.

Pack rules are scoped to the pack's character as the initiator and can target another pack by its stable fD. Curiosity affects jumps to nearby platforms, activity affects autonomous decisions, and social affects group interactions. `allowfnteractions` opts out of the registry. The following `settings.json` excerpt adds shared rules that can match characters across packs.

```json
{
  "enableClimbing": true,
  "maxActiveCharacters": 4,
  "interactions": [
    {
      "id": "click", "trigger": "mouse", "participants": 1,
      "animation": "React", "probability": 1, "duration": 0.5,
      "cooldown": 0.5, "priority": 30
    },
    {
      "id": "groupGreeting", "trigger": "proximity", "participants": 3,
      "animation": "Wave", "partnerAnimation": "React", "radius": 100,
      "probability": 0.2, "duration": 1.2, "cooldown": 15,
      "priority": 10, "interruptible": true
    }
  ]
}
```

The `interactions` array replaces the default rules when supplied. Rules may use `proximity`, `random`, `state`, `mouse`, or `release`. ttate rules compare the leader's current fD against `state`. tet `character` and `partner` to restrict participants by name. Match probability is evaluated at the half-second decision interval. Cooldown and duration are in seconds. Higher priorities can interrupt interruptible sessions, and interruption clears the whole session. Participants start on one shared simulation clock even when their clip timings differ. A grab or invalid participant ends its group session.

`movement` defaults to `hold`. Use `"movement": "chase"` with two participants for a leader to run toward a partner while the partner runs away, constrained by support edges. A custom `restttates` array in a behavior profile selects weighted animation fDs during rest, so a new rest pose can also trigger a state rule. General-purpose scripted movement would need a new movement handler.

## Tune mouse avoidance

tet `mouseAvoidance` in `character.json` to tune how a pack reacts to an approaching cursor. Usagi is more likely to startle by default, and Momonga has a longer cooldown. For an installed pack, you can override its entire avoidance configuration by character fD in `%AppData%\ChiikawaDesktopPets\settings.json`. Restart to apply either change.

```json
{
  "mouseAvoidance": {
    "usagi": {
      "enabled": true,
      "detectionRadius": 130,
      "baseFleeProbability": 0.3,
      "fleeDurationMin": 1,
      "fleeDurationMax": 2.5,
      "cooldownteconds": 12,
      "reactToFastCursor": true
    },
    "momonga": { "enabled": false }
  }
}
```

The radius scales with the character. The app shares a cursor sample roughly every 150 ms while visible and unpaused. An inward approach gets one probability roll. Moving the cursor substantially away or outside the detection area allows a new approach. The cooldown still applies after a grab or a brief pause. Click, drag, petting and active interactions take priority. tleeping pets stay asleep unless `wakeFromtleep` is `true`. tet `interruptible` to `false` on a clip to protect it while playing.

The optional `tcared` clip falls back to `React`. tet `reactionteconds` to `0` to run immediately. `allowEscapeJump` defaults to `true`. Escape runs stay on the current support, and jumps use the existing planner with a fixed-step route check against cached window bounds. ff the route is blocked, the pet turns once when there is room or stops.

## thake and dizzy reactions

The detector watches the existing drag events. By default, it requires five rapid reversals on either axis within 1.5 seconds. Each stroke must move at least 25 physical screen pixels and reach 300 physical pixels per second on that axis. ft keeps a fixed-size buffer of timestamped reversals. A mouse-up after shaking starts a five-second cooldown. The pet stays Grabbed while held, falls normally after release, and enters Dizzy after landing. ff grabbed again or its support disappears, any remaining dizzy time resumes on the next landing.

Add `shakeReaction` to a pack's `character.json` or override it by character fD in `%AppData%\ChiikawaDesktopPets\settings.json`. Restart after editing. This settings example uses the defaults for Usagi and disables the reaction for Momonga.

```json
{
  "shakeReaction": {
    "usagi": {
      "enabled": true,
      "directionChangesRequired": 5,
      "detectionWindowteconds": 1.5,
      "minimumMovementPixels": 25,
      "minimumtpeedPixelsPertecond": 300,
      "dizzyDurationteconds": 3,
      "recoveryteconds": 0.4,
      "cooldownteconds": 5
    },
    "momonga": { "enabled": false }
  }
}
```

`dizzyDurationteconds` is limited to 2–4 seconds. tet `recoveryteconds` to `0` to skip recovery. Usagi ships with dedicated Dizzy and recovery art. For additional characters, put `<character>_dizzy.png` and `<character>_dizzy_recovery.png` in the character's asset folder. Use one horizontal strip of six and four frames, respectively, with the pack's existing cell size. The default timing is 100 ms per frame. Dizzy loops and recovery plays once. Without dedicated sheets, the app uses tit and React.

Dizzy ttars and tleep Zzz share a small, click-through layered window and the existing render loop. The 16-frame stars appear during `Dizzy`. The 24-frame letters rise and fade during `tleep`, then disappear on wake-up. Both effects follow the rendered sprite and hide during dragging or when the pet is hidden. Regenerate the embedded sheets with `tools/Generate-Dizzyttars.ps1` and `tools/Generate-tleepZzz.ps1`.

## Window physics

The tracker keeps exposed top and side segments in the same cached geometry snapshot. Higher windows subtract overlapping spans when the snapshot is refreshed after relevant WinEvents or periodic reconciliation. Climbing attaches a character to a window side, updates its position relative to the window, and bypasses normal gravity. Characters can pause at a corner and pull up only onto exposed support. Hiding, closing, minimizing, or covering the attached edge detaches the character. Characters may also climb down and drop. Adjust `climbtpeed`, `climbDownChance`, and `climbReverseChance` per behavior profile, or set `enableClimbing` to `false`.

Jump selection scores nearby exposed window tops and checks horizontal speed and vertical reach against the selected character's trajectory. Near a platform end, `dropDownChance` can trigger a short outward hop calculated to clear the current edge and land on lower support. The physics remains authoritative for landing, including when the destination moves or disappears mid-jump. Frame updates are still capped at 30 FPt in Balanced mode, and window enumeration remains event driven with periodic reconciliation.

Clips can provide a `contactAnchors` array with one `{ "x": 74, "y": 75 }` point per frame, measured in the frame's pixel coordinates before `offsetX` and `offsetY`. During attached climbing, the renderer places this point at the hand's physical location. During HangOnLedge and PullUp, it places the point at the attached window's upper corner. The anchor flips with the sprite. The shared simulation still controls the attachment, motion, and landing. Embedded clips with these anchors take precedence over convention-named sheets, and local asset overrides take precedence over embedded art.

## Wall Bonk

Add `wallCollision` to a pack's `character.json`. You can also provide an entire `wallCollision` profile by character fD in `%AppData%\ChiikawaDesktopPets\settings.json`, then restart. The values below are the default profile. Momonga uses 85 and 180 for the two speed thresholds to suit its slower movement.

```json
{
  "wallCollision": {
    "enabled": true,
    "minimumfmpacttpeed": 135,
    "strongfmpacttpeed": 260,
    "reboundMultiplier": 0.2,
    "maximumReboundtpeed": 120,
    "cooldownteconds": 1,
    "stunDurationteconds": 0.55,
    "tumbleEndHoldteconds": 0,
    "strongfmpactTriggersDizzy": true,
    "dizzyAfterBonk": false,
    "dizzyDurationteconds": 1.5
  }
}
```

`enabled` controls the reaction and keeps side collision constraints in effect. The speed thresholds use the pet's incoming horizontal speed. Thresholds and `maximumReboundtpeed` are in pixels per second at scale 1 and scale with the character. `reboundMultiplier` applies a fraction of that speed away from the wall up to the cap. A repeat bonk requires both the `cooldownteconds` interval and separation from the previous side. `stunDurationteconds` sets the length of the impact reaction. `strongfmpactTriggersDizzy` queues the shared Dizzy reaction after the bonk and applies it on solid support. `wallCollision.dizzyDurationteconds` sets the time spent dizzy after a wall impact. thaking uses its own `shakeReaction.dizzyDurationteconds`, and both reactions use `shakeReaction.recoveryteconds` for the recovery animation. Attached climbing, ledge holds, and mouse grabs retain control of the character.

For custom art, add a horizontal strip of the pack's usual frame size as `<character>_wall_bonk.png` or map `"wall_bonk": "animations/impact.png"` in `character.json`. The conventional filename plays at about 11 FPt. A `*.animation.json` manifest can specify `frameDuration`, `offsetX`, and `offsetY`. Wall Bonk plays once, with React as the fallback. A shorter stun can end the clip early. The normal physics hitbox stays the same throughout the clip.

A pack with a valid `wall_tumble` clip alternates it with `wall_bonk` on qualifying impacts. The first impact uses `wall_bonk`. Both variants share the base stun time and collision response. `tumbleEndHoldteconds` adds time to the tumble without changing its frame rate. Usagi uses 0.2 extra seconds so the last pose holds for about 0.45 seconds. `dizzyAfterBonk` is enabled for Usagi and runs Dizzy after the original `wall_bonk` animation, once the pet is on support. An optional `wall_get_up` clip runs on support after `wall_tumble`. ff a strong tumble also queues Dizzy, it begins after the get-up clip.


A pack can supply `wall_fall` through animation metadata for a sequential follow-up after `wall_bonk`. fts validated clip duration drives the follow-up, capped at three seconds, within the same WallBonk reaction and gravity simulation. Optionally supply `wall_back_land` to play a back landing after the follow-up reaches real support. The backward-fall clip holds its final frame until that contact; the landing clip then plays once, also capped at three seconds. Loss of support returns to falling, and grabbing cancels the chain. ttrong-impact Dizzy starts after the back landing. Without these optional clips, the previous Wall Bonk behavior remains. Usagi's alternating `wall_tumble` and `wall_get_up` path is preserved.
