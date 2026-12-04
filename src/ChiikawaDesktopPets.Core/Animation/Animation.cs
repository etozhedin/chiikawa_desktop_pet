using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChiikawaDesktopPets.Core.Animation;

public enum PetState { Idle, Walk, Run, Jump, Fall, Land, Sit, Sleep, React, Dragged, Grabbed, ClimbUp, ClimbDown, HangOnLedge, PullUp, DropDown, WalkOnPlatform, RunOnPlatform, Dizzy, DizzyRecovery, WallBonk }

public readonly record struct SpriteContact(double X, double Y);

public sealed class AnimationClip
{
    public string? Sheet { get; set; }
    public int Row { get; set; }
    public int StartFrame { get; set; }
    public int FrameCount { get; set; } = 4;
    public double FrameDuration { get; set; } = .1;
    public bool Loop { get; set; } = true;
    public bool Interruptible { get; set; } = true;
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public double ClimbCycleDistance { get; set; }
    public double? ClimbGripX { get; set; }
    public SpriteContact[]? ContactAnchors { get; set; }

    public double? ClimbPlaybackTime(double distance, bool descending)
    {
        if (ClimbCycleDistance <= 0 || !double.IsFinite(distance)) return null;
        var fraction = Math.Max(0, distance) % ClimbCycleDistance / ClimbCycleDistance;
        var index = Math.Min(FrameCount - 1, (int)(fraction * FrameCount));
        if (descending) index = FrameCount - 1 - index;
        return (index + .5) * FrameDuration;
    }
}

public sealed class AnimationManifest
{
    public string Sheet { get; set; } = "sprites.png";
    public int FrameWidth { get; set; } = 128;
    public int FrameHeight { get; set; } = 128;
    public double AnchorX { get; set; } = 64;
    public double AnchorY { get; set; } = 120;
    public int DisplayHeight { get; set; } = 100;
    public Dictionary<string, AnimationClip> Animations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Fallbacks { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Grabbed"] = "Dragged", ["GrabbedAlternate"] = "Grabbed",
        ["GrabbedShake"] = "Grabbed", ["GrabbedAlternateShake"] = "GrabbedAlternate",
        ["ClimbUp"] = "Climb", ["ClimbDown"] = "Climb", ["Climb"] = "Walk",
        ["HangOnLedge"] = "Hang", ["Hang"] = "Fall", ["PullUp"] = "Jump", ["DropDown"] = "Fall", ["WindowDrop"] = "DropDown",
        ["WalkOnPlatform"] = "Walk", ["RunOnPlatform"] = "Run", ["Release"] = "React", ["Scared"] = "React",
        ["Dizzy"] = "Sit", ["DizzyAlternate"] = "Dizzy", ["dizzy_recovery"] = "React", ["wall_bonk"] = "React", ["WallBonk"] = "wall_bonk", ["wall_tumble"] = "wall_bonk",
        ["wall_get_up"] = "Idle", ["wall_fall"] = "Fall", ["wall_back_land"] = "Land"
    };
    public double GrabOffsetX { get; set; }
    public double GrabOffsetY { get; set; }
    public string Resolve(string id)
    {
        for (int i = 0; i < 16; i++)
        {
            if (Animations.ContainsKey(id)) return id;
            if (!Fallbacks.TryGetValue(id, out var next) || string.IsNullOrWhiteSpace(next)) break;
            id = next;
        }
        if (Animations.ContainsKey("Idle")) return "Idle";
        foreach (var pair in Animations) if (pair.Value.Sheet is null) return pair.Key;
        throw new InvalidDataException("No usable animation.");
    }
    public void Validate(int sheetWidth, int sheetHeight)
    {
        if (FrameWidth < 16 || FrameHeight < 16 || FrameWidth > 1024 || FrameHeight > 1024 ||
            DisplayHeight < 24 || DisplayHeight > 256 || !double.IsFinite(AnchorX) || !double.IsFinite(AnchorY) ||
            AnchorX < 0 || AnchorX > FrameWidth || AnchorY < 0 || AnchorY > FrameHeight || Animations is null)
            throw new InvalidDataException("Invalid sprite dimensions or anchor.");
        if (Animations.Count == 0 || Animations.Count > 512) throw new InvalidDataException("Expected 1–512 animations.");
        foreach (var state in Animations.Keys)
        {
            var clip = Animations[state];
            if (!ValidClip(state, clip) || clip.Sheet is null && !Fits(clip, FrameWidth, FrameHeight, sheetWidth, sheetHeight))
                throw new InvalidDataException($"Invalid or missing animation: {state}.");
        }
    }
    public static bool ValidClip(string id, AnimationClip clip) => !string.IsNullOrWhiteSpace(id) && id.Length <= 80 && clip is not null &&
        clip.Row >= 0 && clip.StartFrame >= 0 && clip.FrameCount is >= 1 and <= 32 &&
        double.IsFinite(clip.FrameDuration) && clip.FrameDuration is >= .04 and <= 5 &&
        Math.Abs((long)clip.OffsetX) <= 256 && Math.Abs((long)clip.OffsetY) <= 256 &&
        double.IsFinite(clip.ClimbCycleDistance) && clip.ClimbCycleDistance is >= 0 and <= 512 &&
        (clip.ClimbGripX is null || clip.ClimbGripX is >= 0 and <= 1024) &&
        (clip.ContactAnchors is null || clip.ContactAnchors.Length == clip.FrameCount &&
            Array.TrueForAll(clip.ContactAnchors, point => double.IsFinite(point.X) && double.IsFinite(point.Y) &&
                point.X is >= -1024 and <= 2048 && point.Y is >= -1024 and <= 2048));
    public static bool Fits(AnimationClip clip, int width, int height, int sheetWidth, int sheetHeight) =>
        ((long)clip.Row + 1) * height <= sheetHeight && ((long)clip.StartFrame + clip.FrameCount) * width <= sheetWidth;
    public static AnimationManifest Parse(string json) => JsonSerializer.Deserialize(json.TrimStart('\ufeff'),
        Configuration.SettingsJsonContext.Default.AnimationManifest) ?? throw new InvalidDataException("Empty animation manifest.");
}

public sealed class AnimationPlayer
{
    private string _state = "";
    private double _time;
    public int Frame { get; private set; }
    public bool Finished { get; private set; }
    public void Reset()
    {
        _state = "";
        _time = 0;
        Frame = 0;
        Finished = false;
    }
    public void Update(PetState state, AnimationClip clip, double elapsed) => Update(state.ToString(), clip, elapsed);
    public void Update(string state, AnimationClip clip, double elapsed, double? synchronizedTime = null, bool forceLoop = false, bool forceOnce = false)
    {
        if (state != _state) { _state = state; _time = 0; Frame = 0; Finished = false; }
        else _time += double.IsFinite(elapsed) ? Math.Clamp(elapsed, 0, .25) : 0;
        if (synchronizedTime is { } shared) _time = Math.Max(0, shared);
        var index = (int)(_time / clip.FrameDuration);
        var looping = !forceOnce && (clip.Loop || forceLoop);
        Finished = !looping && index >= clip.FrameCount;
        Frame = looping ? index % clip.FrameCount : Math.Min(index, clip.FrameCount - 1);
        if (looping && _time > 3600) _time %= clip.FrameDuration * clip.FrameCount;
    }
}
