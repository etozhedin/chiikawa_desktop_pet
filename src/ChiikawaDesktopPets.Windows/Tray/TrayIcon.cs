using System.Runtime.InteropServices;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Rendering;

namespace ChiikawaDesktopPets.Windows.Tray;

internal readonly record struct CharacterMenuEntry(string Name, string Id, bool Enabled, bool Active, bool Failed);

internal sealed class TrayIcon : IDisposable
{
    public const uint CallbackMessage = Win32.WM_APP + 1;
    public const uint FirstCharacterCommand = 1000;
    public readonly uint TaskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");
    private Win32.NOTIFYICONDATA _data;
    private readonly nint _icon;
    public TrayIcon(nint owner)
    {
        var bytes = SpriteAssets.Resource("app.ico");
        var offset = BitConverter.ToInt32(bytes, 18); var size = BitConverter.ToInt32(bytes, 14);
        var image = new byte[size]; Array.Copy(bytes, offset, image, 0, size);
        _icon = Win32.CreateIconFromResourceEx(image, (uint)size, true, 0x30000, 32, 32, 0);
        _data = new() { Size = (uint)Marshal.SizeOf<Win32.NOTIFYICONDATA>(), Hwnd = owner, Id = 1, Flags = 1 | 2 | 4,
            Callback = CallbackMessage, Icon = _icon != 0 ? _icon : Win32.LoadIcon(0, 32512), Tip = "Chiikawa Desktop Pets — right-click for controls", Info = "", InfoTitle = "" };
        Restore();
    }
    public void Restore() => Win32.Shell_NotifyIcon(0, ref _data);
    public uint ShowMenu(PetSettings settings, bool paused, IReadOnlyList<CharacterMenuEntry> characters)
    {
        var menu = Win32.CreatePopupMenu();
        var mode = Win32.CreatePopupMenu(); var visibility = Win32.CreatePopupMenu();
        try
        {
            Add(menu, 1, "Show Pets", settings.ShowPets); Add(menu, 2, "Hide Pets", !settings.ShowPets);
            Add(menu, 3, paused ? "Resume" : "Pause"); Win32.AppendMenu(menu, 0x800, 0, null);
            Add(mode, 10, "Eco · 15 FPS", settings.PerformanceMode == PerformanceMode.Eco);
            Add(mode, 11, "Balanced · 30 FPS", settings.PerformanceMode == PerformanceMode.Balanced);
            Add(mode, 12, "Active · 60 FPS", settings.PerformanceMode == PerformanceMode.Active);
            Win32.AppendMenu(menu, 0x10, (nuint)mode, "Performance Mode");
            PopulateCharacters(visibility, characters);
            var active = characters.Count(character => character.Active);
            Win32.AppendMenu(menu, 0x10, (nuint)visibility, $"Characters ({active}/{settings.MaxActiveCharacters} active)");
            Win32.AppendMenu(menu, 0x800, 0, null);
            Add(menu, 30, "Settings…"); Add(menu, 31, "Bring pets back to screen");
            Win32.AppendMenu(menu, 0x800, 0, null); Add(menu, 99, "Exit");
            Win32.GetCursorPos(out var cursor); Win32.SetForegroundWindow(_data.Hwnd);
            var result = Win32.TrackPopupMenu(menu, 0x100 | 2, cursor.X, cursor.Y, 0, _data.Hwnd, 0);
            Win32.PostMessage(_data.Hwnd, 0, 0, 0);
            return result;
        }
        finally { Win32.DestroyMenu(menu); } // also destroys both attached submenus
    }
    private static void PopulateCharacters(nint menu, IReadOnlyList<CharacterMenuEntry> characters)
    {
        const int pageSize = 20;
        if (characters.Count == 0) Win32.AppendMenu(menu, 1, 0, "No character packs found");
        for (int start = 0; start < characters.Count; start += pageSize)
        {
            var end = Math.Min(characters.Count, start + pageSize);
            var page = menu;
            if (characters.Count > pageSize)
            {
                page = Win32.CreatePopupMenu();
                if (page == 0) continue;
                if (!Win32.AppendMenu(menu, 0x10, (nuint)page, $"Characters {start + 1}–{end}"))
                { Win32.DestroyMenu(page); continue; }
            }
            for (int i = start; i < end; i++)
            {
                var character = characters[i];
                var suffix = character.Failed ? " (unavailable)" : character.Enabled && !character.Active ? " (waiting)" : "";
                var label = character.Name.Replace("&", "&&", StringComparison.Ordinal) + suffix;
                var flags = (character.Enabled ? 8u : 0) | (character.Failed ? 1u : 0);
                Win32.AppendMenu(page, flags, FirstCharacterCommand + (uint)i, label);
            }
        }
    }
    private static void Add(nint menu, uint id, string title, bool check = false) => Win32.AppendMenu(menu, check ? 8u : 0u, id, title);
    public void Dispose() { Win32.Shell_NotifyIcon(2, ref _data); if (_icon != 0) Win32.DestroyIcon(_icon); }
}
