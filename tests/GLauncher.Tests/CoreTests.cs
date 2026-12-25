using GLauncher.Core;
using GLauncher.Core.Accounts;
using GLauncher.Core.Launch;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using GLauncher.Core.Tools;
using Xunit;

namespace GLauncher.Tests;

public abstract class TemporaryData : IDisposable
{
    protected AppPaths Paths { get; } = new(Path.Combine(Path.GetTempPath(), $"GLauncherTests-{Guid.NewGuid():N}"));

    /// <summary>The built plugin, copied next to the tests.</summary>
    protected static PluginFiles BuiltPlugin { get; } = new(Path.Combine(AppContext.BaseDirectory, "GUnlocker"));

    public void Dispose() => Directory.Delete(Paths.DataDir, true);
}

public sealed class SettingsTests : TemporaryData
{
    [Fact]
    public void SavesAndReadsBack()
    {
        var store = new SettingsStore(Paths);
        store.Update(s => s with { GameExe = @"D:\原神\GenshinImpact.exe", FpsOverlayEnabled = true });
        store.Update(s => s with
        {
            Screenshot = s.Screenshot with { Enabled = true, Hotkey = new Hotkey(0x53, Ctrl: true) }
        });

        Assert.Equal(store.Current, new SettingsStore(Paths).Current);
    }

    [Fact]
    public void WritesOnlyChanges()
    {
        var store = new SettingsStore(Paths);
        File.Delete(Paths.SettingsFile);
        store.Update(s => s with { QuickFps = s.QuickFps with { Presets = s.QuickFps.Presets.ToList() } });
        Assert.False(File.Exists(Paths.SettingsFile));
        store.Update(s => s with { LaunchArgumentsEnabled = true });
        Assert.True(File.Exists(Paths.SettingsFile));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{ "Unknown": 1 }""")]
    [InlineData("""{ "QuickFps": null }""")]
    [InlineData("""{ "PluginFolder": null }""")]
    [InlineData("""{ "PluginFolder": "relative" }""")]
    [InlineData("""{ "QuickFps": { "AdjustStep": 0 } }""")]
    [InlineData("""{ "QuickFps": { "Presets": [] } }""")]
    [InlineData("""{ "Screenshot": { "Folder": "relative" } }""")]
    public void RejectsDamagedFileAndKeepsIt(string content)
    {
        File.WriteAllText(Paths.SettingsFile, content);
        Assert.Throws<LauncherException>(() => new SettingsStore(Paths));
        Assert.Equal(content, File.ReadAllText(Paths.SettingsFile));
    }

    [Fact]
    public void RejectsDuplicateHotkeysOfEnabledTools()
    {
        var store = new SettingsStore(Paths);
        store.Update(s => s with { Screenshot = s.Screenshot with { Enabled = true, Hotkey = new Hotkey(0x26) } });
        var error = Assert.Throws<LauncherException>(() =>
            store.Update(s => s with { QuickFps = s.QuickFps with { Enabled = true } }));
        Assert.Contains("提高帧率", error.Message);
        Assert.False(store.Current.QuickFps.Enabled);
        Assert.False(SettingsStore.Read(Paths.SettingsFile).QuickFps.Enabled);
    }

    [Theory]
    [InlineData(120, true, 130)]
    [InlineData(30, true, 60)]
    [InlineData(99995, true, 100000)]
    [InlineData(int.MaxValue, true, 100000)]
    [InlineData(65, false, 60)]
    [InlineData(60, false, 60)]
    [InlineData(30, false, 30)]
    public void AdjustsFrameRate(int current, bool increase, int expected) =>
        Assert.Equal(expected, new QuickFpsSettings().Adjust(current, increase));
}

public sealed class PluginConfigTests : TemporaryData
{
    private readonly PluginSchema _schema = PluginSchema.Load(BuiltPlugin.Schema);
    private PluginConfig Config => new(Paths.PluginConfigFile, () => BuiltPlugin);

    [Fact]
    public void ShippedSchemaIsComplete()
    {
        Assert.Equal(63, _schema.Options.Count);
        Assert.All(["FpsUnlock", "TargetFps"], name => Assert.Contains(_schema.Options, o => o.Section == name));
        Assert.Equal(6, _schema.Options.Count(o => o.Warning != null));
    }

    [Fact]
    public void AcceptsLimitsThemselves()
    {
        foreach (var option in _schema.Options)
            foreach (var limit in new[] { option.Minimum, option.Maximum }.OfType<double>())
                option.Validate(limit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void QuickFpsUsesLimitOfPlugin() =>
        Assert.Equal(QuickFpsSettings.MaxFps, _schema.Options.Single(o => o.Section == "TargetFps").Maximum);

    [Theory]
    [InlineData("int", "Min = x")]
    [InlineData("bool", "Max = 1")]
    [InlineData("int", "Min = 2")]
    public void RejectsInvalidLimits(string type, string limit) => Assert.Throws<LauncherException>(() =>
        PluginSchema.Parse($"[General]\nVersion = 1\nDescription = x\n[A]\nName = a\nGroup = g\nType = {type}\nValue = 1\n{limit}\n"));

    [Fact]
    public void CreatesFileWithDefaults()
    {
        var values = Config.Load();
        Assert.All(_schema.Options, o => Assert.Equal(o.Default, values[o.Section]));
        Assert.Equal(values, Config.Load());
        Assert.Empty(Directory.GetFiles(Paths.DataDir, "*.tmp"));
    }

    [Fact]
    public void AddsMissingOptionsAndKeepsUnknownOnes()
    {
        File.WriteAllText(Paths.PluginConfigFile, "[TargetFps]\nValue = 75\n[Later]\nValue = x\n");
        Config.Load();
        var text = File.ReadAllText(Paths.PluginConfigFile);
        Assert.Contains("[TargetFps]\r\nValue = 75\r\n", text);
        Assert.Contains("[Later]\r\nValue = x\r\n", text);
        Assert.Contains("[VSync]\r\nValue = 1\r\n", text);
    }

    [Theory]
    [InlineData("TargetFps", "abc")]
    [InlineData("TargetFps", "1.5")]
    [InlineData("TargetFps", "+5")]
    [InlineData("TargetFps", "0")]
    [InlineData("TargetFps", "100001")]
    [InlineData("CameraMaxDistance", "5.9")]
    [InlineData("CameraOffsetY", "-5.1")]
    [InlineData("RainbowFixedColorIdx", "8")]
    [InlineData("FovValue", "NaN")]
    [InlineData("FovValue", "0")]
    [InlineData("FovValue", "+90")]
    [InlineData("CameraMaxDistance", "101")]
    [InlineData("FovValue", "1,5")]
    [InlineData("FpsUnlock", "true")]
    [InlineData("CraftKey", "300")]
    [InlineData("CustomTitleText", "a\nb")]
    [InlineData("Missing", "1")]
    public void RejectsInvalidValues(string section, string value)
    {
        var before = Config.Load();
        Assert.Throws<LauncherException>(() => Config.Set(section, value));
        Assert.Equal(before, Config.Load());
    }

    [Fact]
    public void ReturnsStoredValue()
    {
        Assert.Equal("a b", Config.Set("CustomTitleText", " a b "));
        Assert.Equal("a b", Config.Load()["CustomTitleText"]);
    }

    [Fact]
    public void RejectsDamagedFileAndCanReset()
    {
        File.WriteAllText(Paths.PluginConfigFile, "[TargetFps]\nValue = abc\n");
        Assert.Throws<LauncherException>(() => Config.Load());
        Config.Reset();
        Assert.Equal("120", Config.Load()["TargetFps"]);
    }

    [Fact]
    public void ConcurrentChangesAreAllKept()
    {
        Config.Set("TargetFps", "1");
        Parallel.For(0, 40, _ => Config.Change("TargetFps", v => (int.Parse(v) + 1).ToString()));
        Assert.Equal("41", Config.Load()["TargetFps"]);
    }

    [Fact]
    public void QuickFpsNeedsUnlockedFrameRate()
    {
        var settings = new AppSettings { QuickFps = new QuickFpsSettings { Enabled = true } };
        Assert.Throws<LauncherException>(() => LaunchRules.Check(settings, Config.Load));
        settings = settings with { PluginEnabled = true };
        LaunchRules.Check(settings, Config.Load);
        Config.Set("FpsUnlock", "0");
        Assert.Throws<LauncherException>(() => LaunchRules.Check(settings, Config.Load));
    }
}

public sealed class AccountTests : TemporaryData
{
    private sealed class FakeRegistry : IAccountRegistry
    {
        public string? Login { get; set; }
        public string? Read() => Login;
        public void Write(string login) => Login = login;
    }

    private readonly FakeRegistry _registry = new();
    private bool _running;
    private AccountStore Store => new(Paths, _registry, () => _running);

    [Fact]
    public void SwitchesBetweenAccounts()
    {
        _registry.Login = "a";
        var first = Store.SaveCurrent(" 大号 ");
        _registry.Login = "b";
        Assert.True(Store.HasUnsavedLogin());
        Store.SaveCurrent("小号");
        Assert.False(Store.HasUnsavedLogin());

        Store.SwitchTo(first.Id);

        Assert.Equal("a", _registry.Login);
        Assert.Equal("大号", Store.Load().Single(a => a.Login == _registry.Login).Name);
    }

    [Fact]
    public void RefusesWithoutLoginDuplicatesAndRunningGame()
    {
        Assert.Throws<LauncherException>(() => Store.SaveCurrent("x"));
        _registry.Login = "a";
        var account = Store.SaveCurrent("x");
        Assert.Throws<LauncherException>(() => Store.SaveCurrent("y"));
        _registry.Login = "b";
        _running = true;
        Assert.Throws<LauncherException>(() => Store.SwitchTo(account.Id));
        Assert.Equal("b", _registry.Login);
    }

    [Fact]
    public void RenamesAndDeletes()
    {
        _registry.Login = "a";
        var account = Store.SaveCurrent("x");
        Assert.Throws<LauncherException>(() => Store.Rename(account.Id, " "));
        Store.Rename(account.Id, "y");
        Assert.Equal("y", Assert.Single(Store.Load()).Name);
        Store.Delete(account.Id);
        Assert.Empty(Store.Load());
        Assert.Throws<LauncherException>(() => Store.Delete(account.Id));
    }

    [Fact]
    public void SwitchSucceedsWhenItsTimeCannotBeSaved()
    {
        _registry.Login = "a";
        var account = Store.SaveCurrent("x");
        _registry.Login = "b";
        using (File.Open(Paths.AccountsFile, FileMode.Open, FileAccess.Read, FileShare.Read)) Store.SwitchTo(account.Id);
        Assert.Equal("a", _registry.Login);
        Assert.Equal(account, Assert.Single(Store.Load()));
    }

    [Fact]
    public void KeepsDamagedFile()
    {
        File.WriteAllText(Paths.AccountsFile, "[{}]");
        _registry.Login = "a";
        Assert.Throws<LauncherException>(() => Store.SaveCurrent("x"));
        Assert.Equal("[{}]", File.ReadAllText(Paths.AccountsFile));
    }

    [Fact]
    public void DecodesRegistryValue()
    {
        Assert.Null(AccountRegistry.Decode(null));
        Assert.Null(AccountRegistry.Decode([0, 65]));
        Assert.Equal("AB", AccountRegistry.Decode([65, 66, 0, 67]));
        Assert.Equal("AB", AccountRegistry.Decode([65, 66]));
    }
}

public sealed class HotkeyTests
{
    [Fact]
    public void PlainKeyWorksWhileSprinting() =>
        Assert.Equal(new Hotkey(0x77), HotkeyListener.Match(0x77, Set(new Hotkey(0x77)), false, false, true));

    [Fact]
    public void CombinationNeedsItsModifiers()
    {
        var keys = Set(new Hotkey(0x53, Ctrl: true), new Hotkey(0x53));
        Assert.Equal(new Hotkey(0x53, Ctrl: true), HotkeyListener.Match(0x53, keys, true, false, false));
        Assert.Equal(new Hotkey(0x53), HotkeyListener.Match(0x53, keys, false, false, false));
        Assert.Null(HotkeyListener.Match(0x53, Set(new Hotkey(0x53, Ctrl: true)), false, false, false));
    }

    [Theory]
    [InlineData(0x10, 0x2A, false, 0xA0)]
    [InlineData(0x10, 0x36, false, 0xA1)]
    [InlineData(0x11, 0x1D, true, 0xA3)]
    [InlineData(0x12, 0x38, false, 0xA4)]
    [InlineData(0xFF, 0, false, 0)]
    [InlineData(0x41, 0x1E, false, 0x41)]
    public void ResolvesSides(int key, int scanCode, bool extended, int expected) =>
        Assert.Equal(expected, HotkeyListener.SideOf(key, scanCode, extended));

    private static HashSet<Hotkey> Set(params Hotkey[] keys) => [.. keys];
}
