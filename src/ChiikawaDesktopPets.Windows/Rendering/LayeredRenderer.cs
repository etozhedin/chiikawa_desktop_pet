using System.ComponentModel;
using System.Runtime.InteropServices;
using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.Rendering;

internal sealed class LayeredRenderer(SpriteAssets assets) : IDisposable
{
    private readonly Dictionary<(string, int, bool), byte[]> _frames = new();
    private nint _dc, _bitmap, _oldBitmap, _bits;
    private int _lastX = int.MinValue, _lastY = int.MinValue;
    private int _firstVisibleRow = -1;
    private bool _displayedFlip;
    private byte[]? _current;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public double Scale { get; private set; }
    public double AnchorX => assets.Manifest.AnchorX * Scale;
    public double AnchorY => assets.Manifest.AnchorY * Scale;
    public int VisibleTopY
    {
        get
        {
            if (_firstVisibleRow < 0 && _current is { } pixels)
            {
                int alpha = 3;
                while (alpha < pixels.Length && pixels[alpha] == 0) alpha += 4;
                _firstVisibleRow = alpha < pixels.Length ? alpha / 4 / Width : 0;
            }
            return _lastY + Math.Max(0, _firstVisibleRow);
        }
    }
    public long BitmapUploads { get; private set; }
    public void Resize(double displayHeight, int minimumHeight = 24)
    {
        var maxHeight = Math.Min(768, 768 * assets.Manifest.FrameHeight / assets.Manifest.FrameWidth);
        var height = Math.Clamp((int)Math.Round(displayHeight), Math.Min(minimumHeight, maxHeight), maxHeight);
        if (Height == height) return;
        FreeSurface(); _frames.Clear(); _current = null;
        Height = height; Scale = (double)height / assets.Manifest.FrameHeight;
        Width = Math.Max(1, (int)Math.Round(assets.Manifest.FrameWidth * Scale));
        _dc = Win32.CreateCompatibleDC(0);
        var header = new Win32.BITMAPINFOHEADER { Size = 40, Width = Width, Height = -Height, Planes = 1, BitCount = 32 };
        _bitmap = Win32.CreateDIBSection(_dc, ref header, 0, out _bits, 0, 0);
        if (_dc == 0 || _bitmap == 0 || _bits == 0) { FreeSurface(); throw new Win32Exception(); }
        _oldBitmap = Win32.SelectObject(_dc, _bitmap);
    }
    public void Draw(nint hwnd, double footX, double footY, string state, int frame, bool flip,
        double? edgeX = null, double? edgeY = null)
    {
        var key = (state, frame, flip);
        if (!_frames.TryGetValue(key, out var pixels))
        {
            // Bound memory for very large custom sprites; normal two-pet cache is roughly 6 MB.
            if ((long)(_frames.Count + 1) * Width * Height * 4 > 6 * 1024 * 1024) _frames.Clear();
            pixels = BuildFrame(state, frame, flip); _frames.Add(key, pixels);
        }
        var anchorX = flip ? Width - AnchorX : AnchorX;
        var left = footX - anchorX;
        var top = footY - AnchorY;
        var clip = assets.Manifest.Animations[state];
        if (edgeX is { } contactX && edgeY is { } contactY && clip.ContactAnchors is { } contacts)
        {
            var contact = contacts[frame];
            var scaledX = (contact.X + clip.OffsetX) * Scale;
            left = contactX - (flip ? Width - scaledX : scaledX);
            top = contactY - (contact.Y + clip.OffsetY) * Scale;
        }
        else if (edgeX is { } edge && clip.ClimbGripX is { } grip)
        {
            var scaledGrip = (grip + clip.OffsetX) * Scale;
            left = edge - (flip ? Width - scaledGrip : scaledGrip);
        }
        int x = (int)Math.Round(left), y = (int)Math.Round(top);
        if (!ReferenceEquals(_current, pixels))
        {
            Marshal.Copy(pixels, 0, _bits, pixels.Length);
            var destination = new Win32.POINT(x, y); var source = new Win32.POINT(0, 0); var size = new Win32.SIZE(Width, Height);
            var blend = new Win32.BLENDFUNCTION { Alpha = 255, Format = 1 };
            if (!Win32.UpdateLayeredWindow(hwnd, 0, ref destination, ref size, _dc, ref source, 0, ref blend, 2)) throw new Win32Exception();
            _current = pixels; _displayedFlip = flip; _firstVisibleRow = -1; BitmapUploads++;
            _lastX = x; _lastY = y;
        }
        else MoveWindow(hwnd, x, y);
    }
    public void Move(nint hwnd, double footX, double footY)
    {
        if (_current is null) return;
        var anchorX = _displayedFlip ? Width - AnchorX : AnchorX;
        MoveWindow(hwnd, (int)Math.Round(footX - anchorX), (int)Math.Round(footY - AnchorY));
    }

    private void MoveWindow(nint hwnd, int x, int y)
    {
        if (x == _lastX && y == _lastY) return;
        if (Win32.SetWindowPos(hwnd, 0, x, y, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | 4))
        {
            _lastX = x;
            _lastY = y;
        }
    }
    public bool Hit(int x, int y) => _current is not null && x >= 0 && y >= 0 && x < Width && y < Height && _current[(y * Width + x) * 4 + 3] != 0;
    private byte[] BuildFrame(string state, int frame, bool flip)
    {
        var clip = assets.Manifest.Animations[state];
        var fw = assets.Manifest.FrameWidth; var fh = assets.Manifest.FrameHeight;
        var sx = (clip.StartFrame + frame) * fw; var sy = clip.Row * fh;
        var result = new byte[Width * Height * 4];
        var sheet = assets.GetSheet(state); var input = sheet.Pixels; var stride = sheet.Width * 4;
        // Bilinear resampling in premultiplied space prevents dark/white fringes around transparent edges.
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            double fx = ((flip ? Width - 1 - x : x) + .5) / Scale - .5 - clip.OffsetX;
            double fy = (y + .5) / Scale - .5 - clip.OffsetY;
            if (fx < 0 || fy < 0 || fx > fw - 1 || fy > fh - 1) continue;
            int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, fw - 1), y1 = Math.Min(y0 + 1, fh - 1);
            double ax = fx - x0, ay = fy - y0;
            for (int c = 0; c < 4; c++)
            {
                var top = input[(sy + y0) * stride + (sx + x0) * 4 + c] * (1 - ax) + input[(sy + y0) * stride + (sx + x1) * 4 + c] * ax;
                var bottom = input[(sy + y1) * stride + (sx + x0) * 4 + c] * (1 - ax) + input[(sy + y1) * stride + (sx + x1) * 4 + c] * ax;
                result[(y * Width + x) * 4 + c] = (byte)Math.Clamp((int)Math.Round(top * (1 - ay) + bottom * ay), 0, 255);
            }
            // Remove nearly invisible pixels so hit testing follows the perceptible outline.
            if (result[(y * Width + x) * 4 + 3] < 12) Array.Clear(result, (y * Width + x) * 4, 4);
        }
        return result;
    }
    private void FreeSurface()
    {
        if (_dc != 0 && _oldBitmap != 0) Win32.SelectObject(_dc, _oldBitmap);
        if (_bitmap != 0) Win32.DeleteObject(_bitmap);
        if (_dc != 0) Win32.DeleteDC(_dc);
        _dc = _bitmap = _oldBitmap = _bits = 0;
    }
    public void Dispose() { FreeSurface(); _frames.Clear(); }
}

