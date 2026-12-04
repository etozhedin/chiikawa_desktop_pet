using System.Text.Json;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Windows.Rendering;

namespace ChiikawaDesktopPets.Windows.Application;

internal sealed record CharacterPack(CharacterDefinition Definition, string Folder, string AssetRoot, bool Embedded)
{
    public string Id => Definition.Id;
    public bool Failed { get; set; }
    public bool UsesOriginalSettings => Embedded && Id is "usagi" or "momonga";
    public bool Enabled(PetSettings settings) => UsesOriginalSettings
        ? (Id == "usagi" ? settings.ShowUsagi : settings.ShowMomonga)
        : settings.CharacterEnabled.TryGetValue(Id, out var enabled) ? enabled : Definition.Enabled;

    public void SetEnabled(PetSettings settings, bool enabled)
    {
        if (UsesOriginalSettings)
        {
            if (Id == "usagi") settings.ShowUsagi = enabled;
            else settings.ShowMomonga = enabled;
        }
        else settings.CharacterEnabled[Id] = enabled;
    }

    public BehaviorProfile Movement(PetSettings settings) => UsesOriginalSettings
        ? (Id == "usagi" ? settings.Usagi : settings.Momonga) : Definition.Movement!;
    public double Scale(PetSettings settings) => Definition.Scale * (UsesOriginalSettings
        ? (Id == "usagi" ? settings.UsagiScale : settings.MomongaScale) : 1);
    public SpriteAssets LoadSprites() => SpriteAssets.Load(Folder, AssetRoot, Definition, Embedded);
}

internal static class CharacterCatalog
{
    public static List<CharacterPack> Discover(PetSettings settings, string dataDirectory)
    {
        var root = string.IsNullOrWhiteSpace(settings.AssetDirectory) ? Path.Combine(dataDirectory, "assets")
            : Path.Combine(dataDirectory, settings.AssetDirectory);
        var catalog = new List<CharacterPack>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(CharacterPack pack)
        {
            if (ids.Add(pack.Id)) catalog.Add(pack);
            else AppLog.Write("Duplicate character id ignored: " + pack.Id);
        }

        foreach (var folder in SpriteAssets.EmbeddedCharacterFolders.OrderBy(EmbeddedOrder).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            try { Add(new(Parse(SpriteAssets.Resource(folder + "/character.json")), folder, root, true)); }
            catch (Exception e) when (SpriteAssets.IsAssetError(e)) { AppLog.Write(e); }
        }

        for (int i = 0; i < settings.AdditionalCharacters.Count; i++)
        {
            var definition = settings.AdditionalCharacters[i];
            try
            {
                if (string.IsNullOrWhiteSpace(definition.Id)) definition.Id = $"legacy-{i + 1}";
                var folder = string.IsNullOrWhiteSpace(definition.Assets) ? "usagi" : definition.Assets;
                if (!CharacterDefinition.ValidId(folder)) throw new InvalidDataException("Invalid configured character asset folder.");
                definition.Validate();
                Add(new(definition, folder, root, false));
            }
            catch (Exception e) when (SpriteAssets.IsAssetError(e)) { AppLog.Write(e); }
        }

        if (!Directory.Exists(root)) return catalog;
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(root).Order(StringComparer.OrdinalIgnoreCase))
            {
                var folder = Path.GetFileName(directory);
                var metadata = Path.Combine(directory, "character.json");
                try
                {
                    if (!CharacterDefinition.ValidId(folder) || !File.Exists(metadata)) continue;
                    if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 ||
                        (File.GetAttributes(metadata) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException("Linked character pack ignored: " + folder);
                    if (new FileInfo(metadata).Length > 128 * 1024) throw new InvalidDataException("Character metadata exceeds 128 KiB.");
                    var definition = Parse(File.ReadAllBytes(metadata));
                    if (!SpriteAssets.HasExternalBase(directory, definition)) throw new InvalidDataException("Character pack has no valid base: " + folder);
                    Add(new(definition, folder, root, false));
                }
                catch (Exception e) when (SpriteAssets.IsAssetError(e)) { AppLog.Write(e); }
            }
        }
        catch (Exception e) when (SpriteAssets.IsAssetError(e)) { AppLog.Write(e); }
        return catalog;
    }

    private static int EmbeddedOrder(string id) => id switch { "usagi" => 0, "momonga" => 1, _ => 2 };

    internal static CharacterDefinition Parse(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xef, 0xbb, 0xbf })) bytes = bytes[3..];
        var definition = JsonSerializer.Deserialize(bytes, SettingsJsonContext.Default.CharacterDefinition)
            ?? throw new InvalidDataException("Empty character definition.");
        definition.Validate();
        return definition;
    }
}
