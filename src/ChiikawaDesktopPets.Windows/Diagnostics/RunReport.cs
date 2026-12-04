using System.Text.Json.Serialization;

namespace ChiikawaDesktopPets.Windows.Diagnostics;

internal sealed record PetPositionReport(double X, double Y, string State, string Id);
internal sealed record RunReport(double ElapsedSeconds, long TimerTicks, int Scans, long BitmapUploads,
    double CpuSeconds, long WorkingSetBytes, long PrivateBytes, int Handles, int PlatformCount,
    int Monitors, string Mode, PetPositionReport? Usagi, PetPositionReport? Momonga,
    PetPositionReport[] Characters, int InstalledCharacters, int MaxActiveCharacters);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(RunReport))]
internal partial class DiagnosticsJsonContext : JsonSerializerContext;
