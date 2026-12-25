using GLauncher.Core;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using Xunit;

namespace GLauncher.Tests;

public sealed class PluginFilesTests : TemporaryData
{
    private PluginFiles Installed => PluginFiles.Of(Paths, new AppSettings());

    [Fact]
    public void ImportsBothFiles()
    {
        var hash = Installed.Import(BuiltPlugin.Dll);
        Assert.Equal(Paths.DefaultPluginFolder, Installed.Folder);
        Assert.Equal(File.ReadAllBytes(BuiltPlugin.Dll), File.ReadAllBytes(Installed.Dll));
        Assert.Equal(File.ReadAllBytes(BuiltPlugin.Schema), File.ReadAllBytes(Installed.Schema));
        Assert.Equal(BuiltPlugin.ReadHash(), hash);
        Assert.Equal(hash, Installed.Import(Installed.Dll)); // Its own file, for example after an update by hand.
        Assert.Equal(2, Directory.GetFiles(Installed.Folder).Length);
    }

    [Fact]
    public void RefusesIncompleteDownload()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Paths.DataDir, "Download")).FullName;
        var dll = Path.Combine(folder, PluginFiles.DllName);
        File.Copy(BuiltPlugin.Dll, dll);
        Assert.Contains("config.ini", Assert.Throws<LauncherException>(() => Installed.Import(dll)).Message);
        File.WriteAllText(Path.Combine(folder, "config.ini"), "damaged");
        Assert.Throws<LauncherException>(() => Installed.Import(dll));
        Assert.Throws<LauncherException>(() => Installed.Import(BuiltPlugin.Schema));
        Assert.False(Installed.Exist);
    }

    [Fact]
    public void KeepsInstalledFilesWhileLibraryIsInUse()
    {
        var hash = Installed.Import(BuiltPlugin.Dll);
        using (Installed.LockTrusted(hash))
        {
            Assert.Contains("关闭游戏",
                Assert.Throws<LauncherException>(() => Installed.Import(BuiltPlugin.Dll)).Message);
            Assert.ThrowsAny<Exception>(() => File.WriteAllText(Installed.Dll, "x"));
            Assert.ThrowsAny<Exception>(() => File.Delete(Installed.Dll));
        }
        Assert.Equal(hash, Installed.ReadHash());
        Assert.Equal(2, Directory.GetFiles(Installed.Folder).Length);
    }

    [Fact]
    public void ConfigurationFollowsInstalledPlugin()
    {
        Installed.Import(BuiltPlugin.Dll);
        var config = new PluginConfig(Paths.PluginConfigFile, () => Installed);
        config.Load();
        Assert.Same(config.Schema, config.Schema);

        File.AppendAllText(Installed.Schema, "\n[Later]\nName = a\nGroup = g\nType = int\nValue = 7\n");
        Assert.Equal("7", config.Load()["Later"]);
    }
}
