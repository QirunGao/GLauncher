/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Globalization;

namespace GLauncher.Core.Plugin;

public enum PluginValueKind { Bool, Int, Float, String, Key }

/// <param name="Warning">Shown for confirmation before the option is turned off.</param>
/// <param name="NeedsRestart">GUnlocker reads the option only while the game starts.</param>
/// <param name="Parent">The switch that the option belongs to. The option has no effect while it is off.</param>
/// <param name="Choices">Names of the values of a number, starting with 0.</param>
/// <param name="Minimum">Smallest allowed number, if limited. Maximum works the same way.</param>
public sealed record PluginOption(string Section, string Name, string Group, PluginValueKind Kind, string Default,
    string? Help, string? Warning, bool NeedsRestart, string? Parent, IReadOnlyList<string>? Choices, double? Minimum,
    double? Maximum)
{
    public void Validate(string value)
    {
        var valid = Kind switch
        {
            PluginValueKind.Bool => value is "0" or "1",
            // GUnlocker does not accept a plus sign.
            PluginValueKind.Int or PluginValueKind.Float when value.StartsWith('+') => false,
            PluginValueKind.Int => int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _),
            PluginValueKind.Float => float.TryParse(value,
                                         NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                                         CultureInfo.InvariantCulture, out var number) && float.IsFinite(number),
            PluginValueKind.Key => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var key) &&
                                   key is >= 0 and <= 254,
            _ => !value.AsSpan().ContainsAny('\r', '\n')
        };
        if (!valid) throw new LauncherException($"插件参数“{Name}”（{Section}）的值无效：{value}");

        if (Range == null) return;
        var amount = double.Parse(value, CultureInfo.InvariantCulture);
        if (amount < Minimum || amount > Maximum)
            throw new LauncherException($"插件参数“{Name}”（{Section}）的值 {value} 超出范围，{Range}。");
    }

    /// <summary>The allowed numbers as text, or null without limits.</summary>
    public string? Range => (Minimum, Maximum) switch
    {
        (null, null) => null,
        ({ } low, null) => FormattableString.Invariant($"最小 {low}"),
        (null, { } high) => FormattableString.Invariant($"最大 {high}"),
        ({ } low, { } high) => FormattableString.Invariant($"允许 {low} 到 {high}")
    };
}

/// <summary>The options offered by GUnlocker, read from the config.ini shipped with it.</summary>
public sealed class PluginSchema
{
    private PluginSchema(string version, string description, IReadOnlyList<PluginOption> options)
    {
        Version = version;
        Description = description;
        Options = options;
    }

    public string Version { get; }
    public string Description { get; }
    public IReadOnlyList<PluginOption> Options { get; }

    public static PluginSchema Load(string path)
    {
        try
        {
            return Parse(SharedFile.Read(path));
        }
        catch (Exception e) when (e is LauncherException or IOException or UnauthorizedAccessException)
        {
            throw new LauncherException($"无法读取插件说明文件 {path}\n{e.Message}", e);
        }
    }

    public static PluginSchema Parse(string text)
    {
        var sections = Ini.Parse(text);
        var general = sections.Find(s => s.Name == "General") ?? throw new LauncherException("缺少 [General]");
        var options = sections.Where(s => s != general).Select(ParseOption).ToList();
        if (options.Count == 0) throw new LauncherException("没有任何选项");
        for (var i = 0; i < options.Count; i++) CheckParent(options[i], options.Take(i));
        return new PluginSchema(Required(general, "Version"), Required(general, "Description"), options);
    }

    private static PluginOption ParseOption(IniSection section)
    {
        var kind = Required(section, "Type") switch
        {
            "bool" => PluginValueKind.Bool,
            "int" => PluginValueKind.Int,
            "float" => PluginValueKind.Float,
            "string" => PluginValueKind.String,
            "key" => PluginValueKind.Key,
            var other => throw new LauncherException($"[{section.Name}] 的类型无法识别：{other}")
        };
        var option = new PluginOption(section.Name, Required(section, "Name"), Required(section, "Group"), kind,
            Required(section, "Value"), section.Values.GetValueOrDefault("Help"),
            section.Values.GetValueOrDefault("Warning"), section.Values.GetValueOrDefault("Restart") == "1",
            section.Values.GetValueOrDefault("Parent"),
            section.Values.GetValueOrDefault("Choices")?.Split('|', StringSplitOptions.TrimEntries),
            Limit(section, kind, "Min"), Limit(section, kind, "Max"));
        if (option.Choices is { } choices &&
            (kind != PluginValueKind.Int || option.Minimum != 0 || option.Maximum != choices.Count - 1))
            throw new LauncherException($"[{section.Name}] 的 Choices 与类型或允许范围不一致");
        option.Validate(option.Default);
        return option;
    }

    /// <summary>A parent comes before its options in the same group and has no parent itself.</summary>
    private static void CheckParent(PluginOption option, IEnumerable<PluginOption> previous)
    {
        if (option.Parent != null && !previous.Any(p => p.Section == option.Parent && p.Group == option.Group &&
                                                        p is { Kind: PluginValueKind.Bool, Parent: null }))
            throw new LauncherException($"[{option.Section}] 的 Parent 无效：{option.Parent}");
    }

    private static double? Limit(IniSection section, PluginValueKind kind, string key)
    {
        if (!section.Values.TryGetValue(key, out var text)) return null;
        return kind is PluginValueKind.Int or PluginValueKind.Float &&
               double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var limit)
            ? limit
            : throw new LauncherException($"[{section.Name}] 的 {key} 无效：{text}");
    }

    private static string Required(IniSection section, string key) =>
        section.Values.GetValueOrDefault(key) ?? throw new LauncherException($"[{section.Name}] 缺少 {key}");
}
