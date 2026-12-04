using System.Globalization;
using System.Text;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.Application;

internal sealed class SettingsWindow : NativeWindow
{
    private readonly PetSettings _settings;
    private readonly Action<PetSettings> _save;
    private readonly Action _closed;
    private readonly Dictionary<int, nint> _controls = new();
    private double _dpi = 1;
    public SettingsWindow(PetSettings settings, Action<PetSettings> save, Action closed)
    {
        _settings = System.Text.Json.JsonSerializer.Deserialize(System.Text.Json.JsonSerializer.Serialize(settings, SettingsJsonContext.Default.PetSettings), SettingsJsonContext.Default.PetSettings)!;
        _save = save; _closed = closed;
        Create("Chiikawa Desktop Pets — Settings", 0, 0x00c80000, 140, 80, 640, 738);
        _dpi = Win32.GetDpiForWindow(Handle) / 96.0;
        Win32.SetWindowPos(Handle, 0, 0, 0, S(640), S(738), Win32.SWP_NOMOVE | 4);
        Label("DESKTOP COMPANIONS", 20, 16, 580);
        Label("Changes apply immediately when you save. All speeds are pixels per second at 100% DPI.", 20, 42, 590);
        Check(101, "Show Usagi", settings.ShowUsagi, 20, 75);
        Check(102, "Show Momonga", settings.ShowMomonga, 310, 75);
        Check(103, "Enable character interactions", settings.EnableInteractions, 20, 104);
        Check(104, "Walk on application windows", settings.EnableWindowPlatforms, 310, 104);
        Check(105, "Pause and hide in fullscreen apps", settings.PauseOnFullscreen, 20, 133);
        Check(106, "Start with Windows (current EXE path)", settings.StartWithWindows, 310, 133);
        Label("Performance mode", 20, 171, 150);
        var mode = Control("COMBOBOX", "", 107, 180, 166, 130, 160, 3 | 0x200000 | Win32.WS_TABSTOP);
        foreach (var item in new[] { "Eco", "Balanced", "Active" }) Win32.SendText(mode, 0x143, 0, item);
        Win32.SendMessage(mode, 0x14e, (nuint)settings.PerformanceMode, 0);
        Edit(112, "Maximum active pets", settings.MaxActiveCharacters, 310, 166);
        Edit(108, "Global size", settings.CharacterScale, 20, 207);
        Edit(109, "Gravity", settings.Gravity, 310, 207);
        Edit(110, "Usagi size", settings.UsagiScale, 20, 240);
        Edit(111, "Momonga size", settings.MomongaScale, 310, 240);
        Label("USAGI · energetic", 20, 289, 280); Label("MOMONGA · gentle", 310, 289, 280);
        Profile(settings.Usagi, 200, 20); Profile(settings.Momonga, 300, 310);
        Label("Temporary artwork is included. Local PNG overrides can be placed in the AppData assets folder.", 20, 612, 590);
        Label("No sound is played. Startup is off by default. Right-click either pet for the tray menu.", 20, 635, 590);
        Control("BUTTON", "Save", 1, 397, 665, 95, 29, 1 | Win32.WS_TABSTOP);
        Control("BUTTON", "Cancel", 2, 504, 665, 95, 29, Win32.WS_TABSTOP);
        Win32.ShowWindow(Handle, 5);
        Win32.SetWindowPos(Handle, 0, 0, 0, 0, 0, 1 | 2 | 4 | 0x40);
        Win32.SetForegroundWindow(Handle);
    }
    private int S(int value) => (int)Math.Round(value * _dpi);
    private nint Control(string cls, string text, int id, int x, int y, int width, int height, uint style = 0)
    {
        var hwnd = Win32.CreateWindowEx(cls == "EDIT" ? 0x200u : 0, cls, text, Win32.WS_CHILD | Win32.WS_VISIBLE | style,
            S(x), S(y), S(width), S(height), Handle, id, Win32.GetModuleHandle(null), 0);
        Win32.SendMessage(hwnd, 0x30, (nuint)Win32.GetStockObject(17), 1);
        if (id != 0) _controls[id] = hwnd;
        return hwnd;
    }
    private void Label(string text, int x, int y, int width) => Control("STATIC", text, 0, x, y, width, 24);
    private void Check(int id, string text, bool value, int x, int y)
    { var hwnd = Control("BUTTON", text, id, x, y, 290, 24, 3 | Win32.WS_TABSTOP); Win32.SendMessage(hwnd, 0xf1, value ? 1u : 0u, 0); }
    private void Edit(int id, string label, double value, int x, int y)
    { Label(label, x, y + 3, 170); Control("EDIT", value.ToString("0.##", CultureInfo.InvariantCulture), id, x + 176, y, 94, 24, 0x80 | Win32.WS_TABSTOP); }
    private void Profile(BehaviorProfile p, int id, int x)
    {
        Edit(id, "Walk speed", p.WalkSpeed, x, 321); Edit(id + 1, "Run speed", p.RunSpeed, x, 353);
        Edit(id + 2, "Jump impulse", p.JumpImpulse, x, 385); Edit(id + 3, "Jump chance (0–1)", p.JumpChance, x, 417);
        Edit(id + 4, "Idle min (seconds)", p.IdleMin, x, 449); Edit(id + 5, "Idle max (seconds)", p.IdleMax, x, 481);
        Edit(id + 6, "Jump cooldown (seconds)", p.JumpCooldown, x, 513); Edit(id + 7, "Run chance (0–1)", p.RunChance, x, 545);
    }
    private bool Checked(int id) => Win32.SendMessage(_controls[id], 0xf0, 0, 0) != 0;
    private double Number(int id)
    {
        var text = new StringBuilder(100); Win32.GetWindowText(_controls[id], text, 100);
        if (!double.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            throw new FormatException("Please enter finite numbers, using a decimal point when needed.");
        return value;
    }
    private void ReadProfile(BehaviorProfile p, int id)
    { p.WalkSpeed = Number(id); p.RunSpeed = Number(id + 1); p.JumpImpulse = Number(id + 2); p.JumpChance = Number(id + 3); p.IdleMin = Number(id + 4); p.IdleMax = Number(id + 5); p.JumpCooldown = Number(id + 6); p.RunChance = Number(id + 7); }
    protected override nint OnMessage(uint msg, nuint wparam, nint lparam)
    {
        if (msg == Win32.WM_CLOSE || msg == Win32.WM_COMMAND && (wparam & 0xffff) == 2) { Dispose(); _closed(); return 0; }
        if (msg == Win32.WM_COMMAND && (wparam & 0xffff) == 1)
        {
            try
            {
                _settings.ShowUsagi = Checked(101); _settings.ShowMomonga = Checked(102);
                _settings.EnableInteractions = Checked(103); _settings.EnableWindowPlatforms = Checked(104);
                _settings.PauseOnFullscreen = Checked(105); _settings.StartWithWindows = Checked(106);
                _settings.SetMode((PerformanceMode)(int)Win32.SendMessage(_controls[107], 0x147, 0, 0));
                _settings.CharacterScale = Number(108); _settings.Gravity = Number(109); _settings.UsagiScale = Number(110); _settings.MomongaScale = Number(111);
                var limit = Number(112);
                if (limit < 0 || limit > 64 || limit != Math.Truncate(limit)) throw new FormatException("Maximum active pets must be a whole number from 0 to 64.");
                _settings.MaxActiveCharacters = (int)limit;
                ReadProfile(_settings.Usagi, 200); ReadProfile(_settings.Momonga, 300); _settings.Validate();
                _save(_settings); Dispose(); _closed();
            }
            catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
            { Win32.MessageBox(Handle, e.Message, "Could not save settings", 0x30); }
            return 0;
        }
        return base.OnMessage(msg, wparam, lparam);
    }
}
