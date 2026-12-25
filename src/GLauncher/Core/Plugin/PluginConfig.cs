using System.Text;

namespace GLauncher.Core.Plugin;

/// <summary>The user's option values. GUnlocker reads this file and reloads it when it changes.</summary>
/// <param name="files">The installed plugin, which the user can replace at any time.</param>
public sealed class PluginConfig(string path, Func<PluginFiles> files)
{
    private ((string Path, DateTime Written, long Length) File, PluginSchema Schema)? _loaded;

    public string Path { get; } = path;

    /// <summary>The options of the installed plugin. The same object is returned until its file changes.</summary>
    public PluginSchema Schema
    {
        get
        {
            var info = new FileInfo(files().Schema);
            // The time alone can miss a change, because the system clock may advance only every 16 ms.
            var file = (info.FullName, info.LastWriteTimeUtc, info.Exists ? info.Length : 0);
            if (_loaded is not { } loaded || loaded.File != file)
                _loaded = loaded = (file, PluginSchema.Load(info.FullName));
            return loaded.Schema;
        }
    }

    /// <summary>Reads all values and writes the file when it is missing or lacks newly added options.</summary>
    public IReadOnlyDictionary<string, string> Load()
    {
        using var _ = SharedFile.Lock(Path);
        var values = Read(out var complete);
        if (!complete) Write(values);
        return values;
    }

    /// <summary>Returns the value as it was stored.</summary>
    public string Set(string section, string value) => Change(section, _ => value);

    /// <summary>Changes one value, keeping changes made meanwhile by the other process. Returns the new value.</summary>
    public string Change(string section, Func<string, string> change)
    {
        var option = Schema.Options.FirstOrDefault(o => o.Section == section)
                     ?? throw new LauncherException($"插件没有名为 {section} 的参数。");
        using var _ = SharedFile.Lock(Path);
        var values = Read(out var complete);
        var value = change(values[section]).Trim();
        option.Validate(value);
        if (!complete || values[section] != value)
        {
            values[section] = value;
            Write(values);
        }
        return value;
    }

    public void Reset()
    {
        using var _ = SharedFile.Lock(Path);
        Write(Schema.Options.ToDictionary(o => o.Section, o => o.Default));
    }

    private Dictionary<string, string> Read(out bool complete)
    {
        complete = false;
        var options = Schema.Options;
        var values = new Dictionary<string, string>();
        try
        {
            if (File.Exists(Path))
            {
                foreach (var section in Ini.Parse(SharedFile.Read(Path)))
                    values[section.Name] = section.Values.GetValueOrDefault("Value")
                                           ?? throw new LauncherException($"[{section.Name}] 缺少 Value");
                complete = options.All(o => values.ContainsKey(o.Section));
            }
            foreach (var option in options)
            {
                values.TryAdd(option.Section, option.Default);
                option.Validate(values[option.Section]);
            }
            return values;
        }
        catch (Exception e) when (e is LauncherException or DecoderFallbackException)
        {
            throw new LauncherException($"插件配置文件 {Path} 有错误\n{e.Message}\n\n请修正该文件，或在插件页恢复默认参数。", e);
        }
    }

    private void Write(Dictionary<string, string> values)
    {
        var text = new StringBuilder();
        foreach (var (section, value) in values) text.Append($"[{section}]\r\nValue = {value}\r\n\r\n");
        SharedFile.Write(Path, text.ToString());
    }
}
