using System.IO.Pipes;
using System.Text;
using GLauncher.Core.Game;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;

namespace GLauncher.Core.Launch;

/// <summary>
/// Runs in the elevated helper process: starts the game, injects GUnlocker and keeps the tools alive until the
/// game ends. The tools live here because Windows hides the keyboard input of the elevated game from the launcher.
/// </summary>
internal sealed class GameSession : IDisposable
{
    private static readonly TimeSpan SettingsInterval = TimeSpan.FromMilliseconds(500);

    private readonly NamedPipeClientStream _pipe;
    private readonly StreamWriter _writer;
    private readonly Lock _writeGate = new();

    private GameSession(string pipeName)
    {
        _pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
        _pipe.Connect(10000);
        _writer = new StreamWriter(_pipe, new UTF8Encoding(false)) { AutoFlush = true };
    }

    /// <summary>Returns the exit code of the helper process.</summary>
    public static int Run(string dataDir, string pipeName)
    {
        var paths = new AppPaths(dataDir);
        Log.Open(paths.SessionLog);
        try
        {
            using var session = new GameSession(pipeName);
            return session.Run(paths);
        }
        catch (Exception e)
        {
            // Without the pipe the launcher reports the exit of this process; the log has the reason.
            Log.Write($"辅助进程异常：{e}");
            return 2;
        }
    }

    private int Run(AppPaths paths)
    {
        GameProcess? game = null;
        SessionTools? tools = null;
        bool pluginLoaded;
        try
        {
            var settingsVersion = File.GetLastWriteTimeUtc(paths.SettingsFile);
            try
            {
                var settings = SettingsStore.Read(paths.SettingsFile);
                var installation = GameInstallation.Open(settings.GameExe);
                var files = PluginFiles.Of(paths, settings);
                var plugin = new PluginConfig(paths.PluginConfigFile, () => files);
                // Locked until the game has loaded it.
                using var trusted = settings.PluginEnabled ? files.LockTrusted(settings.PluginHash) : null;
                LaunchRules.Check(settings, plugin.Load);

                Log.Write($"启动 {installation.ExePath}，插件{(settings.PluginEnabled ? "开启" : "关闭")}");
                game = GameProcess.CreateSuspended(installation.ExePath,
                    settings.LaunchArgumentsEnabled ? settings.LaunchArguments : "");
                pluginLoaded = settings.PluginEnabled;
                if (pluginLoaded)
                    game.Inject(files.Dll, paths.PluginConfigFile, paths.UnlockerLog);
                tools = new SessionTools(game.Id, plugin, Send);
                tools.Apply(settings);
                game.Resume();
            }
            catch (Exception e)
            {
                var message = e is LauncherException ? e.Message : e.ToString();
                try
                {
                    game?.Terminate();
                }
                catch (LauncherException termination)
                {
                    message += "\n\n" + termination.Message;
                }
                Send(SessionMessageKind.Failed, message);
                return 1;
            }

            Send(SessionMessageKind.Started, "游戏已启动");
            WatchSettings(paths, settingsVersion, game, tools, pluginLoaded);
            Log.Write("游戏已退出");
            return 0;
        }
        finally
        {
            tools?.Dispose();
            game?.Dispose();
        }
    }

    /// <summary>Applies changed tool settings until the game ends. The plugin switch only affects the next start, so
    /// what counts here is whether this game has the plugin.</summary>
    private void WatchSettings(AppPaths paths, DateTime version, GameProcess game, SessionTools tools, bool pluginLoaded)
    {
        while (!game.Exited.WaitOne(SettingsInterval))
        {
            var current = File.GetLastWriteTimeUtc(paths.SettingsFile);
            if (current == version) continue;
            version = current;
            try
            {
                var settings = SettingsStore.Read(paths.SettingsFile);
                if (settings.QuickFps.Enabled && !pluginLoaded)
                {
                    Send(SessionMessageKind.Error, "快捷调帧在本次游戏中不可用，因为启动时没有加载插件。");
                    settings = settings with { QuickFps = settings.QuickFps with { Enabled = false } };
                }
                tools.Apply(settings);
            }
            catch (Exception e)
            {
                Send(SessionMessageKind.Error,
                    "工具设置没有生效：" + (e is LauncherException ? e.Message : e.ToString()));
            }
        }
    }

    private void Send(SessionMessageKind kind, string text)
    {
        Log.Write($"[{kind}] {text}");
        lock (_writeGate)
        {
            try
            {
                _writer.WriteLine(new SessionMessage(kind, text).Serialize());
            }
            catch (IOException)
            {
                // The launcher was closed. The game and the tools keep running; the log has the message.
            }
        }
    }

    public void Dispose()
    {
        try
        {
            _writer.Dispose();
        }
        catch (IOException)
        {
            // The launcher was closed.
        }
        _pipe.Dispose();
    }
}
