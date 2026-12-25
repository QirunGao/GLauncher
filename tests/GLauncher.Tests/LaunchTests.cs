using System.Diagnostics;
using GLauncher.Core;
using GLauncher.Core.Game;
using GLauncher.Core.Launch;
using GLauncher.Core.Plugin;
using Xunit;

namespace GLauncher.Tests;

/// <summary>Needs a supported game executable. Its path can be set with GLAUNCHER_TEST_GAME.</summary>
public sealed class GameFileFactAttribute : FactAttribute
{
    public static string GameExe { get; } = Environment.GetEnvironmentVariable("GLAUNCHER_TEST_GAME")
        ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\..\..\..\..\GenshinImpact.exe"));

    public GameFileFactAttribute()
    {
        if (!File.Exists(GameExe)) Skip = $"没有游戏文件：{GameExe}";
    }
}

public sealed class GameFileTheoryAttribute : TheoryAttribute
{
    public GameFileTheoryAttribute() => Skip = new GameFileFactAttribute().Skip;
}

public sealed class LaunchTests : TemporaryData
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Fact]
    public void HandshakeMatchesNativeSize() => Assert.Equal(12304, Handshake.Size);

    [Fact]
    public void OpensOnlyTheGame()
    {
        var file = Path.Combine(Paths.DataDir, "GenshinImpact.exe");
        Assert.Throws<LauncherException>(() => GameInstallation.Open(file));
        File.WriteAllText(file, "");
        Assert.Equal(file, GameInstallation.Open(file).ExePath);
        Assert.Throws<LauncherException>(() => GameInstallation.Open(Cmd));
        Assert.Throws<LauncherException>(() => GameInstallation.Open(""));
    }

    [GameFileFact]
    public void AcceptsSupportedGame() => UnlockerCheck.Run(AppPaths.PluginDll, GameFileFactAttribute.GameExe);

    [Fact]
    public void RejectsOtherPrograms()
    {
        var error = Assert.Throws<LauncherException>(() => UnlockerCheck.Run(AppPaths.PluginDll, Cmd));
        Assert.Contains("不支持当前的游戏版本", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MZ")]
    [InlineData("This is a text file.")]
    public void RejectsFilesThatAreNoPrograms(string content)
    {
        var file = Path.Combine(Paths.DataDir, "GenshinImpact.exe");
        File.WriteAllText(file, content);
        var error = Assert.Throws<LauncherException>(() => UnlockerCheck.Run(AppPaths.PluginDll, file));
        Assert.Contains("不是有效的游戏程序", error.Message);
    }

    [Fact]
    public void Rejects32BitPrograms()
    {
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "cmd.exe");
        var error = Assert.Throws<LauncherException>(() => UnlockerCheck.Run(AppPaths.PluginDll, file));
        Assert.Contains("不是有效的游戏程序", error.Message);
    }

    [Fact]
    public void ReportsUnreadableGame()
    {
        var file = Path.Combine(Paths.DataDir, "missing.exe");
        var error = Assert.Throws<LauncherException>(() => UnlockerCheck.Run(AppPaths.PluginDll, file));
        Assert.Contains("无法读取游戏文件", error.Message);
    }

    [Fact]
    public void RejectsMissingDamagedOrForeignPlugin()
    {
        Assert.Throws<LauncherException>(() => UnlockerCheck.Run(Path.Combine(Paths.DataDir, "x.dll"), Cmd));
        var damaged = Path.Combine(Paths.DataDir, "damaged.dll");
        File.WriteAllText(damaged, "MZ");
        Assert.Throws<LauncherException>(() => UnlockerCheck.Run(damaged, Cmd));
        var foreign = Path.Combine(Environment.SystemDirectory, "version.dll");
        Assert.Contains("缺少接口", Assert.Throws<LauncherException>(() => UnlockerCheck.Run(foreign, Cmd)).Message);
    }

    /// <summary>The real plugin runs in a process that is not the game: it must refuse and explain why.</summary>
    [Fact]
    public void ReportsFailedInitialization()
    {
        new PluginConfig(Paths.PluginConfigFile, AppPaths.PluginSchema).Load();
        using var game = GameProcess.CreateSuspended(Cmd, "/c exit 7");
        var error = Assert.Throws<LauncherException>(() =>
            game.Inject(AppPaths.PluginDll, Paths.PluginConfigFile, Paths.UnlockerLog));
        game.Terminate();
        Assert.StartsWith("插件初始化失败：\n", error.Message);
        Assert.True(error.Message.Length > 20, error.Message);
        Assert.True(game.Exited.WaitOne(0));
        Assert.True(File.Exists(Paths.UnlockerLog));
    }

    [Fact]
    public void ReportsPluginThatCannotBeLoaded()
    {
        using var game = GameProcess.CreateSuspended(Cmd, "/c exit 7");
        var error = Assert.Throws<LauncherException>(() =>
            game.Inject(Path.Combine(Paths.DataDir, "x.dll"), Paths.PluginConfigFile, Paths.UnlockerLog));
        Assert.Contains("没有加载插件", error.Message);
        game.Terminate();
    }

    [Fact]
    public void PassesArgumentsAndResumes()
    {
        using var game = GameProcess.CreateSuspended(Cmd, "/c exit 7");
        using var process = Process.GetProcessById(game.Id);
        _ = process.SafeHandle;
        Assert.False(game.Exited.WaitOne(300));
        game.Resume();
        Assert.True(game.Exited.WaitOne(10000));
        Assert.Equal(7, process.ExitCode);
    }
}
