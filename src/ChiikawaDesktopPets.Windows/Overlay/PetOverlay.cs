using System.Diagnostics;
using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Rendering;

namespace ChiikawaDesktopPets.Windows.Overlay;

internal sealed class PetOverlay : NativeWindow
{
    public double SharedTime { get; set; }
    public Character Character { get; }
    public SpriteAssets Assets { get; }
    public LayeredRenderer Renderer { get; }
    private readonly AnimationPlayer _animation = new();
    private readonly Action<Character> _clampDrag;
    private readonly Action _showMenu;
    private readonly Func<IReadOnlyList<Platform>> _platforms;
    private readonly Action? _grabChanged;
    private readonly Func<Win32.POINT?> _readCursor;
    private readonly Func<double> _inputTime;
    private ShakeDetector? _shake;
    private bool _trackShake;
    private string? _grabShakeClip;
    private double _offsetX, _offsetY;
    private Win32.POINT _grabPoint;
    private bool _moved;
    private bool _shown;
    private bool _pointerVisualDirty;
    private bool _nextGrabAlternate;
    private bool _grabAlternate;
    private bool _observedDizzyEpisode;
    private bool _nextDizzyAlternate;
    private bool _dizzyAlternate;
    private bool _effectUnavailable;
    public PetEffectOverlay? Effect { get; private set; }
    public bool NeedsPointerRender => _shown && (Character.IsGrabbed || _pointerVisualDirty);

    public PetOverlay(Character pet, SpriteAssets assets, Action<Character> clampDrag, Action showMenu,
        Func<IReadOnlyList<Platform>>? platforms = null, Action? grabChanged = null, Func<Win32.POINT?>? readCursor = null,
        Func<double>? inputTime = null)
    {
        Character = pet; Assets = assets; _clampDrag = clampDrag; _showMenu = showMenu;
        _platforms = platforms ?? (() => Array.Empty<Platform>());
        _grabChanged = grabChanged;
        _readCursor = readCursor ?? (() => Win32.GetCursorPos(out var point) ? point : null);
        _inputTime = inputTime ?? (static () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        Character.HasWallTumbleAnimation = FindOptionalClip(assets, "wall_tumble") is not null;
        Character.WallFallDuration = FindOptionalClip(assets, "wall_fall") is { } fall
            ? Math.Min(3, fall.FrameCount * fall.FrameDuration) : 0;
        Character.WallBackLandDuration = FindOptionalClip(assets, "wall_back_land") is { } backLand
            ? Math.Min(3, backLand.FrameCount * backLand.FrameDuration) : 0;
        Character.WallGetUpDuration = (Character.HasWallTumbleAnimation || (Character.WallFallDuration > 0 && Character.WallBackLandDuration > 0)) &&
            FindOptionalClip(assets, "wall_get_up") is { } getUp
            ? Math.Min(3, getUp.FrameCount * getUp.FrameDuration) : 0;
        Renderer = new(assets);
        Create("Chiikawa — " + pet.Name, Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, Win32.WS_POPUP);
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }
    private static AnimationClip? FindOptionalClip(SpriteAssets assets, string id) =>
        assets.Manifest.Animations.ContainsKey(id) && assets.Resolve(id) == id ? assets.Manifest.Animations[id] : null;

    public void Render(double elapsed, double userScale, bool eco)
    {
        var dpi = Win32.GetDpiForWindow(Handle);
        var scale = userScale * (dpi == 0 ? 1 : dpi / 96.0);
        Renderer.Resize(Assets.Manifest.DisplayHeight * scale);
        Character.Scale = scale; Character.Width = Renderer.Width; Character.Height = Renderer.AnchorY;
        Draw(elapsed * (eco && !Character.IsGrabbed && Character.State != PetState.DizzyRecovery ? .65 : 1));
        UpdateEffect();
        _pointerVisualDirty = false;
    }
    private void UpdateEffect()
    {
        var effect = Character.State switch
        {
            PetState.Dizzy => PetEffectOverlay.DizzyStars,
            PetState.Sleep => PetEffectOverlay.SleepZzz,
            _ => null
        };
        if (!_shown || effect is null)
        {
            Effect?.Hide();
            return;
        }
        if (_effectUnavailable) return;
        try
        {
            var layer = Effect ??= new(Handle);
            var anchorX = Character.FacingLeft ? Renderer.Width - Renderer.AnchorX : Renderer.AnchorX;
            var centerX = Character.X + Renderer.Width * .5 - anchorX;
            if (Character.State == PetState.Sleep) centerX += Renderer.Width * (Character.FacingLeft ? -.15 : .15);
            layer.Render(effect, centerX, Renderer.VisibleTopY, Renderer.Height, Character.StateTime);
        }
        catch (Exception e) when (SpriteAssets.IsAssetError(e) || e is System.ComponentModel.Win32Exception)
        {
            Application.AppLog.Write(e);
            Effect?.Dispose();
            Effect = null;
            _effectUnavailable = true;
        }
    }
    private void Draw(double elapsed)
    {
        // Select once for the whole episode, retaining the pose if support disappears or the user re-grabs.
        if (Character.HasDizzyReaction && !_observedDizzyEpisode)
        {
            _dizzyAlternate = _nextDizzyAlternate && Assets.Manifest.Animations.ContainsKey("DizzyAlternate");
            _nextDizzyAlternate = !_nextDizzyAlternate;
        }
        _observedDizzyEpisode = Character.HasDizzyReaction;
        var requested = Character.IsGrabbed && _grabAlternate ? "GrabbedAlternate" : Character.AnimationId;
        if (Character.State == PetState.Dizzy && _dizzyAlternate) requested = "DizzyAlternate";
        if (Character.IsGrabbed && _trackShake && _grabShakeClip is { } shakeClip && _shake!.IsShaking(_inputTime()))
            requested = shakeClip;
        var id = Assets.Resolve(requested);
        var clip = Assets.Manifest.Animations[id];
        double? playbackTime = Character.Interaction is { Cancelled: false } session ? SharedTime - session.Start : null;
        if (Character.IsWallBonking) playbackTime = Character.WallBonkTime;
        else if (Character.State == PetState.DropDown) playbackTime ??= Character.StateTime;
        double? edgeX = null;
        double? edgeY = null;
        if (Character.Attachment is { } attachment && Character.State is PetState.ClimbUp or PetState.ClimbDown)
        {
            playbackTime = clip.ClimbPlaybackTime(attachment.ClimbTravel, Character.State == PetState.ClimbDown);
            if (!attachment.EnteringDescent || attachment.Elapsed >= .35)
            {
                edgeX = attachment.Edge.X;
                edgeY = Character.Y - Character.Height * ClimbingSystem.HandHeight;
            }
        }
        else if (Character.Attachment is { } corner && Character.State is PetState.HangOnLedge or PetState.PullUp)
        {
            playbackTime = corner.Elapsed;
            edgeX = corner.Edge.X;
            edgeY = corner.Edge.WindowTop;
        }
        _animation.Update(requested, clip, elapsed, playbackTime,
            forceLoop: Character.IsGrabbed || Character.State == PetState.Dizzy,
            forceOnce: Character.IsWallBonking || Character.State == PetState.DizzyRecovery);
        if (clip.Interruptible || _animation.Finished) Character.ProtectedAnimationId = null;
        else Character.ProtectedAnimationId = requested;
        try { Renderer.Draw(Handle, Character.X, Character.Y, id, _animation.Frame, Character.FacingLeft, edgeX, edgeY); }
        catch (Exception e) when (clip.Sheet is not null && SpriteAssets.IsAssetError(e))
        {
            Assets.Reject(id, e);
            Draw(0);
        }
    }
    public void SetVisible(bool visible)
    {
        if (_shown == visible) return;
        if (!visible)
        {
            CancelDrag();
            Effect?.Hide();
        }
        Win32.ShowWindow(Handle, visible ? 4 : 0);
        // Explicit visibility is also reliable when a launcher supplied STARTF_USESHOWWINDOW/SW_HIDE.
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, 1 | 2 | 0x10 | (visible ? 0x40u : 0x80u));
        _shown = visible;
    }
    private void CancelDrag(bool pointerUp = false)
    {
        if (!Character.IsGrabbed) return;
        _trackShake = false;
        _grabShakeClip = null;
        PhysicsEngine.Release(Character, _platforms(), pointerUp ? _inputTime() : null);
        if (pointerUp && !Character.HasDizzyReaction) Character.PointerTrigger = _moved ? "release" : "mouse";
        _pointerVisualDirty = true;
        if (Win32.GetCapture() == Handle) Win32.ReleaseCapture();
    }
    public void CancelGrab() => CancelDrag();
    protected override nint OnMessage(uint msg, nuint wparam, nint lparam)
    {
        switch (msg)
        {
            case Win32.WM_MOUSEACTIVATE: return 3; // MA_NOACTIVATE; preserve foreground app
            case Win32.WM_NCHITTEST:
                var point = new Win32.POINT(unchecked((short)(lparam.ToInt64() & 0xffff)), unchecked((short)((lparam.ToInt64() >> 16) & 0xffff)));
                Win32.ScreenToClient(Handle, ref point);
                return Renderer.Hit(point.X, point.Y) ? 1 : -1;
            case Win32.WM_LBUTTONDOWN:
                if (!Character.IsGrabbed && _readCursor() is { } down)
                {
                    _grabPoint = down;
                    _moved = false;
                    _offsetX = Character.X - down.X + Assets.Manifest.GrabOffsetX * Character.Scale;
                    _offsetY = Character.Y - down.Y + Assets.Manifest.GrabOffsetY * Character.Scale;
                    Character.BeginDrag();
                    Effect?.Hide();
                    Win32.SetCapture(Handle);
                    if (Win32.GetCapture() != Handle) CancelDrag();
                    else
                    {
                        _grabAlternate = _nextGrabAlternate && Assets.Manifest.Animations.ContainsKey("GrabbedAlternate");
                        _nextGrabAlternate = !_nextGrabAlternate;
                        var shakeClip = _grabAlternate ? "GrabbedAlternateShake" : "GrabbedShake";
                        _grabShakeClip = FindOptionalClip(Assets, shakeClip) is null ? null : shakeClip;
                        var time = _inputTime();
                        _trackShake = DizzyReaction.CanTrackGrab(Character, time) || (Character.ShakeReaction.Enabled && _grabShakeClip is not null);
                        if (_trackShake) (_shake ??= new ShakeDetector()).Reset(down.X, down.Y, time);
                        _animation.Reset();
                        _grabChanged?.Invoke();
                    }
                }
                return 0;
            case Win32.WM_MOUSEMOVE:
                if (Character.IsGrabbed && _readCursor() is { } cursor)
                {
                    if (_trackShake)
                    {
                        var time = _inputTime();
                        if (_shake!.Observe(cursor.X, cursor.Y, time, Character.ShakeReaction))
                        {
                            DizzyReaction.MarkShaken(Character, time);
                            if (_grabShakeClip is null) _trackShake = false;
                        }
                    }
                    if (Math.Abs(cursor.X - _grabPoint.X) + Math.Abs(cursor.Y - _grabPoint.Y) >= 4) _moved = true;
                    Character.X = cursor.X + _offsetX;
                    Character.Y = cursor.Y + _offsetY;
                    _clampDrag(Character);
                    Renderer.Move(Handle, Character.X, Character.Y);
                }
                return 0;
            case Win32.WM_LBUTTONUP: CancelDrag(true); return 0;
            case Win32.WM_CAPTURECHANGED: CancelDrag(); return 0;
            case Win32.WM_RBUTTONUP: _showMenu(); return 0;
            case Win32.WM_DPICHANGED: return 0; // Render applies physical dimensions at the new DPI, preserving feet.
            case Win32.WM_CLOSE: return 0;
        }
        return base.OnMessage(msg, wparam, lparam);
    }
    public override void Dispose() { CancelDrag(); Effect?.Dispose(); base.Dispose(); Renderer.Dispose(); }
}

