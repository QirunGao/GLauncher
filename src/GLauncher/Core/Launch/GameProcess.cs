using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Memory;
using Windows.Win32.System.Threading;

namespace GLauncher.Core.Launch;

/// <summary>A game process that is created suspended, so that it never runs unless everything is ready.</summary>
internal sealed unsafe class GameProcess : IDisposable
{
    private static readonly TimeSpan InitializationTimeout = TimeSpan.FromSeconds(60);

    private readonly HANDLE _process;
    private readonly HANDLE _thread;

    private GameProcess(PROCESS_INFORMATION information)
    {
        _process = information.hProcess;
        _thread = information.hThread;
        Id = (int)information.dwProcessId;
        Exited = new ProcessWaitHandle(_process);
    }

    public int Id { get; }

    /// <summary>Signaled when the process ends.</summary>
    public WaitHandle Exited { get; }

    private sealed class ProcessWaitHandle : WaitHandle
    {
        public ProcessWaitHandle(HANDLE process) => SafeWaitHandle = new SafeWaitHandle((nint)process.Value, false);
    }

    public static GameProcess CreateSuspended(string exePath, string arguments)
    {
        var commandLine = $"\"{exePath}\" {arguments}".TrimEnd() + '\0';
        if (commandLine.Length > 32767) throw new LauncherException("启动参数过长。");
        var startup = new STARTUPINFOW { cb = (uint)sizeof(STARTUPINFOW) };
        PROCESS_INFORMATION information;
        fixed (char* application = exePath, command = commandLine.ToCharArray(),
               directory = Path.GetDirectoryName(exePath))
        {
            if (!PInvoke.CreateProcess(application, command, null, null, false,
                    PROCESS_CREATION_FLAGS.CREATE_SUSPENDED, null, directory, &startup, &information))
                throw Failure("无法创建游戏进程");
        }
        return new GameProcess(information);
    }

    /// <summary>Loads GUnlocker and waits until all of its hooks are active.</summary>
    public void Inject(string dllPath, string configPath, string logPath)
    {
        using var handshake = new Handshake(Id, configPath, logPath);
        LoadLibrary(dllPath);

        switch (WaitHandle.WaitAny([handshake.Finished, Exited], InitializationTimeout))
        {
            case 0: break;
            case 1: throw new LauncherException("插件初始化期间游戏进程已退出。");
            default:
                throw new LauncherException($"插件在 {InitializationTimeout.TotalSeconds:0} 秒内没有完成初始化。");
        }
        if (handshake.State != UnlockerContract.StateReady)
            throw new LauncherException($"插件初始化失败：\n{handshake.Message}");
    }

    private void LoadLibrary(string dllPath)
    {
        var size = (nuint)((dllPath.Length + 1) * sizeof(char));
        var remotePath = PInvoke.VirtualAllocEx(_process, null, size,
            VIRTUAL_ALLOCATION_TYPE.MEM_COMMIT | VIRTUAL_ALLOCATION_TYPE.MEM_RESERVE,
            PAGE_PROTECTION_FLAGS.PAGE_READWRITE);
        if (remotePath == null) throw Failure("无法在游戏进程中分配内存");

        // The memory is not released on failure, because the process is ended then.
        fixed (char* path = dllPath)
        {
            if (!PInvoke.WriteProcessMemory(_process, remotePath, path, size, null))
                throw Failure("无法写入游戏进程");
        }

        // kernel32 has the same address in every process of a Windows session.
        var loadLibrary = NativeLibrary.GetExport(NativeLibrary.Load("kernel32.dll"), "LoadLibraryW");
        using var process = new SafeProcessHandle((nint)_process.Value, false);
        using var thread = PInvoke.CreateRemoteThread(process, null, 0,
            Marshal.GetDelegateForFunctionPointer<LPTHREAD_START_ROUTINE>(loadLibrary), remotePath, 0, out _);
        if (thread.IsInvalid) throw Failure("无法在游戏进程中创建线程");

        if (PInvoke.WaitForSingleObject(thread, (uint)InitializationTimeout.TotalMilliseconds) !=
            WAIT_EVENT.WAIT_OBJECT_0)
            throw new LauncherException("插件加载超时。");
        if (!PInvoke.GetExitCodeThread(thread, out var module)) throw Failure("无法取得插件加载结果");
        if (module == 0) throw new LauncherException("游戏进程没有加载插件，文件可能被安全软件拦截。");
        PInvoke.VirtualFreeEx(_process, remotePath, 0, VIRTUAL_FREE_TYPE.MEM_RELEASE);
    }

    public void Resume()
    {
        if (PInvoke.ResumeThread(_thread) == uint.MaxValue) throw Failure("无法继续运行游戏进程");
    }

    /// <summary>Ends a process whose start failed and waits until it is gone.</summary>
    public void Terminate()
    {
        if (Exited.WaitOne(0)) return;
        if (!PInvoke.TerminateProcess(_process, 1) && !Exited.WaitOne(0)) throw Failure("无法结束启动失败的游戏进程");
        if (!Exited.WaitOne(TimeSpan.FromSeconds(10)))
            throw new LauncherException("启动失败的游戏进程没有退出，请手动结束。");
    }

    private static LauncherException Failure(string action)
    {
        var error = new Win32Exception(Marshal.GetLastPInvokeError());
        return new LauncherException($"{action}：{error.Message}（{error.NativeErrorCode}）", error);
    }

    public void Dispose()
    {
        Exited.Dispose();
        PInvoke.CloseHandle(_thread);
        PInvoke.CloseHandle(_process);
    }
}
