using System.Diagnostics;
using System.Reflection;
using GLauncher.Core;
using GLauncher.Core.Plugin;
using Xunit;

namespace GLauncher.Tests;

/// <summary>Installs all hooks of GUnlocker in a mapped copy of the game file, which never runs.</summary>
public sealed class HookTests : TemporaryData
{
    private static readonly string ImageTest = typeof(HookTests).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "ImageTest").Value!;

    private (int ExitCode, string Output) Run()
    {
        var info = new ProcessStartInfo(ImageTest) { RedirectStandardOutput = true };
        info.ArgumentList.Add(GameFileFactAttribute.GameExe);
        info.ArgumentList.Add(Paths.PluginConfigFile);
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    [GameFileTheory]
    [InlineData("0")]
    [InlineData("1")]
    public void InstallsAllHooks(string switches)
    {
        var config = new PluginConfig(Paths.PluginConfigFile, AppPaths.PluginSchema);
        foreach (var option in config.Schema.Options.Where(o => o.Kind == PluginValueKind.Bool &&
                                                                o.Section is not ("DebugConsole" or "DumpOffsets")))
            config.Set(option.Section, switches);
        var (exitCode, output) = Run();
        Assert.True(exitCode == 0, output);
    }

    /// <summary>GUnlocker has no defaults of its own.</summary>
    [GameFileFact]
    public void RefusesIncompleteConfiguration()
    {
        File.WriteAllText(Paths.PluginConfigFile, "[FpsUnlock]\nValue = 1\n");
        var (exitCode, output) = Run();
        Assert.Equal(2, exitCode);
        Assert.Contains("Missing setting [TargetFps]", output);
    }
}
