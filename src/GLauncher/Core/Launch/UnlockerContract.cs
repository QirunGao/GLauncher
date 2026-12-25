using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace GLauncher.Core.Launch;

/// <summary>Mirrors GUnlocker\src\Api\GUnlockerApi.h.</summary>
internal static class UnlockerContract
{
    public const uint ApiVersion = 1;
    public const int StatePending = 0;
    public const int StateReady = 1;

    public static string SectionName(int processId) => $@"Local\GUnlocker.Handshake.{processId}";
    public static string EventName(int processId) => $@"Local\GUnlocker.Finished.{processId}";
}

/// <summary>GUnlockerApi::CheckResult.</summary>
internal enum GameCheckResult { Ok = 0, FileError = 1, NotGame = 2, UnsupportedBuild = 3, SignatureMismatch = 4 }

/// <summary>The shared memory through which GUnlocker receives its paths and reports the result.</summary>
internal sealed class Handshake : IDisposable
{
    private const int PathLength = 1024;
    private const int MessageLength = 4096;
    private const int StateOffset = 8;
    private const int ConfigOffset = 16;
    private const int LogOffset = ConfigOffset + PathLength * sizeof(char);
    private const int MessageOffset = LogOffset + PathLength * sizeof(char);
    public const int Size = MessageOffset + MessageLength * sizeof(char);

    private readonly MemoryMappedFile _section;
    private readonly MemoryMappedViewAccessor _view;

    public Handshake(int processId, string configPath, string logPath)
    {
        Finished = new EventWaitHandle(false, EventResetMode.ManualReset, UnlockerContract.EventName(processId),
            out var created);
        if (!created) throw new LauncherException("已存在同名的 GUnlocker 事件，无法注入。");
        _section = MemoryMappedFile.CreateNew(UnlockerContract.SectionName(processId), Size);
        _view = _section.CreateViewAccessor(0, Size);
        _view.Write(0, (uint)Size);
        _view.Write(4, UnlockerContract.ApiVersion);
        _view.Write(StateOffset, UnlockerContract.StatePending);
        WritePath(ConfigOffset, configPath);
        WritePath(LogOffset, logPath);
    }

    public EventWaitHandle Finished { get; }
    public int State => _view.ReadInt32(StateOffset);

    public string Message
    {
        get
        {
            var data = new char[MessageLength];
            _view.ReadArray(MessageOffset, data, 0, data.Length);
            return Text(data);
        }
    }

    internal static string Text(char[] data)
    {
        var end = Array.IndexOf(data, '\0');
        return new string(data, 0, end < 0 ? data.Length : end);
    }

    private void WritePath(int offset, string path)
    {
        if (path.Length >= PathLength) throw new LauncherException($"路径过长：{path}");
        _view.WriteArray(offset, path.ToCharArray(), 0, path.Length);
    }

    public void Dispose()
    {
        _view.Dispose();
        _section.Dispose();
        Finished.Dispose();
    }
}

/// <summary>Uses the exports of GUnlocker.dll to compare the game file with the build it supports.</summary>
internal static class UnlockerCheck
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint GetApiVersion();

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    private delegate GameCheckResult CheckGame(string path, [Out] char[] message, int messageLength);

    /// <summary>Throws unless the plugin is intact and supports this exact game build.</summary>
    public static void Run(string dllPath, string gameExe)
    {
        if (!File.Exists(dllPath)) throw new LauncherException($"找不到插件文件，未启动游戏：\n{dllPath}");
        nint module;
        try
        {
            module = NativeLibrary.Load(dllPath);
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException)
        {
            throw new LauncherException($"插件无法加载，未启动游戏：\n{e.Message}", e);
        }

        try
        {
            var version = Export<GetApiVersion>(module, "GUnlocker_GetApiVersion")();
            if (version != UnlockerContract.ApiVersion)
                throw new LauncherException(
                    $"插件接口版本为 {version}，启动器需要 {UnlockerContract.ApiVersion}，未启动游戏。");

            var buffer = new char[4096];
            var result = Export<CheckGame>(module, "GUnlocker_CheckGame")(gameExe, buffer, buffer.Length);
            if (result == GameCheckResult.Ok) return;
            var reason = result switch
            {
                GameCheckResult.FileError => "插件无法读取游戏文件",
                GameCheckResult.NotGame => "所选文件不是有效的游戏程序",
                GameCheckResult.UnsupportedBuild => "插件不支持当前的游戏版本",
                GameCheckResult.SignatureMismatch => "游戏文件的特征码与插件不一致",
                _ => $"插件检查失败（{result}）"
            };
            throw new LauncherException(
                $"{reason}，未启动游戏。\n{Handshake.Text(buffer)}\n\n如需不使用插件启动，请关闭插件总开关。");
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }

    private static T Export<T>(nint module, string name) where T : Delegate =>
        NativeLibrary.TryGetExport(module, name, out var address)
            ? Marshal.GetDelegateForFunctionPointer<T>(address)
            : throw new LauncherException($"插件缺少接口 {name}，未启动游戏。");
}
