using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GLauncher.Core;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GLauncher.App.Pages;

public sealed record PluginGroup(string Name, IReadOnlyList<PluginOptionItem> Options);

public sealed partial class PluginOptionItem(PluginOption option, PluginConfig config, UserInterface ui)
    : ObservableObject
{
    private string _value = option.Default;

    public PluginOption Option => option;
    public string Name => option.Name;
    public string Hint => string.Join(" · ",
        new[] { option.Range, option.NeedsRestart ? "重新启动游戏后生效" : null }.OfType<string>());
    public Visibility HintVisibility => Hint.Length != 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HelpVisibility => option.Help != null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Created only when the help is opened, because the images are large animations.</summary>
    public BitmapImage HelpImage => new(new Uri(AppPaths.HelpImage(option.Help!)));

    public bool IsOn
    {
        get => _value == "1";
        set
        {
            if (value != IsOn) _ = SwitchAsync(value);
        }
    }

    public double Number
    {
        get => double.Parse(_value, CultureInfo.InvariantCulture);
        set
        {
            // An emptied box has no number; show the stored one again.
            if (double.IsNaN(value)) ui.Post(Notify);
            else Save(value.ToString("0.######", CultureInfo.InvariantCulture));
        }
    }

    public string Text
    {
        get => _value;
        set => Save(value);
    }

    public object Key
    {
        get => new Hotkey(int.Parse(_value, CultureInfo.InvariantCulture));
        set => Save(((Hotkey)value).Key.ToString(CultureInfo.InvariantCulture));
    }

    public void Load(string value)
    {
        if (_value == value) return;
        _value = value;
        Notify();
    }

    private async Task SwitchAsync(bool value)
    {
        if (!value && option.Warning != null && !await ui.ConfirmAsync("关闭功能", option.Warning, "仍要关闭"))
        {
            ui.Post(Notify);
            return;
        }
        Save(value ? "1" : "0");
    }

    private void Save(string value)
    {
        if (value == _value) return;
        ui.Try("无法保存插件参数", () => _value = config.Set(option.Section, value));
        ui.Post(Notify);
    }

    private void Notify() => OnPropertyChanged("");
}

public sealed partial class PluginViewModel(AppPaths paths, PluginConfig config, SettingsStore settings,
    UserInterface ui) : ObservableObject
{
    private PluginSchema? _shown;

    [ObservableProperty] public partial IReadOnlyList<PluginGroup> Groups { get; private set; } = [];
    [ObservableProperty] public partial string Description { get; private set; } = "";
    [ObservableProperty] public partial string Error { get; private set; } = "";
    [ObservableProperty] public partial bool HasError { get; private set; }
    [ObservableProperty] public partial bool IsInstalled { get; private set; }
    [ObservableProperty] public partial bool NeedsTrust { get; private set; }

    public string Folder => Files.Folder;
    public bool HasCustomFolder => settings.Current.PluginFolder.Length != 0;
    private PluginFiles Files => PluginFiles.Of(paths, settings.Current);

    public bool PluginEnabled
    {
        get => settings.Current.PluginEnabled;
        set => ui.Save(settings, s => s with { PluginEnabled = value }, () => OnPropertyChanged(nameof(PluginEnabled)));
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(PluginEnabled));
        OnPropertyChanged(nameof(Folder));
        OnPropertyChanged(nameof(HasCustomFolder));
        try
        {
            IsInstalled = Files.Exist;
            NeedsTrust = IsInstalled && Files.ReadHash() != settings.Current.PluginHash;
            if (!IsInstalled)
            {
                Description = "还没有安装插件。请下载并解压 GUnlocker，然后点击“导入”选择其中的 GUnlocker.dll。";
                Clear();
                HasError = false;
                return;
            }
            var values = config.Load();
            var schema = config.Schema;
            if (_shown != schema)
            {
                _shown = schema;
                Description = $"版本 {schema.Version}，{schema.Description}";
                Groups = schema.Options.GroupBy(o => o.Group)
                    .Select(g => new PluginGroup(g.Key,
                        g.Select(o => new PluginOptionItem(o, config, ui)).ToList())).ToList();
            }
            foreach (var item in Groups.SelectMany(g => g.Options)) item.Load(values[item.Option.Section]);
            HasError = false;
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Clear();
            Error = UserInterface.Describe(e);
            HasError = true;
        }
    }

    private void Clear()
    {
        _shown = null;
        Groups = [];
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        await ui.TryAsync("无法导入插件", async () =>
        {
            if (await ui.PickFileAsync(".dll") is not { } dll) return;
            var hash = Files.Import(dll);
            settings.Update(s => s with { PluginHash = hash });
        });
        Refresh();
    }

    [RelayCommand]
    private async Task ChooseFolderAsync()
    {
        await ui.TryAsync("无法更改插件目录", async () =>
        {
            if (await ui.PickFolderAsync() is { } folder) UseFolder(folder);
        });
        Refresh();
    }

    [RelayCommand]
    private void UseDefaultFolder()
    {
        ui.Try("无法更改插件目录", () => UseFolder(""));
        Refresh();
    }

    /// <summary>A plugin that is already in the folder must be confirmed before it is used.</summary>
    private void UseFolder(string folder) => settings.Update(s => s with { PluginFolder = folder });

    [RelayCommand]
    private async Task TrustAsync()
    {
        var hash = "";
        if (!ui.Try("无法读取插件", () => hash = Files.ReadHash())) return;
        if (!await ui.ConfirmAsync("确认插件文件",
                $"插件会在以管理员权限运行的游戏中执行。只确认你自己下载或更新的文件。\n\n{Files.Dll}\nSHA-256：{hash}", "确认使用")) return;
        ui.Try("无法保存设置", () => settings.Update(s => s with { PluginHash = hash }));
        Refresh();
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        if (!await ui.ConfirmAsync("恢复默认参数", "所有插件参数都会恢复为默认值。", "恢复")) return;
        ui.Try("无法恢复默认参数", config.Reset);
        Refresh();
    }
}

/// <summary>Chooses the input control for an option.</summary>
public sealed partial class PluginEditorSelector : DataTemplateSelector
{
    public DataTemplate? Bool { get; set; }
    public DataTemplate? Number { get; set; }
    public DataTemplate? Text { get; set; }
    public DataTemplate? Key { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) =>
        (item as PluginOptionItem)?.Option.Kind switch
        {
            PluginValueKind.Bool => Bool,
            PluginValueKind.Int or PluginValueKind.Float => Number,
            PluginValueKind.Key => Key,
            PluginValueKind.String => Text,
            _ => null
        };
}
