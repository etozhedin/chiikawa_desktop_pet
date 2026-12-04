using System.Text.Json.Serialization;
using ChiikawaDesktopPets.Core.Animation;

namespace ChiikawaDesktopPets.Core.Configuration;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true, WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(PetSettings))]
[JsonSerializable(typeof(AnimationManifest))]
[JsonSerializable(typeof(CharacterDefinition))]
public partial class SettingsJsonContext : JsonSerializerContext;
