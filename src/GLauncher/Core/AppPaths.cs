namespace GLauncher.Core;

/// <summary>All locations used by the launcher. The elevated helper receives the data folder as an argument,
/// because it can run under another administrator account.</summary>
public sealed class AppPaths
{
    public const string DataDirVariable = "GLAUNCHER_DATA_DIR";

    public AppPaths(string dataDir)
    {
        if (!Path.IsPathFullyQualified(dataDir))
            throw new LauncherException($"数据目录必须是完整路径：{dataDir}");
        DataDir = Path.GetFullPath(dataDir);
        Directory.CreateDirectory(LogDir);
    }

    public string DataDir { get; }
    public string SettingsFile => Path.Combine(DataDir, "settings.json");
    public string AccountsFile => Path.Combine(DataDir, "accounts.json");
    public string PluginConfigFile => Path.Combine(DataDir, "GUnlocker.ini");
    public string LogDir => Path.Combine(DataDir, "Logs");
    public string LauncherLog => Path.Combine(LogDir, "launcher.log");
    public string SessionLog => Path.Combine(LogDir, "session.log");
    public string UnlockerLog => Path.Combine(LogDir, "GUnlocker.log");

    public static string PluginDll => Path.Combine(AppContext.BaseDirectory, "GUnlocker", "GUnlocker.dll");
    public static string PluginSchema => Path.Combine(AppContext.BaseDirectory, "GUnlocker", "config.ini");
    public static string HelpImage(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", "Help", name);

    public static AppPaths ForCurrentUser() => new(
        Environment.GetEnvironmentVariable(DataDirVariable) is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GLauncher"));
}
