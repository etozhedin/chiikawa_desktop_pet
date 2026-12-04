using System.Reflection;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Windows.Application;

namespace ChiikawaDesktopPets.Windows.Rendering;

internal sealed class SpriteAssets
{
    private const int MaxPngBytes = 16 * 1024 * 1024;
    private static readonly Assembly Assembly = Assembly.GetExecutingAssembly();
    private static readonly Dictionary<string, string> Resources = Assembly.GetManifestResourceNames()
        .ToDictionary(name => name.Replace(Path.DirectorySeparatorChar, '/'), StringComparer.OrdinalIgnoreCase);
    public static IEnumerable<string> EmbeddedCharacterFolders => Resources.Keys
        .Where(path => path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && path.EndsWith("/character.json", StringComparison.OrdinalIgnoreCase))
        .Select(path => path[7..^15]).Where(folder => CharacterDefinition.ValidId(folder));

    private readonly Dictionary<string, string> _clipSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Stack<(AnimationClip Clip, string Source, bool Infer)>> _previous = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _inferFrames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _validatedClips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Source, string File), PixelImage> _decoded = new();
    private readonly string _name;
    private static readonly (string Id, string Suffix, double Duration, bool Loop)[] StandardSheets =
    [
        ("Climb", "climb", .10, true), ("Hang", "hang", .16, true), ("PullUp", "pullup", .15, false),
        ("DropDown", "dropdown", .10, false), ("Grabbed", "grabbed", .075, true), ("Release", "release", .10, false),
        ("Dizzy", "dizzy", .10, true), ("dizzy_recovery", "dizzy_recovery", .10, false), ("wall_bonk", "wall_bonk", .09, false)
    ];
    public AnimationManifest Manifest { get; }
    public PixelImage Sheet { get; }
    public string Source { get; }

    private SpriteAssets(string name, string source, AnimationManifest manifest, PixelImage sheet)
    {
        _name = name;
        Source = source;
        Manifest = manifest;
        Sheet = sheet;
        manifest.Validate(sheet.Width, sheet.Height);
        manifest.Animations = new(manifest.Animations, StringComparer.OrdinalIgnoreCase);
        var fallbacks = new AnimationManifest().Fallbacks;
        foreach (var pair in manifest.Fallbacks ?? new()) fallbacks[pair.Key] = pair.Value;
        manifest.Fallbacks = fallbacks;
        foreach (var id in manifest.Animations.Keys) _clipSources[id] = source;
    }

    public static byte[] Resource(string name)
    {
        if (!Resources.TryGetValue("Assets/" + name.Replace(Path.DirectorySeparatorChar, '/'), out var actual))
            throw new FileNotFoundException("Missing embedded resource: " + name);
        using var stream = Assembly.GetManifestResourceStream(actual)!;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public string Resolve(string requested)
    {
        while (true)
        {
            var id = Manifest.Resolve(requested);
            var clip = Manifest.Animations[id];
            if (clip.Sheet is null || _validatedClips.Contains(id)) return id;
            try
            {
                var image = GetSheet(id);
                if (_inferFrames.Contains(id))
                {
                    var frames = image.Width / Manifest.FrameWidth;
                    if (image.Height != Manifest.FrameHeight || image.Width % Manifest.FrameWidth != 0 || frames is < 1 or > 32)
                        throw new InvalidDataException("Expected one horizontal row of 1–32 whole frames: " + clip.Sheet);
                    clip.FrameCount = frames;
                }
                if (!AnimationManifest.Fits(clip, Manifest.FrameWidth, Manifest.FrameHeight, image.Width, image.Height))
                    throw new InvalidDataException("Clip exceeds sheet bounds: " + id);
                _validatedClips.Add(id);
                return id;
            }
            catch (Exception e) when (IsAssetError(e))
            {
                Reject(id, e);
            }
        }
    }
    public void Reject(string id, Exception e)
    {
        AppLog.Write(e);
        _validatedClips.Remove(id);
        _inferFrames.Remove(id);
        if (_previous.TryGetValue(id, out var prior) && prior.TryPop(out var fallback))
        {
            Manifest.Animations[id] = fallback.Clip;
            _clipSources[id] = fallback.Source;
            if (fallback.Infer) _inferFrames.Add(id);
            return;
        }
        Manifest.Animations.Remove(id);
        _clipSources.Remove(id);
    }

    public PixelImage GetSheet(string id)
    {
        var file = Manifest.Animations[id].Sheet;
        if (file is null) return Sheet;
        var key = (_clipSources[id], file);
        if (key.Item1 == Source && string.Equals(file, Manifest.Sheet, StringComparison.OrdinalIgnoreCase)) return Sheet;
        if (!_decoded.TryGetValue(key, out var pixels))
        {
            if (_decoded.Count >= 2) _decoded.Clear();
            pixels = _decoded[key] = ReadPng(key.Item1, _name, file);
        }
        if (_validatedClips.Contains(id) && !AnimationManifest.Fits(Manifest.Animations[id], Manifest.FrameWidth, Manifest.FrameHeight, pixels.Width, pixels.Height))
            throw new InvalidDataException("Animation sheet changed while loaded: " + file);
        return pixels;
    }

    public static SpriteAssets Load(string name, string? overrides = null, CharacterDefinition? definition = null, bool embeddedDefinition = false)
    {
        var directory = overrides is null ? null : Path.Combine(overrides, name);
        SpriteAssets? assets = null;
        if (directory is not null && File.Exists(Path.Combine(directory, "animations.json")))
        {
            try { assets = LoadBase(directory, name); }
            catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
        }
        if (assets is null && definition is { Animations.Count: > 0 } &&
            !Resources.ContainsKey("Assets/" + name + "/animations.json"))
        {
            assets = LoadMappedBase(embeddedDefinition ? "embedded" : directory ?? "embedded", name, definition);
        }
        assets ??= LoadBase("embedded", name);
        if (assets.Source == "embedded")
        {
            assets.Discover("embedded");
            assets.DiscoverStandardSheets("embedded");
        }
        if (directory is not null && Directory.Exists(directory))
        {
            assets.DiscoverStandardSheets(directory);
            assets.Discover(directory);
        }
        if (definition is not null && definition.Animations.Count > 0)
        {
            var source = embeddedDefinition ? "embedded" : directory ?? "embedded";
            foreach (var (id, path) in definition.Animations)
            {
                if (string.IsNullOrWhiteSpace(path) || !AnimationManifest.ValidClip(id, new())) continue;
                assets.Register(id, NewMappedClip(path), source, infer: true);
            }
        }
        return assets;
    }

    public static bool HasExternalBase(string directory, CharacterDefinition definition)
    {
        if (File.Exists(Path.Combine(directory, "animations.json")))
        {
            try
            {
                var manifest = AnimationManifest.Parse(ReadText(directory, "", "animations.json"));
                var dimensions = PngDimensions(directory, manifest.Sheet);
                manifest.Validate(dimensions.Width, dimensions.Height);
                if (manifest.Animations.Values.Any(clip => clip.Sheet is null)) return true;
            }
            catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
        }
        foreach (var (id, sheet) in definition.Animations)
        {
            try
            {
                if (!AnimationManifest.ValidClip(id, new())) continue;
                var size = PngDimensions(directory, sheet);
                if (size.Height == definition.FrameHeight && size.Width % definition.FrameWidth == 0 &&
                    size.Width / definition.FrameWidth is >= 1 and <= 32) return true;
            }
            catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
        }
        return false;
    }

    private static (int Width, int Height) PngDimensions(string source, string file)
    {
        if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Expected a PNG sheet.");
        var path = LocalPath(source, AssetPathParts(file), MaxPngBytes);
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        ReadOnlySpan<byte> png = [137, 80, 78, 71, 13, 10, 26, 10];
        if (!header[..8].SequenceEqual(png) || !header[12..16].SequenceEqual("IHDR"u8)) throw new InvalidDataException("Invalid PNG header.");
        var width = BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
        var height = BinaryPrimitives.ReadInt32BigEndian(header[20..24]);
        if (width is < 1 or > 4096 || height is < 1 or > 4096 || (long)width * height > 8_388_608)
            throw new InvalidDataException("PNG dimensions exceed the decoder limits.");
        return (width, height);
    }

    private static AnimationClip NewMappedClip(string path) => new() { Sheet = path, FrameCount = 1 };

    private static SpriteAssets LoadMappedBase(string source, string name, CharacterDefinition definition)
    {
        foreach (var pair in definition.Animations.OrderByDescending(pair => pair.Key.Equals("Idle", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var image = ReadPng(source, name, pair.Value);
                var frameCount = image.Width / definition.FrameWidth;
                if (image.Height != definition.FrameHeight || image.Width % definition.FrameWidth != 0 || frameCount is < 1 or > 32)
                    throw new InvalidDataException("Expected one horizontal row of whole character frames.");
                var manifest = new AnimationManifest
                {
                    Sheet = pair.Value, FrameWidth = definition.FrameWidth, FrameHeight = definition.FrameHeight,
                    AnchorX = definition.AnchorX ?? definition.FrameWidth * .5,
                    AnchorY = definition.AnchorY ?? definition.FrameHeight * .9375, DisplayHeight = definition.DisplayHeight,
                    Animations = new(StringComparer.OrdinalIgnoreCase) { [pair.Key] = new() { FrameCount = frameCount } }
                };
                return new(name, source, manifest, image);
            }
            catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
        }
        throw new InvalidDataException("Character has no playable base animation: " + definition.Id);
    }

    private void DiscoverStandardSheets(string source)
    {
        foreach (var (id, suffix, duration, loop) in StandardSheets)
        {
            var file = _name + "_" + suffix + ".png";
            var exists = source == "embedded" ? Resources.ContainsKey("Assets/" + _name + "/" + file)
                : File.Exists(Path.Combine(source, file));
            if (!exists) continue;
            if (source == "embedded" && Manifest.Animations.TryGetValue(id, out var clip) &&
                (clip.ContactAnchors is not null || string.Equals(clip.Sheet, file, StringComparison.OrdinalIgnoreCase))) continue;
            Register(id, new AnimationClip { Sheet = file, FrameCount = 1, FrameDuration = duration, Loop = loop }, source, infer: true);
        }
    }

    private void Register(string id, AnimationClip clip, string source, bool infer = false)
    {
        if (Manifest.Animations.TryGetValue(id, out var original))
        {
            if (original.Sheet is null) return;
            if (!_previous.TryGetValue(id, out var prior)) _previous[id] = prior = new();
            prior.Push((original, _clipSources[id], _inferFrames.Contains(id)));
        }
        else if (Manifest.Animations.Count >= 512) return;
        Manifest.Animations[id] = clip;
        _clipSources[id] = source;
        if (infer) _inferFrames.Add(id);
        else _inferFrames.Remove(id);
    }

    private static SpriteAssets LoadBase(string source, string name)
    {
        var manifest = AnimationManifest.Parse(ReadText(source, name, "animations.json"));
        var sheet = ReadPng(source, name, manifest.Sheet);
        if (!manifest.Animations.Values.Any(clip => clip is not null && clip.Sheet is null))
            throw new InvalidDataException("The base atlas requires a fallback clip.");
        return new(name, source, manifest, sheet);
    }

    private void Discover(string source)
    {
        try
        {
            var prefix = "Assets/" + _name + "/";
            var files = source == "embedded"
                ? Resources.Keys.Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                    key.EndsWith(".animation.json", StringComparison.OrdinalIgnoreCase) && !key[prefix.Length..].Contains('/'))
                    .Select(key => key[prefix.Length..])
                : Directory.EnumerateFiles(source, "*.animation.json").Select(Path.GetFileName).OfType<string>();
            foreach (var file in files.Order(StringComparer.OrdinalIgnoreCase).Take(128))
            {
                try
                {
                    var extra = AnimationManifest.Parse(ReadText(source, _name, file));
                    if (extra.Animations is null) continue;
                    foreach (var (id, clip) in extra.Animations)
                    {
                        if (!AnimationManifest.ValidClip(id, clip) || string.IsNullOrEmpty(clip.Sheet) ||
                            (!Manifest.Animations.ContainsKey(id) && Manifest.Animations.Count >= 512)) continue;
                        Register(id, clip, source);
                    }
                }
                catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
            }
        }
        catch (Exception e) when (IsAssetError(e)) { AppLog.Write(e); }
    }

    private static string ReadText(string source, string name, string file)
    {
        var bytes = Read(source, name, file, 64 * 1024);
        return Encoding.UTF8.GetString(bytes);
    }

    private static PixelImage ReadPng(string source, string name, string file)
    {
        if (string.IsNullOrWhiteSpace(file) || !file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Sheet must name a PNG.");
        return WicDecoder.Decode(Read(source, name, file, MaxPngBytes));
    }

    private static byte[] Read(string source, string name, string file, int limit)
    {
        var parts = AssetPathParts(file);
        if (source == "embedded") return Resource(name + "/" + file);
        return File.ReadAllBytes(LocalPath(source, parts, limit));
    }

    private static string LocalPath(string source, string[] parts, int limit)
    {
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Linked character pack paths are unsupported.");
        var path = source;
        foreach (var part in parts)
        {
            path = Path.Combine(path, part);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Linked asset paths are unsupported.");
        }
        if (new FileInfo(path).Length > limit) throw new InvalidDataException("Asset is too large: " + path);
        return path;
    }

    public static string[] AssetPathParts(string? file)
    {
        if (string.IsNullOrWhiteSpace(file)) throw new InvalidDataException("Asset path is empty.");
        var parts = file.Split(['/', Path.DirectorySeparatorChar]);
        foreach (var part in parts)
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidDataException("Asset paths must stay inside the character pack.");
        return parts;
    }

    public static bool IsAssetError(Exception e) => e is IOException or UnauthorizedAccessException or COMException or JsonException or ArgumentException or InvalidDataException;
}
