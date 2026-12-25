using System.Text.Json.Serialization;

namespace GLauncher.Core.Settings;

public sealed record AppSettings
{
    public string GameExe { get; init; } = "";
    public bool LaunchArgumentsEnabled { get; init; }
    public string LaunchArguments { get; init; } = "";
    public bool PluginEnabled { get; init; }

    /// <summary>Empty for the default folder.</summary>
    public string PluginFolder { get; init; } = "";

    /// <summary>The hash of the plugin library that the user has chosen, see PluginFiles.</summary>
    public string PluginHash { get; init; } = "";

    public bool FpsOverlayEnabled { get; init; }
    public QuickFpsSettings QuickFps { get; init; } = new();
    public ScreenshotSettings Screenshot { get; init; } = new();

    /// <summary>Rejects values that the tools cannot use. Nothing is corrected silently.</summary>
    public void Validate()
    {
        if (QuickFps is null || Screenshot is null || PluginFolder is null || PluginHash is null)
            throw new LauncherException("设置内容不完整。");
        if (PluginFolder.Length != 0 && !Path.IsPathFullyQualified(PluginFolder))
            throw new LauncherException($"插件目录必须是完整路径：{PluginFolder}");
        QuickFps.Validate();
        Screenshot.Validate();

        var used = new Dictionary<Hotkey, string>();
        foreach (var (hotkey, name) in Hotkeys())
        {
            if (!used.TryAdd(hotkey, name))
                throw new LauncherException($"快捷键 {hotkey} 同时分配给了“{used[hotkey]}”和“{name}”。");
        }
    }

    /// <summary>Hotkeys of the enabled tools.</summary>
    public IEnumerable<(Hotkey Hotkey, string Name)> Hotkeys()
    {
        if (Screenshot.Enabled) yield return (Screenshot.Hotkey, "截图");
        if (!QuickFps.Enabled) yield break;
        if (QuickFps.PresetsEnabled)
        {
            for (var i = 0; i < QuickFps.Presets.Count; i++)
                if (QuickFps.Presets[i].Key != 0)
                    yield return (new Hotkey(QuickFps.Presets[i].Key), $"帧率预设 {i + 1}");
        }
        if (QuickFps.AdjustEnabled)
        {
            yield return (new Hotkey(QuickFps.IncreaseKey), "提高帧率");
            yield return (new Hotkey(QuickFps.DecreaseKey), "降低帧率");
        }
    }
}

public sealed record FpsPreset(int Fps, int Key = 0);

public sealed record QuickFpsSettings
{
    public const int PresetCount = 5;
    public const int MinAdjustedFps = 60;
    public const int MaxFps = 100000;

    public bool Enabled { get; init; }
    public bool PresetsEnabled { get; init; } = true;
    public IReadOnlyList<FpsPreset> Presets { get; init; } =
        new FpsPreset[] { new(30), new(60), new(90), new(120), new(144) };
    public bool AdjustEnabled { get; init; } = true;
    public int AdjustStep { get; init; } = 10;
    public int IncreaseKey { get; init; } = 0x26;
    public int DecreaseKey { get; init; } = 0x28;

    internal void Validate()
    {
        if (Presets is not { Count: PresetCount } || Presets.Any(p => p is null))
            throw new LauncherException($"帧率预设必须有 {PresetCount} 个。");
        if (Presets.Any(p => p.Fps is < 1 or > MaxFps))
            throw new LauncherException($"帧率预设必须在 1 到 {MaxFps} 之间。");
        if (AdjustStep is < 1 or > MaxFps)
            throw new LauncherException($"帧率调节步长必须在 1 到 {MaxFps} 之间。");
        if (Presets.Any(p => p.Key is < 0 or > 254) || IncreaseKey is < 1 or > 254 || DecreaseKey is < 1 or > 254)
            throw new LauncherException("快捷调帧的按键无效。");
    }

    /// <summary>The next frame rate for the increase and decrease keys, which never go below 60.</summary>
    public int Adjust(int current, bool increase)
    {
        if (increase) return (int)Math.Clamp((long)current + AdjustStep, MinAdjustedFps, MaxFps);
        return current <= MinAdjustedFps ? current : Math.Max(MinAdjustedFps, current - AdjustStep);
    }

    // Written by hand because a list is otherwise compared by reference. Include every new property.
    public bool Equals(QuickFpsSettings? other) => other is not null &&
        (Enabled, PresetsEnabled, AdjustEnabled, AdjustStep, IncreaseKey, DecreaseKey) ==
        (other.Enabled, other.PresetsEnabled, other.AdjustEnabled, other.AdjustStep, other.IncreaseKey,
            other.DecreaseKey) &&
        Presets.SequenceEqual(other.Presets);

    public override int GetHashCode() => HashCode.Combine(Enabled, AdjustStep, IncreaseKey, DecreaseKey);
}

public sealed record ScreenshotSettings
{
    public bool Enabled { get; init; }
    public Hotkey Hotkey { get; init; } = new(0x77);
    public string Folder { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "GLauncher");

    internal void Validate()
    {
        if (Hotkey.Key is < 1 or > 254) throw new LauncherException("截图快捷键无效。");
        if (!Path.IsPathFullyQualified(Folder ?? ""))
            throw new LauncherException($"截图保存位置必须是完整路径：{Folder}");
    }
}

public readonly record struct Hotkey(int Key, bool Ctrl = false, bool Alt = false, bool Shift = false)
{
    public override string ToString() =>
        (Ctrl ? "Ctrl + " : "") + (Alt ? "Alt + " : "") + (Shift ? "Shift + " : "") + KeyNames.Get(Key);
}

[JsonSourceGenerationOptions(WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJson : JsonSerializerContext;
