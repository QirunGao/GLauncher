using System.Security.Cryptography;
using GLauncher.Core.Settings;

namespace GLauncher.Core.Plugin;

/// <summary>The folder with GUnlocker.dll and its config.ini, which the user installs separately.</summary>
/// <remarks>The library runs inside the elevated game, so it is only used while it is the file the user has
/// chosen, recognized by its hash.</remarks>
public sealed record PluginFiles(string Folder)
{
    public const string DllName = "GUnlocker.dll";
    private const string SchemaName = "config.ini";

    public string Dll => Path.Combine(Folder, DllName);
    public string Schema => Path.Combine(Folder, SchemaName);
    public bool Exist => File.Exists(Dll) && File.Exists(Schema);

    public static PluginFiles Of(AppPaths paths, AppSettings settings) =>
        new(settings.PluginFolder.Length != 0 ? settings.PluginFolder : paths.DefaultPluginFolder);

    public string ReadHash()
    {
        using var file = OpenDll();
        return Hash(file);
    }

    /// <summary>Checks the library and keeps others from replacing it until the result is disposed.</summary>
    public IDisposable LockTrusted(string trustedHash)
    {
        if (!Exist) throw new LauncherException($"还没有安装插件，未启动游戏。请在插件页导入，或关闭插件总开关。\n{Folder}");
        var file = OpenDll();
        if (Hash(file) == trustedHash) return file;
        file.Dispose();
        throw new LauncherException($"插件文件与确认过的不同，未启动游戏。请在插件页重新确认。\n{Dll}");
    }

    /// <summary>Copies a downloaded library and the config.ini next to it into this folder. Returns the hash of the
    /// library.</summary>
    public string Import(string dll)
    {
        if (!Path.GetFileName(dll).Equals(DllName, StringComparison.OrdinalIgnoreCase))
            throw new LauncherException($"请选择 {DllName}：\n{dll}");
        var source = new PluginFiles(Path.GetDirectoryName(dll)!);
        if (!File.Exists(source.Schema))
            throw new LauncherException($"{DllName} 旁边没有 {SchemaName}，请把下载的文件完整解压后再选择。");
        PluginSchema.Load(source.Schema);

        try
        {
            var library = File.ReadAllBytes(dll);
            var schema = File.ReadAllBytes(source.Schema);
            Directory.CreateDirectory(Folder);
            // The library comes first, because it cannot be replaced while a game uses it.
            Replace(Dll, library);
            Replace(Schema, schema);
            return Convert.ToHexString(SHA256.HashData(library));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new LauncherException($"无法导入插件。如果游戏正在运行，请先关闭游戏。\n{e.Message}", e);
        }
    }

    private FileStream OpenDll() => new(Dll, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static string Hash(Stream file) => Convert.ToHexString(SHA256.HashData(file));

    private static void Replace(string path, byte[] content)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            File.Move(temporary, path, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
