using System.Text.Json;

namespace GLauncher.Core.Settings;

public sealed class SettingsStore
{
    private readonly string _path;

    public SettingsStore(AppPaths paths)
    {
        _path = paths.SettingsFile;
        if (File.Exists(_path)) Current = Read(_path);
        else Save(new AppSettings());
    }

    public AppSettings Current { get; private set; } = new();

    public event Action? Changed;

    public void Update(Func<AppSettings, AppSettings> change)
    {
        var next = change(Current);
        if (next == Current) return;
        Save(next);
        Changed?.Invoke();
    }

    private void Save(AppSettings settings)
    {
        settings.Validate();
        SharedFile.Write(_path, JsonSerializer.Serialize(settings, SettingsJson.Default.AppSettings));
        Current = settings;
    }

    public static AppSettings Read(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize(SharedFile.Read(path), SettingsJson.Default.AppSettings)
                           ?? throw new JsonException("文件内容为空");
            settings.Validate();
            return settings;
        }
        catch (Exception e) when (e is JsonException or LauncherException or IOException or UnauthorizedAccessException
                                      or System.Text.DecoderFallbackException)
        {
            throw new LauncherException($"无法读取设置文件 {path}\n{e.Message}\n\n请修正该文件，或将其删除以恢复默认设置。", e);
        }
    }
}
