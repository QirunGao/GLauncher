using Windows.Win32;
using Windows.Win32.Foundation;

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
    public string PluginConfigFile => Path.Combine(DataDir, "GUnlocker.ini");
    public string DefaultPluginFolder => Path.Combine(DataDir, "Plugin");
    public string LogDir => Path.Combine(DataDir, "Logs");
    public string LauncherLog => Path.Combine(LogDir, "launcher.log");
    public string SessionLog => Path.Combine(LogDir, "session.log");
    public string UnlockerLog => Path.Combine(LogDir, "GUnlocker.log");

    public static string Icon => Path.Combine(AppContext.BaseDirectory, "Assets", "Icon.ico");
    public static string TitleBarIcon => Path.Combine(AppContext.BaseDirectory, "Assets", "Icon.png");
    public static string HelpImage(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", "Help", name);

    /// <summary>Whether the launcher was installed as an MSIX package.</summary>
    public static bool IsPackaged { get; } = HasPackage();

    /// <summary>Whether uninstalling deletes the data, which is not the case in a folder chosen by the user.</summary>
    public bool IsRemovedWithPackage =>
        IsPackaged && DataDir == Windows.Storage.ApplicationData.Current.LocalFolder.Path;

    /// <remarks>Windows redirects what a package writes to the usual AppData folders, where neither the game nor
    /// GUnlocker would find it. The folder of the package has the same path for everyone.</remarks>
    public static AppPaths ForCurrentUser() => new(
        Environment.GetEnvironmentVariable(DataDirVariable) is { Length: > 0 } custom ? custom
        : IsPackaged ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GLauncher"));

    private static unsafe bool HasPackage()
    {
        uint length = 0;
        return PInvoke.GetCurrentPackageFullName(&length, null) != WIN32_ERROR.APPMODEL_ERROR_NO_PACKAGE;
    }
}
