using System.Diagnostics;
using System.Text.Json;
using ChiikawaDesktopPets.Core;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Overlay;
using ChiikawaDesktopPets.Windows.Rendering;
using ChiikawaDesktopPets.Windows.Tray;
using ChiikawaDesktopPets.Windows.WindowTracking;
using Microsoft.Win32;
using ChiikawaDesktopPets.Windows.Diagnostics;

namespace ChiikawaDesktopPets.Windows.Application;

internal sealed class PetApplication : NativeWindow
{
    private sealed record ActiveCharacter(CharacterPack Pack, PetOverlay Overlay);
    private PetSettings _settings;
    private readonly Simulation _simulation = new() { Registry = new InteractionRegistry() };
    private readonly WindowTracker _tracker = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly CursorMonitor _cursor;
    private readonly TrayIcon _tray;
    private readonly List<CharacterPack> _catalog;
    private readonly List<ActiveCharacter> _active = [];
    private int _seed = Environment.TickCount;
    internal IReadOnlyList<Character> ActiveCharacters => _simulation.Characters;
    private SettingsWindow? _settingsWindow;
    private double _previous, _lastEnvironment, _lastFullscreen;
    private bool _paused, _fullscreen, _suspended, _wasStopped;
    private bool _observeCursor;
    private uint _timerInterval;
    private readonly double _exitAfter;
    private readonly string? _report;
    private long _ticks;
    public PetApplication(double exitAfter = 0, string? report = null, bool showSettings = false, PetSettings? settings = null, string? dataDirectory = null)
    {
        _exitAfter = exitAfter; _report = report;
        _cursor = new(_clock);
        _settings = settings ?? SettingsStore.Load(AppLog.SettingsPath);
        _settings.Validate();
        Create("Chiikawa Desktop Pets — controller", Win32.WS_EX_TOOLWINDOW, 0);
        _tray = new(Handle);
        _catalog = CharacterCatalog.Discover(_settings, dataDirectory ?? AppLog.DirectoryPath);
        _tracker.Refresh(0, _settings.EnableWindowPlatforms, true);
        ApplySettings(_settings, false);
        _previous = _clock.Elapsed.TotalSeconds;
        UpdateTimer(false);
        if (showSettings) OpenSettings();
    }

    private void UpdateActiveCharacters()
    {
        var desired = _catalog.Where(pack => !pack.Failed && pack.Enabled(_settings)).Take(_settings.MaxActiveCharacters).ToHashSet();
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            var current = _active[i];
            if (desired.Contains(current.Pack)) continue;
            if (current.Overlay.Character.Interaction is { } session) session.Cancelled = true;
            _simulation.Interactions.Forget(current.Pack.Id);
            current.Overlay.Dispose();
            _active.RemoveAt(i);
        }

        var retained = _active.ToDictionary(active => active.Pack.Id, StringComparer.OrdinalIgnoreCase);
        _active.Clear();
        _simulation.Characters.Clear();
        foreach (var pack in _catalog)
        {
            if (_active.Count >= _settings.MaxActiveCharacters) break;
            if (pack.Failed || !pack.Enabled(_settings)) continue;
            if (!retained.TryGetValue(pack.Id, out var active))
            {
                try
                {
                    var assets = pack.LoadSprites();
                    var definition = pack.Definition;
                    var character = new Character(definition.Id, definition.Name, _seed++)
                    { Physics = definition.Physics, Behavior = definition.Behavior, Movement = pack.Movement(_settings) };
                    Spawn(character, _active.Count, Math.Max(2, desired.Count));
                    var overlay = new PetOverlay(character, assets, p => PhysicsEngine.RecoverToScreens(p, _tracker.WorkAreas),
                        ShowMenu, () => _tracker.Platforms, () => { if (_paused) UpdateTimer(false); }, _cursor.ReadForInput);
                    active = new(pack, overlay);
                }
                catch (Exception e) when (SpriteAssets.IsAssetError(e))
                {
                    pack.Failed = true;
                    AppLog.Write(e);
                    continue;
                }
            }
            active.Overlay.Character.Movement = pack.Movement(_settings);
            active.Overlay.Character.MouseAvoidance = _settings.MouseAvoidance.TryGetValue(pack.Id, out var avoidance)
                ? avoidance : pack.Definition.MouseAvoidance;
            active.Overlay.Character.ShakeReaction = _settings.ShakeReaction.TryGetValue(pack.Id, out var shake)
                ? shake : pack.Definition.ShakeReaction;
            active.Overlay.Character.WallCollision = _settings.WallCollision.TryGetValue(pack.Id, out var wallCollision)
                ? wallCollision : pack.Definition.WallCollision;
            _active.Add(active);
            _simulation.Characters.Add(active.Overlay.Character);
        }
        _simulation.Registry!.Update(_settings.Interactions, _active.Select(active => active.Pack.Definition));
        _observeCursor = _simulation.Characters.Any(character => character.MouseAvoidance.Enabled);
    }
    public int Run()
    {
        int result;
        while ((result = Win32.GetMessage(out var msg, 0, 0, 0)) > 0)
        {
            if (_settingsWindow is not null && Win32.IsDialogMessage(_settingsWindow.Handle, ref msg)) continue;
            Win32.TranslateMessage(ref msg); Win32.DispatchMessage(ref msg);
        }
        return result < 0 ? 1 : 0;
    }
    private void UpdateTimer(bool stopped)
    {
        var interval = stopped ? 500u : (uint)Math.Ceiling(1000.0 / _settings.EffectiveFps);
        if (interval == _timerInterval) return;
        Win32.KillTimer(Handle, 1);
        if (Win32.SetTimer(Handle, 1, interval, 0) == 0) throw new System.ComponentModel.Win32Exception();
        _timerInterval = interval;
    }
    private void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var elapsed = now - _previous; _previous = now; _ticks++;
        if (_exitAfter > 0 && now >= _exitAfter) { Exit(); return; }
        if (now - _lastFullscreen >= .5)
        { _fullscreen = _settings.PauseOnFullscreen && FullscreenDetector.IsFullscreen(); _lastFullscreen = now; }
        var hidden = !_settings.ShowPets || _fullscreen || _suspended;
        var stopped = hidden || _paused || _active.Count == 0;
        foreach (var active in _active) active.Overlay.SetVisible(!hidden);
        _tracker.Refresh(now, _settings.EnableWindowPlatforms);
        if (stopped)
        {
            _simulation.Clock.Reset();
            _simulation.ResetCursorObservation();
            _cursor.Reset();
            _wasStopped = true;
            UpdateTimer(hidden || !RenderPointerFeedback(elapsed));
            return;
        }
        UpdateTimer(false);
        if (_wasStopped) { elapsed = 0; _wasStopped = false; }
        var cursorMotion = _observeCursor ? _cursor.Observe(now) : null;
        _simulation.Advance(elapsed, _tracker.Platforms, _settings, _tracker.Edges, cursorMotion,
            new EscapeGeometry(_tracker.WindowBounds, _tracker.WorkAreas));
        if (now - _lastEnvironment >= .5)
        {
            foreach (var character in _simulation.Characters) PhysicsEngine.RecoverToScreens(character, _tracker.WorkAreas);
            _lastEnvironment = now;
        }
        foreach (var active in _active)
        {
            active.Overlay.SharedTime = _simulation.Interactions.Time;
            Render(active, elapsed > .25 ? 0 : elapsed);
        }
    }
    private void Render(ActiveCharacter active, double elapsed) => active.Overlay.Render(elapsed,
        _settings.CharacterScale * active.Pack.Scale(_settings), _settings.PerformanceMode == PerformanceMode.Eco);

    private bool RenderPointerFeedback(double elapsed)
    {
        var drew = false;
        var delta = elapsed > .25 ? 0 : elapsed;
        foreach (var active in _active)
        {
            if (!active.Overlay.NeedsPointerRender) continue;
            Render(active, delta);
            drew = true;
        }
        return drew;
    }
    private void ResetPositions()
    {
        for (int i = 0; i < _active.Count; i++)
        {
            var overlay = _active[i].Overlay;
            overlay.CancelGrab();
            Spawn(overlay.Character, i, _active.Count);
        }
    }

    private void Spawn(Character character, int index, int count)
    {
        if (_tracker.WorkAreas.Count > 0)
        {
            var screen = _tracker.WorkAreas[0];
            character.X = screen.Left + screen.Width * (.30 + .40 * (index + .5) / count);
            character.Y = screen.Bottom - 80;
        }
        if (character.Interaction is { } session) session.Cancelled = true;
        character.ClearInteraction();
        character.Attachment = null;
        character.Support = null;
        character.Grounded = false;
        character.EndDrag();
    }
    private void ShowMenu()
    {
        var activeIds = _active.Select(active => active.Pack.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = _catalog.Select(pack => new CharacterMenuEntry(pack.Definition.Name, pack.Id, pack.Enabled(_settings),
            activeIds.Contains(pack.Id), pack.Failed)).ToArray();
        var command = _tray.ShowMenu(_settings, _paused, entries);
        if (command >= TrayIcon.FirstCharacterCommand && command - TrayIcon.FirstCharacterCommand < entries.Length)
        {
            var index = (int)(command - TrayIcon.FirstCharacterCommand);
            SetCharacterEnabled(entries[index].Id, !entries[index].Enabled, true);
            Tick();
            return;
        }
        switch (command)
        {
            case 1: _settings.ShowPets = true; break;
            case 2: _settings.ShowPets = false; break;
            case 3: _paused = !_paused; break;
            case 10: _settings.SetMode(PerformanceMode.Eco); break;
            case 11: _settings.SetMode(PerformanceMode.Balanced); break;
            case 12: _settings.SetMode(PerformanceMode.Active); break;
            case 30: OpenSettings(); return;
            case 31: ResetPositions(); break;
            case 99: Exit(); return;
            default: return;
        }
        ApplySettings(_settings, true); Tick();
    }

    internal void SetCharacterEnabled(string id, bool enabled, bool persist)
    {
        var pack = _catalog.Find(pack => string.Equals(pack.Id, id, StringComparison.OrdinalIgnoreCase));
        if (pack is null || pack.Failed) return;
        pack.SetEnabled(_settings, enabled);
        ApplySettings(_settings, persist);
    }
    private void OpenSettings()
    {
        if (_settingsWindow is not null) { Win32.SetForegroundWindow(_settingsWindow.Handle); return; }
        _settingsWindow = new(_settings, settings =>
        {
            settings.CharacterEnabled = _settings.CharacterEnabled;
            ApplySettings(settings, true);
        }, () => _settingsWindow = null);
    }
    private void ApplySettings(PetSettings settings, bool persist)
    {
        settings.Validate();
        if (persist)
        {
            if (settings.StartWithWindows != _settings.StartWithWindows) SetStartup(settings.StartWithWindows);
            SettingsStore.Save(AppLog.SettingsPath, settings);
        }
        _settings = settings;
        UpdateActiveCharacters();
        _tracker.Invalidate(); _simulation.Clock.Reset();
        var visible = settings.ShowPets && !_fullscreen && !_suspended;
        foreach (var active in _active)
        {
            if (visible) Render(active, 0);
            active.Overlay.SetVisible(visible);
        }
    }
    private static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled) key.SetValue("ChiikawaDesktopPets", '"' + Environment.ProcessPath! + '"');
        else key.DeleteValue("ChiikawaDesktopPets", false);
    }
    private void Exit()
    {
        if (_report is not null)
        {
            using var process = Process.GetCurrentProcess(); process.Refresh();
            var positions = _simulation.Characters.Select(character => new PetPositionReport(character.X, character.Y, character.StateId, character.Id)).ToArray();
            var summary = new RunReport(_clock.Elapsed.TotalSeconds, _ticks, _tracker.ScanCount,
                _active.Sum(active => active.Overlay.Renderer.BitmapUploads), process.TotalProcessorTime.TotalSeconds,
                process.WorkingSet64, process.PrivateMemorySize64, process.HandleCount,
                _tracker.Platforms.Count, _tracker.WorkAreas.Count, _settings.PerformanceMode.ToString(),
                positions.FirstOrDefault(position => position.Id == "usagi"), positions.FirstOrDefault(position => position.Id == "momonga"), positions,
                _catalog.Count, _settings.MaxActiveCharacters);
            File.WriteAllText(_report, JsonSerializer.Serialize(summary, DiagnosticsJsonContext.Default.RunReport));
        }
        Win32.PostQuitMessage(0);
    }
    protected override nint OnMessage(uint msg, nuint wparam, nint lparam)
    {
        if (msg == _tray.TaskbarCreated) { _tray.Restore(); return 0; }
        switch (msg)
        {
            case Win32.WM_APP + 2: OpenSettings(); return 0;
            case Win32.WM_TIMER: Tick(); return 0;
            case TrayIcon.CallbackMessage:
                if ((uint)lparam is Win32.WM_RBUTTONUP or Win32.WM_LBUTTONUP or 0x7b) ShowMenu();
                return 0;
            case 0x7e: case 0x1a: _tracker.Invalidate(); return 0; // display/work-area change
            case 0x218: // power broadcast
                if (wparam == 4) _suspended = true;
                if (wparam is 7 or 18) { _suspended = false; _simulation.Clock.Reset(); _previous = _clock.Elapsed.TotalSeconds; _tracker.Invalidate(); }
                return 1;
            case 0x11: return 1; // allow logoff/shutdown
            case 0x16: if (wparam != 0) Exit(); return 0;
            case Win32.WM_CLOSE: Exit(); return 0;
        }
        return base.OnMessage(msg, wparam, lparam);
    }
    public override void Dispose()
    {
        Win32.KillTimer(Handle, 1);
        _settingsWindow?.Dispose();
        foreach (var active in _active) active.Overlay.Dispose();
        _tray.Dispose();
        _tracker.Dispose();
        base.Dispose();
    }
}

