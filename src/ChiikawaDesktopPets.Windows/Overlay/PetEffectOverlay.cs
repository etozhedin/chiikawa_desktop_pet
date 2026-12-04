using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Rendering;

namespace ChiikawaDesktopPets.Windows.Overlay;

internal sealed class PetEffectOverlay : NativeWindow
{
    internal const string AssetName = "effects", DizzyStars = "DizzyStars", SleepZzz = "SleepZzz";
    private static readonly Lazy<SpriteAssets> Assets = new(() => SpriteAssets.Load(AssetName));
    public LayeredRenderer Renderer { get; }
    private bool _visible;

    public PetEffectOverlay(nint owner)
    {
        Renderer = new(Assets.Value);
        // Keep the effect click-through at the window level, including its opaque pixels.
        Create("Chiikawa — Pet Effect", Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT |
            Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, Win32.WS_POPUP, owner: owner);
    }

    public void Render(string effect, double centerX, double headTopY, double petHeight, double stateTime)
    {
        if (Assets.Value.Resolve(effect) != effect)
        {
            Hide();
            return;
        }
        var clip = Assets.Value.Manifest.Animations[effect];
        var frame = (int)(stateTime / clip.FrameDuration) % clip.FrameCount;
        Renderer.Resize(petHeight * .28, minimumHeight: 12);
        Renderer.Draw(Handle, centerX, headTopY + petHeight * .018, effect, frame, false);
        if (_visible) return;
        if (!Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW))
            throw new System.ComponentModel.Win32Exception();
        _visible = true;
    }

    public void Hide()
    {
        if (!_visible) return;
        Win32.ShowWindow(Handle, 0);
        _visible = false;
    }

    protected override nint OnMessage(uint msg, nuint wparam, nint lparam) =>
        msg == Win32.WM_NCHITTEST ? -1 : base.OnMessage(msg, wparam, lparam);

    public override void Dispose()
    {
        base.Dispose();
        Renderer.Dispose();
    }
}
