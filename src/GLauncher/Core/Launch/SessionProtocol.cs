using System.Text.Json;
using System.Text.Json.Serialization;
using GLauncher.Core.Settings;

namespace GLauncher.Core.Launch;

public enum SessionMessageKind { Started, Failed, Info, Error }

/// <summary>One line sent by the elevated helper to the launcher.</summary>
public sealed record SessionMessage(SessionMessageKind Kind, string Text)
{
    public string Serialize() => JsonSerializer.Serialize(this, SessionJson.Default.SessionMessage);

    public static SessionMessage Parse(string line) =>
        JsonSerializer.Deserialize(line, SessionJson.Default.SessionMessage) ?? throw new JsonException("空消息");
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(SessionMessage))]
internal sealed partial class SessionJson : JsonSerializerContext;

internal static class SessionArguments
{
    public const string Command = "--game-session";

    public static string[] Create(string dataDir, string pipeName) => [Command, dataDir, pipeName];
}

internal static class LaunchRules
{
    /// <summary>Rejects damaged plugin values and tools that would have no effect with the current settings.</summary>
    /// <param name="loadPluginValues">Called only if the plugin is turned on.</param>
    public static void Check(AppSettings settings, Func<IReadOnlyDictionary<string, string>> loadPluginValues)
    {
        if (!settings.PluginEnabled)
        {
            if (settings.QuickFps.Enabled)
                throw new LauncherException("快捷调帧需要插件。请开启插件总开关，或关闭快捷调帧。");
            return;
        }
        var values = loadPluginValues();
        if (settings.QuickFps.Enabled) RequireFpsUnlock(values);
    }

    /// <summary>The option can also be turned off while the game runs.</summary>
    public static void RequireFpsUnlock(IReadOnlyDictionary<string, string> pluginValues)
    {
        if (pluginValues["FpsUnlock"] != "1")
            throw new LauncherException("快捷调帧需要插件的“解锁帧率限制”。请开启该参数，或关闭快捷调帧。");
    }
}
