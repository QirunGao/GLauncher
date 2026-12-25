using System.Collections.Concurrent;
using System.Reflection;
using GLauncher.Core;
using GLauncher.Core.Launch;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using Xunit;

namespace GLauncher.Tests;

/// <summary>Starts games through the real launcher program, without elevation. cmd.exe stands in for the game.</summary>
public sealed class SessionTests : TemporaryData
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    private static readonly string Launcher = typeof(SessionTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "LauncherExe").Value!;

    private readonly SettingsStore _settings;
    private readonly PluginConfig _plugin;
    private readonly string _game;

    public SessionTests()
    {
        _settings = new SettingsStore(Paths);
        _plugin = new PluginConfig(Paths.PluginConfigFile, () => PluginFiles.Of(Paths, _settings.Current));
        _game = Path.Combine(Paths.DataDir, "GenshinImpact.exe");
    }

    private LaunchService Service(string? helper = null) =>
        new(Paths, _settings, _plugin) { HelperPath = helper ?? Launcher, Elevate = false };

    private void UseGame(string arguments)
    {
        File.Copy(Cmd, _game);
        _settings.Update(s => s with
        {
            GameExe = _game, LaunchArgumentsEnabled = true, LaunchArguments = arguments
        });
    }

    [Fact]
    public async Task StartsGameAndReportsItsEnd()
    {
        var marker = Path.Combine(Paths.DataDir, "marker.txt");
        UseGame($"/c echo %cd%>\"{marker}\"");
        var service = Service();
        var messages = new ConcurrentQueue<SessionMessage>();
        var ended = new TaskCompletionSource();
        service.MessageReceived += messages.Enqueue;
        service.SessionEnded += ended.SetResult;

        await service.StartAsync();
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(Paths.DataDir, File.ReadAllText(marker).Trim());
        Assert.Empty(messages);
        Assert.Contains("插件关闭", File.ReadAllText(Paths.SessionLog));
    }

    /// <summary>Turning on the plugin while the game runs does not load it into this game.</summary>
    [Fact]
    public async Task QuickFpsNeedsPluginThatWasLoadedAtStart()
    {
        UseGame("/c ping -n 5 127.0.0.1 >nul");
        var service = Service();
        var received = new TaskCompletionSource<SessionMessage>();
        var ended = new TaskCompletionSource();
        service.MessageReceived += message => received.TrySetResult(message);
        service.SessionEnded += ended.SetResult;

        await service.StartAsync();
        _settings.Update(s => s with { PluginEnabled = true, QuickFps = s.QuickFps with { Enabled = true } });

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(SessionMessageKind.Error, message.Kind);
        Assert.Contains("启动时没有加载插件", message.Text);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task ReportsGameThatCannotStart()
    {
        File.WriteAllText(_game, "not a program");
        _settings.Update(s => s with { GameExe = _game });
        var error = await Assert.ThrowsAsync<LauncherException>(Service().StartAsync);
        Assert.StartsWith("无法创建游戏进程", error.Message);
    }

    [Fact]
    public async Task UnsupportedGameIsNotStartedWithPlugin()
    {
        var marker = Path.Combine(Paths.DataDir, "marker.txt");
        UseGame($"/c echo x>\"{marker}\"");
        var files = PluginFiles.Of(Paths, _settings.Current);
        _settings.Update(s => s with { PluginEnabled = true, PluginHash = files.Import(BuiltPlugin.Dll) });
        var error = await Assert.ThrowsAsync<LauncherException>(Service().StartAsync);
        Assert.Contains("不支持当前的游戏版本", error.Message);
        Assert.False(File.Exists(marker));
        Assert.False(File.Exists(Paths.SessionLog)); // The helper was not even asked for.
    }

    [Fact]
    public async Task ChangedOrMissingPluginIsNotLoaded()
    {
        UseGame("/c exit 0");
        _settings.Update(s => s with { PluginEnabled = true });
        Assert.Contains("还没有安装插件",
            (await Assert.ThrowsAsync<LauncherException>(Service().StartAsync)).Message);

        var files = PluginFiles.Of(Paths, _settings.Current);
        _settings.Update(s => s with { PluginHash = files.Import(BuiltPlugin.Dll) });
        File.AppendAllText(files.Dll, "x");
        Assert.Contains("与确认过的不同",
            (await Assert.ThrowsAsync<LauncherException>(Service().StartAsync)).Message);
        Assert.False(File.Exists(Paths.SessionLog)); // The helper was not even asked for.
    }

    [Fact]
    public async Task OverlayWithoutAdministratorRightsPreventsStart()
    {
        if (Environment.IsPrivilegedProcess) return;
        var marker = Path.Combine(Paths.DataDir, "marker.txt");
        UseGame($"/c echo x>\"{marker}\"");
        _settings.Update(s => s with { FpsOverlayEnabled = true });
        var error = await Assert.ThrowsAsync<LauncherException>(Service().StartAsync);
        Assert.Contains("管理员权限", error.Message);
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public async Task ReportsHelperThatExits()
    {
        UseGame("/c exit 0");
        var helper = Path.Combine(Environment.SystemDirectory, "where.exe");
        var error = await Assert.ThrowsAsync<LauncherException>(Service(helper).StartAsync);
        Assert.Contains("辅助进程意外退出", error.Message);
    }
}
