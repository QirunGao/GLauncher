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
        _plugin = new PluginConfig(Paths.PluginConfigFile, AppPaths.PluginSchema);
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
        _settings.Update(s => s with { PluginEnabled = true });
        var error = await Assert.ThrowsAsync<LauncherException>(Service().StartAsync);
        Assert.Contains("不支持当前的游戏版本", error.Message);
        Assert.False(File.Exists(marker));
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
