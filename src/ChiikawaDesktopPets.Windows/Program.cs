using System.Runtime.InteropServices;
using ChiikawaDesktopPets.Windows.Application;
using ChiikawaDesktopPets.Windows.Native;
using ChiikawaDesktopPets.Windows.Overlay;
using ChiikawaDesktopPets.Windows.Rendering;

namespace ChiikawaDesktopPets.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Win32.SetProcessDpiAwarenessContext(-4);
        var hr = Win32.CoInitializeEx(0, 2);
        if (hr < 0) return 1;
        try
        {
            string? Value(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            if (Value("--data-dir") is { } directory) AppLog.DirectoryPath = Path.GetFullPath(directory);
            if (Value("--verify-resources") is { } resourceReport)
            {
                var lines = new List<string>();
                var folders = SpriteAssets.EmbeddedCharacterFolders.ToArray();
                if (folders.Length == 0) throw new InvalidDataException("No embedded character definitions found.");
                foreach (var name in folders)
                {
                    var definition = CharacterCatalog.Parse(SpriteAssets.Resource(name + "/character.json"));
                    var assets = SpriteAssets.Load(name, definition: definition, embeddedDefinition: true);
                    bool clear = false, opaque = false;
                    for (int i = 3; i < assets.Sheet.Pixels.Length; i += 4) { clear |= assets.Sheet.Pixels[i] == 0; opaque |= assets.Sheet.Pixels[i] != 0; }
                    if (!clear || !opaque) throw new InvalidDataException("Sprite requires visible and transparent pixels.");
                    foreach (var id in assets.Manifest.Animations.Keys.ToArray())
                    {
                        var resolved = assets.Resolve(id);
                        if (!string.Equals(resolved, id, StringComparison.OrdinalIgnoreCase))
                            lines.Add($"{name}: optional clip {id} falls back to {resolved}.");
                    }
                    lines.Add($"{name}: {assets.Sheet.Width}x{assets.Sheet.Height}, {assets.Manifest.Animations.Count} clips, decoded with WIC; alpha verified");
                }
                var effects = SpriteAssets.Load(PetEffectOverlay.AssetName);
                foreach (var effect in new[] { PetEffectOverlay.DizzyStars, PetEffectOverlay.SleepZzz })
                {
                    if (effects.Resolve(effect) != effect) throw new InvalidDataException("Missing effect: " + effect);
                    lines.Add($"{effect}: {effects.Manifest.Animations[effect].FrameCount} embedded frames, decoded with WIC");
                }
                if (SpriteAssets.Resource("app.ico").Length < 64 || SpriteAssets.Resource("default-settings.json").Length < 10) throw new InvalidDataException("Missing icon/defaults.");
                var defaults = System.Text.Json.JsonSerializer.Deserialize(SpriteAssets.Resource("default-settings.json"), Core.Configuration.SettingsJsonContext.Default.PetSettings)!;
                defaults.Validate();
                var settingsJson = System.Text.Json.JsonSerializer.Serialize(defaults, Core.Configuration.SettingsJsonContext.Default.PetSettings);
                if (settingsJson.Length < 10) throw new InvalidDataException("Trimmed JSON metadata failed.");
                lines.Add("PASS: default settings deserialize and serialize with generated metadata in the published EXE.");
                lines.Add("PASS: all mandatory embedded resources verified from this executable.");
                File.WriteAllLines(resourceReport, lines); return 0;
            }
            if (Value("--smoke-test") is { } smokeReport) return Diagnostics.WindowsSmokeTest.Run(smokeReport);
            if (args.Contains("--exit"))
            {
                var controller = Win32.FindWindow("ChiikawaDesktopPets.Native", "Chiikawa Desktop Pets — controller");
                if (controller != 0) Win32.PostMessage(controller, Win32.WM_CLOSE, 0, 0);
                return 0;
            }
            using var mutex = new Mutex(true, @"Local\ChiikawaDesktopPets-" + Environment.UserName, out bool first);
            if (!first)
            {
                var controller = Win32.FindWindow("ChiikawaDesktopPets.Native", "Chiikawa Desktop Pets — controller");
                if (controller != 0) Win32.PostMessage(controller, Win32.WM_APP + 2, 0, 0);
                return 0;
            }
            try
            {
                double.TryParse(Value("--exit-after"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds);
                using var application = new PetApplication(seconds, Value("--report"), args.Contains("--settings"));
                return application.Run();
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception ex)
        {
            AppLog.Write(ex);
            var reportIndex = Array.IndexOf(args, "--verify-resources");
            if (reportIndex >= 0 && reportIndex + 1 < args.Length) File.WriteAllText(args[reportIndex + 1], "FAIL " + ex);
            if (args.Length == 0) Win32.MessageBox(0, "Chiikawa Desktop Pets could not start.\n\n" + ex.Message + "\n\nSee errors.log in " + AppLog.DirectoryPath, "Chiikawa Desktop Pets", 0x10);
            return 1;
        }
        finally { Win32.CoUninitialize(); }
    }
}
