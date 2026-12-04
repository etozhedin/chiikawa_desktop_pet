using ChiikawaDesktopPets.Core;
using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Overlay;
using ChiikawaDesktopPets.Windows.Rendering;
using ChiikawaDesktopPets.Windows.WindowTracking;
using ChiikawaDesktopPets.Windows.Application;

namespace ChiikawaDesktopPets.Windows.Diagnostics;

internal static class WindowsSmokeTest
{
    private sealed class Fixture : NativeWindow
    {
        public Fixture(WorldRect workArea)
        {
            Create("Chiikawa automated test platform", 0, 0x00cf0000, (int)(workArea.Left + workArea.Width * .1),
                (int)(workArea.Top + workArea.Height * .28), (int)Math.Min(680, workArea.Width * .65),
                (int)Math.Min(360, workArea.Height * .5));
            Show();
        }

        public void Show()
        {
            Win32.ShowWindow(Handle, 4);
            // A hidden process launch can override the first ShowWindow call.
            Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | 0x40);
        }
    }
    public static int Run(string report)
    {
        var lines = new List<string>();
        void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); lines.Add("PASS " + label); }
        try
        {
            using var tracker = new WindowTracker { OwnWindowsOnlyForTest = true };
            tracker.Refresh(0, false, true);
            Check(tracker.WorkAreas.Count > 0, "monitor work areas enumerated");
            var work = tracker.WorkAreas[0];
            using var fixture = new Fixture(work);
            void Refresh() { Thread.Sleep(70); tracker.Refresh(0, true, true); }
            Platform? Find() { foreach (var p in tracker.Platforms) if (p.Id == fixture.Handle.ToInt64()) return p; return null; }
            Refresh();
            if (Find() is null)
            {
                Win32.GetWindowRect(fixture.Handle, out var bounds);
                var result = Win32.DwmGetWindowAttribute(fixture.Handle, 9, out var extended, 16);
                Win32.DwmGetIntAttribute(fixture.Handle, 14, out var cloaked, 4);
                lines.Add($"Fixture diagnostics: visible={Win32.IsWindowVisible(fixture.Handle)}, iconic={Win32.IsIconic(fixture.Handle)}, " +
                    $"rect=({bounds.Left}, {bounds.Top}, {bounds.Right}, {bounds.Bottom}), workArea={work}, cloaked={cloaked}, " +
                    $"DWM={result} ({extended.Left}, {extended.Top}, {extended.Right}, {extended.Bottom})");
            }
            Check(Find() is not null, "real HWND visible top is a platform");
            var original = Find()!.Value;
            var pet = new Character("Usagi", 1) { X = original.Left + 140, Y = original.Top, Grounded = true, Support = original };
            Win32.SetWindowPos(fixture.Handle, 0, (int)(work.Left + work.Width * .1) + 30,
                (int)(work.Top + work.Height * .28) + 20, 0, 0, 1 | 4 | 0x10); Refresh();
            var moved = Find()!.Value; PhysicsEngine.Step(pet, tracker.Platforms, 1100, .01);
            Check(Math.Abs(pet.X - (original.Left + 140 + moved.OriginX - original.OriginX)) < .1 && Math.Abs(pet.Y - moved.Top) < .1, "pet follows actual moving HWND geometry");
            Win32.ShowWindow(fixture.Handle, 6); Refresh(); Check(Find() is null, "minimized HWND excluded");
            PhysicsEngine.Step(pet, tracker.Platforms, 1100, .02); Check(!pet.Grounded, "minimization releases supported pet");
            fixture.Show(); Refresh();
            Win32.ShowWindow(fixture.Handle, 0); Refresh(); Check(Find() is null, "hidden HWND excluded");
            fixture.Show(); Refresh();
            var platform = Find()!.Value;
            var edge = tracker.Edges.First(e => e.WindowId == platform.Id && e.LeftSide && Math.Abs(e.Top - platform.Top) < 3);
            var climber = new Character("Climber", 2) { X = edge.X - 10, Y = edge.Top + 65 };
            Check(ClimbingSystem.Attach(climber, edge), "visible HWND side supports climbing");
            for (int i = 0; i < 180 && !climber.Grounded; i++) ClimbingSystem.Step(climber, tracker.Edges, tracker.Platforms, FixedStepClock.Step);
            Check(climber.Grounded && climber.Support?.Id == platform.Id, "climber pulls onto actual window corner");
            pet.X = platform.Left + 160; pet.Y = platform.Top - 20; pet.Vy = 1000; pet.Grounded = false; pet.Support = null;
            for (int i = 0; i < 4; i++) PhysicsEngine.Step(pet, tracker.Platforms, 1100, 1.0 / 60);
            Check(pet.Grounded && Math.Abs(pet.Y - platform.Top) < .1, "swept landing on real DWM window top");
            var usagiAssets = SpriteAssets.Load("usagi");
            CheckClimbAnimation(usagiAssets, tracker, platform, edge, Check);
            CheckMomongaSideClimb(tracker, platform, Check);
            CheckMomongaCorner(tracker, platform, Check);
            CheckWallBonk(usagiAssets, tracker, edge, Check);
            CheckMomongaWallBonk(tracker, platform, Check);
            CheckWindowDrop(usagiAssets, tracker, platform, Check);
            CheckPetEffects(usagiAssets, platform, Check);
            CheckMomongaDizzy(platform, Check);
            Check(usagiAssets.Resolve("Release") == "Release", "optional clip discovered from embedded metadata");
            var alternateGrabId = usagiAssets.Resolve("GrabbedAlternate");
            var alternateGrab = usagiAssets.Manifest.Animations[alternateGrabId];
            var alternateSheet = usagiAssets.GetSheet(alternateGrabId);
            Check(alternateGrabId == "GrabbedAlternate" && alternateGrab.FrameCount == 6 &&
                alternateSheet.Width == 6 * usagiAssets.Manifest.FrameWidth && alternateSheet.Height == usagiAssets.Manifest.FrameHeight,
                "six-frame alternate grab loads from the embedded Usagi sheet");
            Check(SpriteAssets.Load("momonga").Resolve("GrabbedAlternate") == "Grabbed",
                "characters without alternate art use their normal grab");
            Check(SpriteAssets.Load("momonga").Resolve("WindowDrop") == "DropDown",
                "Momonga's deliberate window hop uses DropDown rather than ordinary Fall art");
            foreach (var character in new[] { usagiAssets, SpriteAssets.Load("momonga") })
            {
                foreach (var (id, suffix) in new[] { ("Climb", "climb"), ("Hang", "hang"), ("PullUp", "pullup"),
                    ("DropDown", "dropdown"), ("Grabbed", "grabbed"), ("Release", "release"),
                    ("Dizzy", "dizzy"), ("dizzy_recovery", "dizzy_recovery") })
                {
                    var resolved = character.Resolve(id);
                    if (character.Manifest.Animations[resolved].Sheet?.EndsWith("_" + suffix + ".png", StringComparison.OrdinalIgnoreCase) != true) continue;
                    var sheet = character.GetSheet(resolved);
                    Check(resolved == id && sheet.Height == character.Manifest.FrameHeight &&
                        character.Manifest.Animations[resolved].FrameCount == sheet.Width / character.Manifest.FrameWidth,
                        "character-prefixed " + suffix + " strip resolves with the correct frame count");
                }
            }
            var overrides = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!, "smoke-assets");
            var pack = Directory.CreateDirectory(Path.Combine(overrides, "usagi"));
            File.WriteAllBytes(Path.Combine(pack.FullName, "grabbed.png"), SpriteAssets.Resource("usagi/sprites.png"));
            File.WriteAllText(Path.Combine(pack.FullName, "grabbed.animation.json"),
                """{"animations":{"Grabbed":{"sheet":"grabbed.png","row":4,"frameCount":3},"OptionalMissing":{"sheet":"missing.clip.png","frameCount":1}}}""");
            File.WriteAllBytes(Path.Combine(pack.FullName, "usagi_climb.png"), SpriteAssets.Resource("momonga/momonga_climb.png"));
            var withOverrides = SpriteAssets.Load("usagi", overrides);
            Check(withOverrides.Resolve("Grabbed") == "Grabbed" && withOverrides.GetSheet("Grabbed").Width == usagiAssets.Sheet.Width,
                "external grab sheet extends embedded character without replacing base atlas");
            Check(withOverrides.Resolve("OptionalMissing") == "Idle", "missing optional sheet resolves to embedded fallback");
            Check(withOverrides.Manifest.Animations[withOverrides.Resolve("ClimbUp")].ClimbCycleDistance == 0,
                "an external convention-named climb sheet can override the embedded grip metadata");
            File.WriteAllBytes(Path.Combine(pack.FullName, "usagi_release.png"), [0, 1, 2]);
            var malformed = SpriteAssets.Load("usagi", overrides);
            Check(malformed.Resolve("Release") == "Release", "invalid character-prefixed override restores embedded clip");
            using var overlay = new PetOverlay(pet, usagiAssets, _ => { }, () => { }, () => tracker.Platforms);
            tracker.Excluded.Add(overlay.Handle);
            overlay.Render(0, 1, false); overlay.SetVisible(true);
            Thread.Sleep(100);
            Win32.GetWindowRect(overlay.Handle, out var rect);
            bool hit = false, pass = false;
            for (int y = 0; y < overlay.Renderer.Height && (!hit || !pass); y++)
            for (int x = 0; x < overlay.Renderer.Width && (!hit || !pass); x++)
            {
                var hwnd = Win32.WindowFromPoint(new(rect.Left+x,rect.Top+y));
                if (overlay.Renderer.Hit(x,y) && hwnd == overlay.Handle) hit = true;
                if (!overlay.Renderer.Hit(x,y) && hwnd != overlay.Handle) pass = true;
            }
            Check(hit, "visible alpha pixels receive native hit testing");
            Check(pass, "transparent pixels pass through to underlying HWND");
            bool[] GrabPose() => HitMask(overlay.Renderer);
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
            Check(pet.IsGrabbed && Win32.GetCapture() == overlay.Handle, "drag enters state and captures mouse");
            overlay.Render(0, 1, false);
            var firstGrab = GrabPose();
            if (usagiAssets.Manifest.Animations[usagiAssets.Resolve("Grabbed")].FrameCount > 1)
            {
                var uploads = overlay.Renderer.BitmapUploads;
                overlay.Render(.0751, 1, false);
                Check(overlay.Renderer.BitmapUploads > uploads && pet.IsGrabbed, "held grab advances without mouse movement");
            }
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
            Check(pet.State == PetState.Land && Win32.GetCapture() != overlay.Handle, "release ends capture and settles onto real window top");
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
            overlay.Render(0, 1, false);
            var secondGrab = GrabPose();
            Check(pet.IsGrabbed && !secondGrab.SequenceEqual(firstGrab), "the second native grab switches Usagi to the alternate art");
            for (var frame = 0; frame < alternateGrab.FrameCount; frame++) overlay.Render(alternateGrab.FrameDuration + .0001, 1, false);
            Check(secondGrab.SequenceEqual(GrabPose()), "the alternate art loops during a single hold");
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
            overlay.Render(0, 1, false);
            Check(pet.IsGrabbed && firstGrab.SequenceEqual(GrabPose()), "the third native grab returns to Usagi's original first frame");
            Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
            CheckShakeGesture(usagiAssets, platform, Check);
            var states = Enum.GetValues<PetState>();
            foreach (var state in states)
            {
                pet.SetState(state);
                pet.FacingLeft = false; overlay.Render(.1, 1, false);
                pet.FacingLeft = true; overlay.Render(.1, 1, false);
            }
            Check(overlay.Renderer.BitmapUploads >= states.Length * 2, "movement and grab fallback animations render with both facings");
            overlay.SetVisible(false); Check(!Win32.IsWindowVisible(overlay.Handle), "overlay hiding works");
            var fixtureHandle = fixture.Handle; fixture.Dispose(); Refresh();
            Check(!Win32.IsWindow(fixtureHandle) && Find() is null, "destroyed window removed from platforms");
            var overlayHandle = overlay.Handle; overlay.Dispose(); Check(!Win32.IsWindow(overlayHandle), "overlay HWND disposed");
            CheckCharacterPacks(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!, "character-smoke"), Check);
            var now = 0d;
            var reads = 0;
            var monitor = new CursorMonitor(() => now, () => new Win32.POINT(++reads * 10, 25));
            Check(monitor.Observe(now) is null && reads == 1, "cursor monitor establishes a baseline without triggering behavior");
            now = .1;
            Check(monitor.Observe(now) is null && reads == 1, "cursor monitoring skips reads between sampling intervals");
            now = .16;
            monitor.ReadForInput();
            var observation = monitor.Observe(now);
            Check(observation is { PreviousX: 10, X: 20 } && reads == 2, "cursor monitoring reuses the position already read for input");
            lines.Add("PASS Windows integration smoke test. Actual pointer dragging, tray interaction, fullscreen games, DPI/display changes, sleep and Explorer restart still require the manual checklist.");
            File.WriteAllLines(report, lines); return 0;
        }
        catch (Exception e) { lines.Add("FAIL " + e); File.WriteAllLines(report, lines); return 1; }
    }

    private static void CheckClimbAnimation(SpriteAssets usagi, WindowTracker tracker, Platform platform, WindowEdge left,
        Action<bool, string> check)
    {
        var clip = usagi.Manifest.Animations[usagi.Resolve("ClimbUp")];
        check(clip.FrameCount == 6 && clip.ClimbCycleDistance == 36 && clip.ClimbGripX == 94 &&
            ReferenceEquals(clip, usagi.Manifest.Animations[usagi.Resolve("ClimbDown")]),
            "both climb directions load Usagi's six-frame grip metadata");

        var pet = new Character("Climb fixture", 2) { X = left.X - 28, Y = left.Top + 145 };
        using var overlay = new PetOverlay(pet, usagi, _ => { }, () => { });
        const double dt = FixedStepClock.Step;
        overlay.Render(0, 1, false);
        pet.Y = left.Top + pet.Height * .55 + 75 * pet.Scale;
        bool LowerFootTouchesEdge(WindowEdge edge)
        {
            if (!Win32.GetWindowRect(overlay.Handle, out var rect)) return false;
            var x = (int)Math.Round(edge.X) - rect.Left;
            var grip = 94 * overlay.Renderer.Scale;
            if (pet.FacingLeft) grip = overlay.Renderer.Width - grip;
            if (Math.Abs(grip - x) > 1) return false;
            for (var y = (int)(overlay.Renderer.Height * .855); y < overlay.Renderer.Height * .94; y++)
                if (overlay.Renderer.Hit(x, y) || overlay.Renderer.Hit(x - 1, y) || overlay.Renderer.Hit(x + 1, y)) return true;
            return false;
        }

        if (!ClimbingSystem.Attach(pet, left)) throw new InvalidOperationException("Could not attach climb fixture");
        var uploads = overlay.Renderer.BitmapUploads;
        var followsEdge = true;
        for (var i = 0; i < 41; i++)
        {
            overlay.Render(dt, 1, false);
            followsEdge &= LowerFootTouchesEdge(left);
            ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
        }
        check(pet.State == PetState.ClimbUp && overlay.Renderer.BitmapUploads - uploads == 7 && followsEdge,
            "the lower foot touches the left edge through a complete climb cycle on a real HWND");

        var right = tracker.Edges.First(e => e.WindowId == platform.Id && !e.LeftSide && Math.Abs(e.Top - platform.Top) < 3);
        pet.Attachment = null;
        pet.X = right.X - 28; pet.Y = right.Top;
        if (!ClimbingSystem.Attach(pet, right, down: true)) throw new InvalidOperationException("Could not attach descent fixture");
        for (var i = 0; i < 22; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
        uploads = overlay.Renderer.BitmapUploads;
        followsEdge = true;
        for (var i = 0; i < 41; i++)
        {
            overlay.Render(dt, 1, false);
            followsEdge &= LowerFootTouchesEdge(right);
            ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
        }
        check(pet.State == PetState.ClimbDown && pet.FacingLeft && followsEdge && overlay.Renderer.BitmapUploads - uploads >= 6,
            "the lower foot touches the opposite edge through a complete mirrored descent cycle");
    }

    private static void CheckMomongaSideClimb(WindowTracker tracker, Platform platform, Action<bool, string> check)
    {
        var assets = SpriteAssets.Load("momonga");
        var up = assets.Manifest.Animations[assets.Resolve("ClimbUp")];
        var down = assets.Manifest.Animations[assets.Resolve("ClimbDown")];
        check(up.FrameCount == 6 && down.FrameCount == 6 && up.ContactAnchors?.Length == 6 &&
            down.ContactAnchors?.Length == 6 && up.ClimbCycleDistance == 30 && up.Sheet == "momonga_climb.png",
            "Momonga's six-frame side climb loads independently from her corner poses");
        foreach (var leftSide in new[] { true, false })
        foreach (var descending in new[] { false, true })
        {
            var edge = tracker.Edges.First(e => e.WindowId == platform.Id && e.LeftSide == leftSide && Math.Abs(e.Top - platform.Top) < 3);
            var pet = new Character("Momonga side-climb fixture", 6);
            using var overlay = new PetOverlay(pet, assets, _ => { }, () => { });
            const double dt = FixedStepClock.Step;
            overlay.Render(0, 1, false);
            pet.X = edge.X; pet.Y = edge.Top + pet.Height * ClimbingSystem.HandHeight + 90 * pet.Scale;
            if (!ClimbingSystem.Attach(pet, edge, down: descending)) throw new InvalidOperationException("Side-climb fixture could not attach");
            if (descending)
                for (var i = 0; i < 22; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            var frames = new HashSet<int>();
            var aligned = true;
            var feetTouch = true;
            for (var i = 0; i < 41; i++)
            {
                overlay.Render(dt, 1, false);
                if (pet.Attachment is not { } attachment || pet.State != (descending ? PetState.ClimbDown : PetState.ClimbUp)) { aligned = false; break; }
                var clip = descending ? down : up;
                var frame = Math.Min(clip.FrameCount - 1, (int)(clip.ClimbPlaybackTime(attachment.ClimbTravel, descending)!.Value / clip.FrameDuration));
                frames.Add(frame);
                var contact = clip.ContactAnchors![frame];
                var x = contact.X * overlay.Renderer.Scale;
                if (pet.FacingLeft) x = overlay.Renderer.Width - x;
                var y = contact.Y * overlay.Renderer.Scale;
                aligned &= Win32.GetWindowRect(overlay.Handle, out var rect) && Math.Abs(rect.Left + x - edge.X) <= 1 &&
                    Math.Abs(rect.Top + y - (pet.Y - pet.Height * ClimbingSystem.HandHeight)) <= 1;
                var visiblePaw = false;
                for (var dy = -3; dy <= 3; dy++)
                for (var dx = -3; dx <= 3; dx++)
                    visiblePaw |= overlay.Renderer.Hit((int)Math.Round(x) + dx, (int)Math.Round(y) + dy);
                aligned &= visiblePaw;
                // Inspect the lower-leg band, independently of the hand-height attachment point.
                // Momonga's tail hangs below her feet and must not be mistaken for a supporting leg.
                var footTouches = false;
                var borderX = (int)Math.Round(edge.X) - rect.Left;
                for (var footY = (int)Math.Round(overlay.Renderer.Height * .75); footY < overlay.Renderer.Height * .92; footY++)
                for (var dx = -1; dx <= 1; dx++)
                    footTouches |= overlay.Renderer.Hit(borderX + dx, footY);
                feetTouch &= footTouches;
                ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            }
            check(aligned && feetTouch && frames.Count == 6 && pet.FacingLeft != leftSide,
                "Momonga's six " + (descending ? "descending" : "ascending") + " lower-foot poses touch the real " + (leftSide ? "left" : "right") + " window edge");
        }
    }

    private static void CheckMomongaCorner(WindowTracker tracker, Platform platform, Action<bool, string> check)
    {
        var assets = SpriteAssets.Load("momonga");
        check(assets.Resolve("HangOnLedge") == "HangOnLedge" && assets.Resolve("PullUp") == "PullUp" &&
            assets.Manifest.Animations["PullUp"].Sheet == "climb.clip.png" && assets.Manifest.Animations["PullUp"].FrameCount == 3,
            "Momonga's corner metadata takes precedence over the standalone pull-up strip");
        foreach (var leftSide in new[] { true, false })
        {
            var side = leftSide ? "left" : "right";
            var edge = tracker.Edges.First(e => e.WindowId == platform.Id && e.LeftSide == leftSide && Math.Abs(e.Top - platform.Top) < 3);
            var pet = new Character("Momonga corner fixture", 6) { X = edge.X, Y = edge.Top + 90 };
            using var overlay = new PetOverlay(pet, assets, _ => { }, () => { });
            const double dt = FixedStepClock.Step;
            overlay.Render(0, 1, false);
            pet.Y = edge.Top + pet.Height * ClimbingSystem.HandHeight + 2;
            if (!ClimbingSystem.Attach(pet, edge)) throw new InvalidOperationException("Corner fixture could not attach");
            for (var i = 0; i < 20 && pet.State == PetState.ClimbUp; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);

            bool ContactMatchesCorner(bool checkPixels)
            {
                overlay.Render(dt, 1, false);
                var clip = assets.Manifest.Animations[assets.Resolve(pet.AnimationId)];
                var frame = Math.Min(clip.FrameCount - 1, (int)(pet.Attachment!.Value.Elapsed / clip.FrameDuration));
                var contact = clip.ContactAnchors![frame];
                if (!Win32.GetWindowRect(overlay.Handle, out var rect)) return false;
                var x = contact.X * overlay.Renderer.Scale;
                if (pet.FacingLeft) x = overlay.Renderer.Width - x;
                var y = contact.Y * overlay.Renderer.Scale;
                if (Math.Abs(rect.Left + x - edge.X) > 1 || Math.Abs(rect.Top + y - edge.WindowTop) > 1) return false;
                if (!checkPixels) return true;
                for (var dy = -4; dy <= 2; dy++)
                for (var dx = -4; dx <= 4; dx++)
                    if (overlay.Renderer.Hit((int)Math.Round(x) + dx, (int)Math.Round(y) + dy)) return true;
                return false;
            }

            check(pet.State == PetState.HangOnLedge && pet.FacingLeft != leftSide && ContactMatchesCorner(true),
                "Momonga grips the real " + side + " window corner with its paws");
            for (var i = 0; i < 40 && pet.State == PetState.HangOnLedge; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            var staysOnCorner = pet.State == PetState.PullUp && ContactMatchesCorner(true);
            for (var i = 0; i < 13; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            staysOnCorner &= ContactMatchesCorner(true);
            check(staysOnCorner, "Momonga's first two pull-up poses stay aligned with the " + side + " corner");
            for (var i = 0; i < 13; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            check(pet.State == PetState.PullUp && ContactMatchesCorner(false) && Win32.GetWindowRect(overlay.Handle, out var finalRect) &&
                Math.Abs(finalRect.Top + overlay.Renderer.AnchorY - platform.Top) <= 1,
                "Momonga's final standing pose puts its feet on the " + side + " window top");
            for (var i = 0; i < 15 && !pet.Grounded; i++) ClimbingSystem.Step(pet, tracker.Edges, tracker.Platforms, dt);
            check(pet.Grounded && pet.Attachment is null && pet.Support?.Id == platform.Id,
                "Momonga completes the " + side + " pull-up onto the same real window");
        }
    }

    private static void CheckWallBonk(SpriteAssets usagi, WindowTracker tracker, WindowEdge edge, Action<bool, string> check)
    {
        var id = usagi.Resolve("wall_bonk");
        var clip = usagi.Manifest.Animations[id];
        var sheet = usagi.GetSheet(id);
        check(id == "wall_bonk" && clip.FrameCount == 6 && !clip.Loop && clip.FrameDuration == .09 &&
            sheet.Width == 6 * usagi.Manifest.FrameWidth && sheet.Height == usagi.Manifest.FrameHeight,
            "Usagi's embedded six-frame Wall Bonk is decoded at 11 FPS");

        var usagiDefinition = CharacterCatalog.Parse(SpriteAssets.Resource("usagi/character.json"));
        var pet = new Character("Wall Bonk fixture", 1)
        {
            X = edge.X - 60, Y = edge.Top + 90, Vy = 40,
            WallCollision = usagiDefinition.WallCollision, ShakeReaction = usagiDefinition.ShakeReaction
        };
        using var overlay = new PetOverlay(pet, usagi, _ => { }, () => { });
        overlay.Render(0, 1, false);
        pet.X = edge.X - pet.Width * .23 - 1;
        pet.Vx = 160 * pet.Scale;
        var simulation = new Simulation(); simulation.Characters.Add(pet);
        var settings = new PetSettings();
        const double dt = FixedStepClock.Step;
        simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        overlay.Render(dt, 1, false);
        check(pet.State == PetState.WallBonk && pet.AnimationId == "wall_bonk" && Math.Abs(pet.X + pet.Width * .23 - edge.X) < .01 && pet.Vx < 0,
            "Usagi impacts the tracked side of a real HWND and rebounds");
        var furthest = -1;
        for (int y = 0; y < overlay.Renderer.Height; y++)
        for (int x = furthest + 1; x < overlay.Renderer.Width; x++)
            if (overlay.Renderer.Hit(x, y)) furthest = x;
        check(Win32.GetWindowRect(overlay.Handle, out var rect) && furthest >= 0 && Math.Abs(rect.Left + furthest - edge.X) <= 3,
            "Usagi's initial visible impact pose aligns with the real window edge");
        var firstFrameUploads = overlay.Renderer.BitmapUploads;
        for (var i = 0; i < 32; i++)
        {
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, false);
        }
        check(pet.IsWallBonking && overlay.Renderer.BitmapUploads - firstFrameUploads == 5,
            "all six Wall Bonk frames render once while physics advances");

        simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        check(!pet.IsWallBonking && pet.HasDizzyReaction, "the first hit queues Dizzy when the original animation finishes");
        for (var i = 0; i < 240 && !pet.Grounded; i++) simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        overlay.Render(dt, 1, false);
        check(pet.State == PetState.Dizzy && pet.Grounded && usagi.Resolve("Dizzy") == "Dizzy",
            "a normal-speed first hit plays the embedded Dizzy animation on solid support");
        for (var i = 0; i < 89; i++) simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        var dizzyBeforeDeadline = pet.State == PetState.Dizzy;
        simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        check(dizzyBeforeDeadline && pet.State == PetState.DizzyRecovery,
            "wall-impact Dizzy transitions to recovery at 1.5 seconds after landing");
        void ApproachAgain()
        {
            pet.X = edge.X - 60;
            pet.Vx = 0;
            pet.DecisionTime = 10;
            for (var i = 0; i < 300 && (i < 61 || pet.HasDizzyReaction); i++)
                simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            pet.X = edge.X - pet.Width * .23 - 1;
            pet.Y = edge.Top + 90;
            pet.Grounded = false;
            pet.Support = null;
            pet.Vx = 160 * pet.Scale;
            pet.Vy = 40;
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        }

        ApproachAgain();
        var impactUploads = overlay.Renderer.BitmapUploads;
        overlay.Render(dt, 1, false);
        for (var i = 0; i < 32; i++)
        {
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, false);
        }
        check(pet.AnimationId == "wall_tumble" && overlay.Renderer.BitmapUploads - impactUploads == 4,
            "the second impact plays only Usagi's four embedded tumble frames");
        for (var i = 0; i < 12; i++)
        {
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, false);
        }
        check(pet.AnimationId == "wall_tumble" && overlay.Renderer.BitmapUploads - impactUploads == 4,
            "the last tumble frame holds for 0.2 seconds longer without repeating");
        simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        for (var i = 0; i < 240 && !pet.Grounded; i++) simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        var getUpUploads = overlay.Renderer.BitmapUploads;
        overlay.Render(dt, 1, false);
        check(pet.AnimationId == "wall_get_up" && pet.Grounded && !pet.HasDizzyReaction && usagi.Resolve("wall_get_up") == "wall_get_up",
            "the second hit enters the embedded get-up animation on solid support");
        for (var i = 0; i < 29; i++)
        {
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, false);
        }
        check(pet.AnimationId == "wall_get_up" && overlay.Renderer.BitmapUploads - getUpUploads == 5,
            "all five get-up frames play once");
        simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
        check(pet.State == PetState.Idle && !pet.HasDizzyReaction, "Usagi returns to Idle after getting up");
        ApproachAgain();
        check(pet.IsWallBonking && pet.AnimationId == "wall_bonk", "the third impact returns to the original Wall Bonk animation");

        var fallbackPet = new Character("Fallback", 1) { X = pet.X, Y = pet.Y };
        fallbackPet.SetState(PetState.WallBonk, "wall_fall");
        using var fallbackOverlay = new PetOverlay(fallbackPet, usagi, _ => { }, () => { });
        fallbackOverlay.Render(dt, 1, false);
        check(usagi.Resolve("wall_fall") == "Fall" && fallbackOverlay.Renderer.BitmapUploads == 1 && fallbackPet.WallFallDuration == 0,
            "missing optional wall-fall art falls back safely without enabling a follow-up phase");
    }

    private static void CheckMomongaWallBonk(WindowTracker tracker, Platform platform, Action<bool, string> check)
    {
        var assets = SpriteAssets.Load("momonga");
        var bonk = assets.Manifest.Animations[assets.Resolve("wall_bonk")];
        var fall = assets.Manifest.Animations[assets.Resolve("wall_fall")];
        var backLand = assets.Manifest.Animations[assets.Resolve("wall_back_land")];
        var getUp = assets.Manifest.Animations[assets.Resolve("wall_get_up")];
        check(bonk.FrameCount == 6 && fall.FrameCount == 4 && backLand.FrameCount == 4 && getUp.FrameCount == 5 &&
            !bonk.Loop && !fall.Loop && !backLand.Loop && !getUp.Loop,
            "Momonga embeds all four one-shot phases of the wall reaction");
        foreach (var leftSide in new[] { true, false })
        {
            var edge = tracker.Edges.First(e => e.WindowId == platform.Id && e.LeftSide == leftSide && Math.Abs(e.Top - platform.Top) < 3);
            var definition = CharacterCatalog.Parse(SpriteAssets.Resource("momonga/character.json"));
            var pet = new Character("Momonga bonk fixture", 6) { Physics = definition.Physics, WallCollision = definition.WallCollision };
            using var overlay = new PetOverlay(pet, assets, _ => { }, () => { });
            overlay.Render(0, 1, false);
            var inward = leftSide ? 1 : -1;
            pet.X = edge.X - inward * (pet.Width * .23 + 1); pet.Y = edge.Top + 90;
            pet.Vx = inward * 105 * pet.Scale;
            var simulation = new Simulation(); simulation.Characters.Add(pet);
            var settings = new PetSettings();
            const double dt = FixedStepClock.Step;
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false);
            check(pet.AnimationId == "wall_bonk" && pet.FacingLeft != leftSide && pet.WallFallDuration == .4 && !pet.HasWallTumbleAnimation,
                "Momonga hits the real " + (leftSide ? "left" : "right") + " wall and schedules a sequential fall");
            var face = leftSide ? -1 : overlay.Renderer.Width;
            for (var y = 0; y < overlay.Renderer.Height; y++)
            for (var x = 0; x < overlay.Renderer.Width; x++)
                if (overlay.Renderer.Hit(x, y)) face = leftSide ? Math.Max(face, x) : Math.Min(face, x);
            check(Win32.GetWindowRect(overlay.Handle, out var rect) && Math.Abs(rect.Left + face - edge.X) <= 3,
                "Momonga's visible face aligns with the impact boundary");
            var uploads = overlay.Renderer.BitmapUploads;
            for (var i = 0; i < 32; i++) { simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false); }
            check(pet.AnimationId == "wall_bonk" && overlay.Renderer.BitmapUploads - uploads == 5,
                "all six Momonga impact frames play before the backward fall");
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false);
            var fallY = pet.Y;
            uploads = overlay.Renderer.BitmapUploads;
            for (var i = 0; i < 23; i++) { simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false); }
            check(pet.AnimationId == "wall_fall" && overlay.Renderer.BitmapUploads - uploads == 3 && pet.Y > fallY,
                "all four Momonga backward-fall frames play once while gravity continues");
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, false);
            var waitsForSupport = pet.Grounded || pet.AnimationId == "wall_fall";
            for (var i = 0; i < 1200 && !pet.Grounded; i++)
            {
                waitsForSupport &= pet.AnimationId == "wall_fall";
                simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false);
            }
            check(waitsForSupport && pet.Grounded && pet.Support is not null && pet.AnimationId == "wall_back_land" &&
                Math.Abs(pet.Y - pet.Support.Value.Top) < .01,
                "Momonga starts Back Land only on actual support after the wall knockback");
            uploads = overlay.Renderer.BitmapUploads;
            for (var i = 0; i < 23; i++) { simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false); }
            check(pet.AnimationId == "wall_back_land" && pet.Grounded && overlay.Renderer.BitmapUploads - uploads == 3,
                "all four Back Land poses play once on the supporting surface");
            var support = pet.Support;
            uploads = overlay.Renderer.BitmapUploads;
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false);
            check(pet.AnimationId == "wall_get_up" && pet.Grounded && pet.Support == support,
                "Momonga starts getting up on the same support after Back Land");
            for (var i = 0; i < 29; i++) { simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges); overlay.Render(dt, 1, false); }
            check(pet.AnimationId == "wall_get_up" && pet.Grounded && overlay.Renderer.BitmapUploads - uploads == 5,
                "all five Momonga get-up frames play once before Idle");
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            check(!pet.IsWallBonking && !pet.HasDizzyReaction && pet.State == PetState.Idle && pet.Grounded,
                "Momonga resumes Idle after getting up");
        }
    }

    private static void CheckWindowDrop(SpriteAssets assets, WindowTracker tracker, Platform platform, Action<bool, string> check)
    {
        var pet = new Character("Window drop fixture", 1) { X = platform.Left + 12, Y = platform.Top, Vx = -110, Grounded = true, Support = platform };
        using var overlay = new PetOverlay(pet, assets, _ => { }, () => { });
        var simulation = new Simulation(); simulation.Characters.Add(pet);
        var settings = new PetSettings();
        const double dt = FixedStepClock.Step;
        overlay.Render(0, 1, true);
        check(PhysicsEngine.TryDropDown(pet, 160, settings.Gravity) && pet.AnimationId == "WindowDrop" &&
            assets.Resolve("WindowDrop") == "WindowDrop" && assets.Resolve("DropDown") == "DropDown" && pet.FacingLeft,
            "voluntary departure from a real window selects the new clip and preserves the separate ledge drop");
        var initialUploads = overlay.Renderer.BitmapUploads;
        overlay.Render(0, 1, true);
        for (var i = 0; i < 23; i++)
        {
            simulation.Advance(dt, tracker.Platforms, settings, tracker.Edges);
            overlay.Render(dt, 1, true);
        }
        check(pet.AnimationId == "WindowDrop" && pet.X < platform.Left && overlay.Renderer.BitmapUploads - initialUploads == 4,
            "the four forward-fall frames play during a window jump even in Eco mode");
    }

    private static void CheckPetEffects(SpriteAssets assets, Platform platform, Action<bool, string> check)
    {
        var pet = new Character("Dizzy stars fixture", 1) { X = platform.Left + 150, Y = platform.Top + 175 };
        pet.SetState(PetState.Idle);
        using var overlay = new PetOverlay(pet, assets, _ => { }, () => { },
            readCursor: () => new Win32.POINT((int)pet.X, (int)pet.Y - 30));
        overlay.SetVisible(true);
        overlay.Render(0, 1, false);
        check(overlay.Effect is null, "the pet effect window is created only when needed");

        pet.SetState(PetState.Dizzy);
        overlay.Render(0, 1, false);
        var stars = overlay.Effect ?? throw new InvalidOperationException("Dizzy stars did not render");
        check(Win32.IsWindowVisible(stars.Handle) &&
            (Win32.GetWindowLongPtr(stars.Handle, -20).ToInt64() & Win32.WS_EX_TRANSPARENT) != 0,
            "Dizzy shows a click-through layered effects window");

        bool VisibleEffectPixelsPassThrough()
        {
            if (!Win32.GetWindowRect(stars.Handle, out var bounds)) return false;
            for (var y = 0; y < stars.Renderer.Height; y++)
            for (var x = 0; x < stars.Renderer.Width; x++)
            {
                var screen = new Win32.POINT(bounds.Left + x, bounds.Top + y);
                if (!stars.Renderer.Hit(x, y) || screen.Y >= overlay.Renderer.VisibleTopY) continue;
                var whileVisible = Win32.WindowFromPoint(screen);
                stars.Hide();
                var whileHidden = Win32.WindowFromPoint(screen);
                overlay.Render(0, 1, false);
                return whileVisible == whileHidden && whileVisible != 0 && whileVisible != stars.Handle;
            }
            return false;
        }
        check(VisibleEffectPixelsPassThrough(), "visible star pixels above the sprite pass native hit testing to the underlying HWND");

        Win32.GetWindowRect(stars.Handle, out var rect);
        var uploads = stars.Renderer.BitmapUploads;
        pet.TickTimers(.025);
        overlay.Render(.025, 1, false);
        check(stars.Renderer.BitmapUploads == uploads, "the effect keeps its cached frame between animation ticks");
        pet.TickTimers(.08);
        overlay.Render(.08, 1, false);
        check(stars.Renderer.BitmapUploads == uploads + 1, "the star orbit advances while the character is stationary");
        pet.X += 14;
        overlay.Render(0, 1, false);
        check(Win32.GetWindowRect(stars.Handle, out var moved) && moved.Left - rect.Left == 14 && stars.Renderer.BitmapUploads == uploads + 1,
            "the effect follows the character without uploading the same frame");

        pet.SetState(PetState.DizzyRecovery);
        overlay.Render(0, 1, false);
        check(!Win32.IsWindowVisible(stars.Handle), "Dizzy Recovery hides the effect");

        uploads = stars.Renderer.BitmapUploads;
        pet.SetState(PetState.Sleep);
        overlay.Render(0, 1, false);
        check(ReferenceEquals(stars, overlay.Effect) && Win32.IsWindowVisible(stars.Handle) &&
            stars.Renderer.BitmapUploads == uploads + 1 && VisibleEffectPixelsPassThrough(),
            "sleep shows a click-through Zzz frame in the same effect window");
        pet.TickTimers(.09);
        overlay.Render(.09, 1, false);
        check(stars.Renderer.BitmapUploads == uploads + 2, "Zzz advances while the sleeping character is stationary");
        Win32.GetWindowRect(stars.Handle, out var rightFacing);
        pet.FacingLeft = true;
        overlay.Render(0, 1, false);
        check(Win32.GetWindowRect(stars.Handle, out var leftFacing) && leftFacing.Left < rightFacing.Left &&
            stars.Renderer.BitmapUploads == uploads + 2, "letters follow the face without mirroring the text");
        pet.SetState(PetState.Idle);
        overlay.Render(0, 1, false);
        check(!Win32.IsWindowVisible(stars.Handle), "waking up hides Zzz");

        pet.SetState(PetState.Dizzy);
        overlay.Render(0, 1, false);
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
        check(pet.IsGrabbed && !Win32.IsWindowVisible(stars.Handle), "the character can still be grabbed and its stars hide immediately");
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
        pet.SetState(PetState.Dizzy);
        overlay.Render(0, 1, false);
        overlay.SetVisible(false);
        check(!Win32.IsWindowVisible(stars.Handle), "hiding the pet hides its stars");
        var starsHandle = stars.Handle;
        overlay.Dispose();
        check(!Win32.IsWindow(starsHandle), "disposing the pet releases the effects HWND");
    }

    private static void CheckMomongaDizzy(Platform support, Action<bool, string> check)
    {
        var assets = SpriteAssets.Load("momonga");
        var first = assets.Manifest.Animations[assets.Resolve("Dizzy")];
        var second = assets.Manifest.Animations[assets.Resolve("DizzyAlternate")];
        var recovery = assets.Manifest.Animations[assets.Resolve("dizzy_recovery")];
        check(first.FrameCount == 6 && second.FrameCount == 6 && first.Sheet != second.Sheet &&
            first.Loop && second.Loop && recovery.FrameCount == 4 && !recovery.Loop,
            "Momonga embeds two distinct six-frame Dizzy cycles and a four-frame recovery");
        check(SpriteAssets.Load("usagi").Resolve("DizzyAlternate") == "Dizzy",
            "characters without alternate dizziness retain their existing Dizzy animation");
        var pet = new Character("Momonga dizzy fixture", 6) { X = support.Left + 150, Y = support.Top, Grounded = true, Support = support };
        pet.ShakeReaction.DizzyDurationSeconds = 1.2;
        using var overlay = new PetOverlay(pet, assets, _ => { }, () => { });
        overlay.Render(0, 1, false);
        var simulation = new Simulation(); simulation.Characters.Add(pet);
        var settings = new PetSettings { EnableInteractions = false, EnableClimbing = false };
        const double dt = FixedStepClock.Step;
        bool[] Start(double time)
        {
            pet.BeginDrag(); DizzyReaction.MarkShaken(pet, time);
            PhysicsEngine.Release(pet, [support], time);
            overlay.Render(0, 1, false);
            if (pet.State != PetState.Dizzy) throw new InvalidOperationException("Shaken release did not enter Dizzy");
            return HitMask(overlay.Renderer);
        }
        void Finish()
        {
            var uploads = overlay.Renderer.BitmapUploads;
            for (var i = 0; i < 200 && pet.State == PetState.Dizzy; i++)
            {
                simulation.Advance(dt, [support], settings); overlay.Render(dt, 1, false);
            }
            check(pet.State == PetState.DizzyRecovery && overlay.Renderer.BitmapUploads - uploads >= 6,
                "Momonga's Dizzy cycle animates before entering the common recovery");
            uploads = overlay.Renderer.BitmapUploads;
            for (var i = 0; i < 19; i++) { simulation.Advance(dt, [support], settings); overlay.Render(dt, 1, false); }
            check(pet.State == PetState.DizzyRecovery && overlay.Renderer.BitmapUploads - uploads == 3,
                "all four supplied Momonga recovery frames render once");
            for (var i = 0; i < 20 && pet.HasDizzyReaction; i++) { simulation.Advance(dt, [support], settings); overlay.Render(dt, 1, false); }
            check(pet.State == PetState.Idle && !pet.HasDizzyReaction && pet.Grounded,
                "Momonga returns to supported Idle after recovery");
        }
        var original = Start(10);
        Finish();
        var alternate = Start(20);
        check(!alternate.SequenceEqual(original), "the next dizzy episode selects Momonga's alternate wobble art");
        pet.BeginDrag(); overlay.Render(0, 1, false);
        check(pet.IsGrabbed, "grabbing still takes priority during alternate Dizzy");
        PhysicsEngine.Release(pet, [support], 21); overlay.Render(0, 1, false);
        check(alternate.SequenceEqual(HitMask(overlay.Renderer)), "re-grabbing within a dizzy episode preserves the selected variant");
        simulation.Advance(dt, Array.Empty<Platform>(), settings); overlay.Render(dt, 1, false);
        check(pet.State == PetState.Fall && pet.HasDizzyReaction, "alternate Dizzy falls safely when support disappears");
        PhysicsEngine.Land(pet, support); overlay.Render(0, 1, false);
        check(alternate.SequenceEqual(HitMask(overlay.Renderer)), "landing resumes the same dizzy variant");
        Finish();
        check(Start(30).SequenceEqual(original), "the third dizzy episode returns to Momonga's first variant");
    }

    private static bool[] HitMask(LayeredRenderer renderer) => Enumerable.Range(0, renderer.Width * renderer.Height)
        .Select(i => renderer.Hit(i % renderer.Width, i / renderer.Width)).ToArray();

    private static void CheckShakeGesture(SpriteAssets assets, Platform support, Action<bool, string> check)
    {
        var pet = new Character("Shake fixture", 1) { X = support.Left + 130, Y = support.Top, Grounded = true, Support = support };
        var origin = new Win32.POINT((int)pet.X, (int)pet.Y - 25);
        var pointer = origin;
        var time = 1d;
        var gestureStart = time;
        using var overlay = new PetOverlay(pet, assets, _ => { }, () => { }, () => [support], readCursor: () => pointer, inputTime: () => time);
        overlay.Render(0, 1, false);
        overlay.SetVisible(true);
        var shake = assets.Resolve("GrabbedShake");
        check(shake == "GrabbedShake" && assets.Manifest.Animations[shake].FrameCount == 6, "Usagi's six-frame shake clip is embedded");
        var altShake = assets.Resolve("GrabbedAlternateShake");
        check(altShake == "GrabbedAlternateShake" && assets.Manifest.Animations[altShake].FrameCount == 6 &&
            assets.Manifest.Animations[altShake].Sheet != assets.Manifest.Animations[shake].Sheet,
            "Usagi's separate six-frame alternate shake clip is embedded");
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
        overlay.Render(0, 1, false);
        var normal = HitMask(overlay.Renderer);
        void MoveStroke(int i)
        {
            time = gestureStart + i * .1;
            pointer = new(origin.X + (i % 2 == 1 ? 55 : 0), origin.Y);
            Win32.SendMessage(overlay.Handle, Win32.WM_MOUSEMOVE, 1, 0);
        }
        MoveStroke(1);
        overlay.Render(0, 1, false);
        check(normal.SequenceEqual(HitMask(overlay.Renderer)), "a single fast drag retains the ordinary grab pose");
        MoveStroke(2);
        MoveStroke(3);
        overlay.Render(0, 1, false);
        var shaking = HitMask(overlay.Renderer);
        check(!normal.SequenceEqual(shaking), "repeated reversals switch the regular grab to the shake animation");
        for (var i = 4; i <= 6; i++) MoveStroke(i);
        var uploads = overlay.Renderer.BitmapUploads;
        overlay.Render(.08, 1, false);
        check(overlay.Renderer.BitmapUploads == uploads + 1, "the shake animation advances after the dizzy threshold");
        check(pet.State == PetState.Grabbed && !pet.HasDizzyReaction && Win32.GetCapture() == overlay.Handle,
            "shake detected through grab messages stays queued until mouse-up");
        time = gestureStart + 1.05;
        overlay.Render(0, 1, false);
        check(normal.SequenceEqual(HitMask(overlay.Renderer)), "the regular grab pose returns when the mouse stops shaking");
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
        check(pet.State == PetState.Dizzy && pet.Support == support && pet.PointerTrigger is null,
            "shaken mouse-up settles into Dizzy and suppresses the ordinary release reaction");
        overlay.Render(0, 1, false);

        var simulation = new Simulation(); simulation.Characters.Add(pet);
        var settings = new PetSettings();
        for (var i = 0; i < 300 && pet.HasDizzyReaction; i++) simulation.Advance(FixedStepClock.Step, [support], settings);
        gestureStart = time = 10;
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONDOWN, 1, 0);
        overlay.Render(0, 1, false);
        var alternate = HitMask(overlay.Renderer);
        MoveStroke(1);
        overlay.Render(0, 1, false);
        check(!normal.SequenceEqual(alternate) && alternate.SequenceEqual(HitMask(overlay.Renderer)),
            "a single fast drag keeps the ordinary alternate grab animation");
        MoveStroke(2);
        MoveStroke(3);
        overlay.Render(0, 1, false);
        var alternateShaking = HitMask(overlay.Renderer);
        check(pet.IsGrabbed && !alternate.SequenceEqual(alternateShaking) && !shaking.SequenceEqual(alternateShaking),
            "repeated reversals in the alternate grab play the separate alternate shake art");
        uploads = overlay.Renderer.BitmapUploads;
        overlay.Render(.08, 1, false);
        check(overlay.Renderer.BitmapUploads == uploads + 1, "the alternate shake clip advances during the gesture");
        time = gestureStart + .70;
        overlay.Render(0, 1, false);
        check(alternate.SequenceEqual(HitMask(overlay.Renderer)), "the ordinary alternate grab returns when shaking stops");
        Win32.SendMessage(overlay.Handle, Win32.WM_LBUTTONUP, 0, 0);
    }

    private static void CheckCharacterPacks(string dataDirectory, Action<bool, string> check)
    {
        var root = Path.Combine(dataDirectory, "assets");
        var guest = Directory.CreateDirectory(Path.Combine(root, "friendly-rabbit"));
        var images = Directory.CreateDirectory(Path.Combine(guest.FullName, "animations"));
        File.WriteAllBytes(Path.Combine(images.FullName, "idle.png"), SpriteAssets.Resource("momonga/sprites.png"));
        // A packed atlas can coexist with nested standalone strips. It supplies the fallback for optional clips.
        File.WriteAllText(Path.Combine(guest.FullName, "animations.json"),
            """{"sheet":"animations/idle.png","animations":{"Idle":{"row":0,"frameCount":1}}}""");
        // The existing external grab fixture verifies metadata with a PNG, while a second test uses a nested one-row strip.
        const string strip = "iVBORw0KGgoAAAANSUhEUgAAAQAAAACACAYAAADktbcKAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAMxSURBVHhe7dFBbiNJEARB/f/Ts5c87QRAQWRWVGvMAL9J7ETFFwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAPA8f/68jn9BGP6v5k95vrjvi/iNwtAvm3/lmeKm34zfJAz87eYneI644w/i6cKoP2p+jvvF/d6MJwpDvt38NPeKu70ZTxSGfLv5ae4UN/tQPEkY8GPNJ7hL3OrD8QRhuI83n+IOcaOluFkYbK35JH1xn6W4WRhsrfkkXXGb5bhRGGq9+TQ9cZfluFEYar35NB1xk0NxkzDQseYEzot7HIqbhIGONSdwVtzicNwgDHO8OYVz4g6H4wZhmOPNKZwTdzgcNwjDHG9O4Zy4w+G4QRjmeHMKZ8QNStEUBqk1J7Evvn8pmsIgteYk9sX3L0VTGKTWnMS++P6laAqD1JqT2BXfvhwNYYh6cxp74ruXoyEMUW9OY09893I0hCHqzWnsie9ejoYwRL05jT3x3cvREIaoN6exJ757ORrCEPXmNPbEdy9HQxii3pzGnvju5WgIQ9Sb09gT370cDWGIenMaO+KbXxCnhRGuaM5jT3z3cjSEIerNaeyJ716OhjBEvTmNPfHdy9EQhqg3p7Envns5GsIQ9eY09sR3L0dDGKLenMae+O7laAhD1JvT2BPfvRwNYYh6cxp74ruXoyEMUW9OY09893I0hCHqzWnsim9fiqYwSK05iX3x/UvRFAapNSexL75/KZrCILXmJPbF9y9FUxik1pzEGXGDw3GDMMzx5hTOiTscjhuEYY43p3BO3OFw3CAMc7w5hXPiDofjBmGY480pnBW3OBQ3CQMda07gvLjHobhJGOhYcwIdcZPluFEYar35ND1xl+W4URhqvfk0XXGbpbhZGGyt+SR9cZ+luFkYbK35JHeIG304niAM9/HmU9wlbvWheJIw4MeaT3CfuNeH4knCgB9rPsGd4mZvxhOFId9ufpq7xe1+GE8WBv1x85M8R9zxm/GbhIG/3fwEzxQ3fRG/URj6ZfOvPF/c93/xLwjD/9X8KQAAAAAAAAAAAAAAAAAAAAAAAMDnfX39BzWEaDC+xDhhAAAAAElFTkSuQmCC";
        var nested = Directory.CreateDirectory(Path.Combine(root, "second-guest", "animations"));
        File.WriteAllBytes(Path.Combine(nested.FullName, "idle.png"), Convert.FromBase64String(strip));
        File.WriteAllText(Path.Combine(root, "second-guest", "character.json"),
            """{"id":"second","name":"Second Guest","enabled":false,"animations":{"idle":"animations/idle.png","wave":"animations/idle.png","wall_bonk":"animations/idle.png"}}""");
        File.WriteAllText(Path.Combine(guest.FullName, "character.json"),
            """{"id":"guest","name":"Friendly Rabbit","movement":{"walkSpeed":70},"physics":{"gravityScale":0.8}}""");
        var bad = Directory.CreateDirectory(Path.Combine(root, "invalid"));
        File.WriteAllText(Path.Combine(bad.FullName, "character.json"),
            """{"id":"invalid","name":"Invalid","animations":{"idle":"../friendly-rabbit/animations/idle.png"}}""");
        var settings = new PetSettings { MaxActiveCharacters = 2, ShowPets = false };
        for (int i = 0; i < 24; i++) settings.AdditionalCharacters.Add(new() { Name = $"Inactive legacy {i}", Enabled = false });
        settings.Validate();
        var catalog = CharacterCatalog.Discover(settings, dataDirectory);
        check(catalog.Count >= 28 && catalog.Any(pack => pack.Id == "guest") && catalog.All(pack => pack.Id != "invalid"),
            "startup discovers external packs and retains more than the old 16 definitions");
        var standalone = catalog.Single(pack => pack.Id == "second").LoadSprites();
        check(standalone.Resolve("wave") == "wave" && standalone.Manifest.Animations["wave"].FrameCount == 2 &&
            standalone.Resolve("Missing") == "Idle", "standalone nested animation paths load and optional clips fall back");
        check(standalone.Resolve("wall_bonk") == "wall_bonk" && standalone.Manifest.Animations["wall_bonk"].FrameCount == 2,
            "a character pack can map its own Wall Bonk strip in character.json");
        using var app = new PetApplication(settings: settings, dataDirectory: dataDirectory);
        check(app.ActiveCharacters.Count == 2 && app.ActiveCharacters.All(character => character.Id != "guest"), "startup enforces maximum simultaneous characters");
        app.SetCharacterEnabled("usagi", false, false);
        check(app.ActiveCharacters.Count == 2 && app.ActiveCharacters.Any(character => character.Id == "guest" && character.Movement.WalkSpeed == 70),
            "character toggle fills the freed slot with an independently configured pack");
        app.SetCharacterEnabled("guest", false, false);
        app.SetCharacterEnabled("second", true, false);
        check(app.ActiveCharacters.Count == 2 && app.ActiveCharacters.All(character => character.Id != "guest") &&
            app.ActiveCharacters.Any(character => character.Id == "second"), "disabling and re-enabling external characters updates simulation roster");
    }
}

