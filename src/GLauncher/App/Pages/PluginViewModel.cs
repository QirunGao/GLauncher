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
        ui.Try("无法保存插件参数", () =>
        {
            config.Set(option.Section, value);
            _value = value;
        });
        ui.Post(Notify);
    }

    private void Notify() => OnPropertyChanged("");
}

public sealed partial class PluginViewModel(PluginConfig config, SettingsStore settings, UserInterface ui)
    : ObservableObject, IRefreshable
{
    [ObservableProperty] public partial IReadOnlyList<PluginGroup> Groups { get; private set; } = [];
    [ObservableProperty] public partial string Description { get; private set; } = "";
    [ObservableProperty] public partial string Error { get; private set; } = "";
    [ObservableProperty] public partial bool HasError { get; private set; }

    public bool PluginEnabled
    {
        get => settings.Current.PluginEnabled;
        set
        {
            ui.Try("无法保存设置", () => settings.Update(s => s with { PluginEnabled = value }));
            ui.Post(() => OnPropertyChanged());
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(PluginEnabled));
        try
        {
            var values = config.Load();
            if (Groups.Count == 0)
            {
                Description = $"版本 {config.Schema.Version}，{config.Schema.Description}";
                Groups = config.Schema.Options.GroupBy(o => o.Group)
                    .Select(g => new PluginGroup(g.Key,
                        g.Select(o => new PluginOptionItem(o, config, ui)).ToList())).ToList();
            }
            foreach (var item in Groups.SelectMany(g => g.Options)) item.Load(values[item.Option.Section]);
            HasError = false;
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Groups = [];
            Error = UserInterface.Describe(e);
            HasError = true;
        }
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
