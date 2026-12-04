namespace ChiikawaDesktopPets.Windows.Application;

internal static class AppLog
{
    public static string DirectoryPath { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChiikawaDesktopPets");
    public static string SettingsPath => Path.Combine(DirectoryPath, "settings.json");
    private static DateTime _lastError;
    public static void Write(Exception exception) => Write(exception.ToString());
    public static void Write(string text)
    {
        try
        {
            // Bound error logging even if a native failure repeats on every timer tick.
            if ((DateTime.UtcNow - _lastError).TotalSeconds < 2) return;
            _lastError = DateTime.UtcNow;
            Directory.CreateDirectory(DirectoryPath);
            var path = Path.Combine(DirectoryPath, "errors.log");
            if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024) File.Move(path, path + ".old", true);
            File.AppendAllText(path, DateTimeOffset.Now.ToString("O") + " " + text + Environment.NewLine);
        }
        catch (Exception) { /* Logging must not bring down the message loop. */ }
    }
}
