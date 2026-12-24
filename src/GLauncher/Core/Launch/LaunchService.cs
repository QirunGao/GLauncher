using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using GLauncher.Core.Game;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;

namespace GLauncher.Core.Launch;

/// <summary>Launcher side of a game start: checks everything, then hands over to the elevated helper.</summary>
public sealed class LaunchService(AppPaths paths, SettingsStore settings, PluginConfig plugin)
{
    private const int ErrorCancelled = 1223;
    private int _launching;

    /// <summary>The helper program and whether to elevate it. Changed only by tests.</summary>
    internal string HelperPath { get; init; } = Environment.ProcessPath!;

    internal bool Elevate { get; init; } = true;

    /// <summary>Information and errors from the helper while the game runs. Raised on a worker thread.</summary>
    public event Action<SessionMessage>? MessageReceived;

    /// <summary>Raised on a worker thread when the helper has ended.</summary>
    public event Action? SessionEnded;

    /// <summary>Completes when the game runs. Any problem prevents the start and is thrown.</summary>
    public async Task StartAsync()
    {
        if (Interlocked.Exchange(ref _launching, 1) != 0) throw new LauncherException("正在启动游戏。");
        try
        {
            await Task.Run(CheckBeforeStart);
            await RunHelperAsync();
        }
        finally
        {
            Volatile.Write(ref _launching, 0);
        }
    }

    private void CheckBeforeStart()
    {
        var current = settings.Current;
        current.Validate();
        var installation = GameInstallation.Open(current.GameExe);
        if (GameInstallation.IsRunning()) throw new LauncherException("游戏已经在运行。");
        if (current.PluginEnabled || current.QuickFps.Enabled) LaunchRules.Check(current, plugin.Load());
        if (current.PluginEnabled) UnlockerCheck.Run(AppPaths.PluginDll, installation.ExePath);
    }

    private async Task RunHelperAsync()
    {
        var pipeName = $"GLauncher.{Guid.NewGuid():N}";
        var pipe = new NamedPipeServerStream(pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);
        var reader = new StreamReader(pipe, new UTF8Encoding(false, true));
        Process? helper = null;
        var handedOver = false;
        try
        {
            // ShellExecute blocks until the user answers the administrator prompt.
            helper = await Task.Run(() => StartHelper(pipeName));
            var exited = helper.WaitForExitAsync();
            using (var cancel = new CancellationTokenSource())
            {
                var connected = pipe.WaitForConnectionAsync(cancel.Token);
                if (await Task.WhenAny(connected, exited) != connected)
                {
                    await cancel.CancelAsync();
                    throw UnexpectedExit(helper);
                }
                await connected;
            }

            if (await reader.ReadLineAsync() is not { } line)
            {
                await exited;
                throw UnexpectedExit(helper);
            }
            var message = SessionMessage.Parse(line);
            if (message.Kind != SessionMessageKind.Started) throw new LauncherException(message.Text);
            handedOver = true;
            _ = Task.Run(() => ListenAsync(helper, reader));
        }
        finally
        {
            if (!handedOver)
            {
                reader.Dispose();
                helper?.Dispose();
            }
        }
    }

    private Process StartHelper(string pipeName)
    {
        var info = new ProcessStartInfo(HelperPath) { UseShellExecute = Elevate, Verb = Elevate ? "runas" : "" };
        foreach (var argument in SessionArguments.Create(paths.DataDir, pipeName)) info.ArgumentList.Add(argument);
        try
        {
            return Process.Start(info) ?? throw new LauncherException("无法启动辅助进程。");
        }
        catch (Win32Exception e) when (e.NativeErrorCode == ErrorCancelled)
        {
            throw new LauncherException("没有获得管理员权限，未启动游戏。", e);
        }
        catch (Win32Exception e)
        {
            throw new LauncherException($"无法启动辅助进程：{e.Message}", e);
        }
    }

    private LauncherException UnexpectedExit(Process helper) =>
        new($"辅助进程意外退出（代码 {helper.ExitCode}），详情见 {paths.SessionLog}");

    private async Task ListenAsync(Process helper, StreamReader reader)
    {
        try
        {
            while (await reader.ReadLineAsync() is { } line) MessageReceived?.Invoke(SessionMessage.Parse(line));
            await helper.WaitForExitAsync();
            if (helper.ExitCode != 0)
                MessageReceived?.Invoke(new SessionMessage(SessionMessageKind.Error, UnexpectedExit(helper).Message));
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            MessageReceived?.Invoke(new SessionMessage(SessionMessageKind.Error, $"与辅助进程的连接中断：{e.Message}"));
        }
        finally
        {
            reader.Dispose();
            helper.Dispose();
            SessionEnded?.Invoke();
        }
    }
}
