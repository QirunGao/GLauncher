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

/// <summary>Options of one group below its name.</summary>
public sealed record PluginSection(string Name, IReadOnlyList<PluginOptionItem> Options);

/// <summary>An entry of the group list.</summary>
public sealed partial class PluginGroup : ObservableObject
{
    public PluginGroup(string name, IReadOnlyList<PluginOptionItem> options)
    {
        Name = name;
        Options = options;
        foreach (var option in options) option.PropertyChanged += (_, _) => OnPropertyChanged(nameof(CountText));
    }

    public string Name { get; }
    public IReadOnlyList<PluginOptionItem> Options { get; }
    public int ActiveCount => Options.Count(o => o.IsActive);
    public string CountText => ActiveCount != 0 ? ActiveCount.ToString(CultureInfo.InvariantCulture) : "";
}

public sealed partial class PluginOptionItem : ObservableObject
{
    private readonly PluginOption _option;
    private readonly PluginOptionItem? _parent;
    private readonly PluginConfig _config;
    private readonly UserInterface _ui;
    private string _value;

    public PluginOptionItem(PluginOption option, PluginOptionItem? parent, PluginConfig config, UserInterface ui)
    {
        _option = option;
        _parent = parent;
        _config = config;
        _ui = ui;
        _value = option.Default;
        if (parent != null)
            parent.PropertyChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(IsEnabled));
                OnPropertyChanged(nameof(TextOpacity));
            };
    }

    public PluginOption Option => _option;

    /// <summary>The switch at the top of the options that belong together, which can be this one.</summary>
    public PluginOptionItem Root => _parent ?? this;

    /// <summary>Whether the option has an effect, because its parent is on.</summary>
    public bool IsEnabled => _parent is not { IsOn: false };

    public bool IsActive => _option.Kind == PluginValueKind.Bool && IsOn && IsEnabled;
    public double TextOpacity => IsEnabled ? 1 : 0.5;
    public Thickness Indent => new(_parent != null ? 24 : 0, 0, 0, 0);
    public string Name => _option.Name;
    public string Hint => string.Join(" · ",
        new[] { Choices == null ? _option.Range : null, _option.NeedsRestart ? "重新启动游戏后生效" : null }
            .OfType<string>());
    public Visibility HintVisibility => Hint.Length != 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HelpVisibility => _option.Help != null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Created only when the help is opened, because the images are large animations.</summary>
    public BitmapImage HelpImage => new(new Uri(AppPaths.HelpImage(_option.Help!)));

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
            if (double.IsNaN(value)) _ui.Post(Notify);
            else Save(value.ToString("0.######", CultureInfo.InvariantCulture));
        }
    }

    public IReadOnlyList<string>? Choices => _option.Choices;

    public int ChoiceIndex
    {
        get => int.Parse(_value, CultureInfo.InvariantCulture);
        set
        {
            // The box reports -1 while it is being filled.
            if (value >= 0) Save(value.ToString(CultureInfo.InvariantCulture));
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
        if (!value && _option.Warning != null && !await _ui.ConfirmAsync("关闭功能", _option.Warning, "仍要关闭"))
        {
            _ui.Post(Notify);
            return;
        }
        Save(value ? "1" : "0");
    }

    private void Save(string value)
    {
        if (value == _value) return;
        _ui.Try("无法保存插件参数", () => _value = _config.Set(_option.Section, value));
        _ui.Post(Notify);
    }

    private void Notify() => OnPropertyChanged("");
}

public sealed partial class PluginViewModel(AppPaths paths, PluginConfig config, SettingsStore settings,
    UserInterface ui) : ObservableObject
{
    private PluginSchema? _shown;
    private PluginGroup? _lastGroup;

    [ObservableProperty] public partial IReadOnlyList<PluginGroup> Groups { get; private set; } = [];

    /// <summary>The selected group, or the results while searching.</summary>
    [ObservableProperty] public partial IReadOnlyList<PluginSection> Shown { get; private set; } = [];

    [ObservableProperty] public partial PluginGroup? SelectedGroup { get; set; }
    [ObservableProperty] public partial string Query { get; set; } = "";
    [ObservableProperty] public partial string Title { get; private set; } = "";
    [ObservableProperty] public partial string Description { get; private set; } = "";

    /// <summary>A summary for the home page.</summary>
    [ObservableProperty] public partial string Status { get; private set; } = "";

    [ObservableProperty] public partial string StatusGlyph { get; private set; } = "";
    [ObservableProperty] public partial string Error { get; private set; } = "";
    [ObservableProperty] public partial bool HasError { get; private set; }
    [ObservableProperty] public partial bool IsInstalled { get; private set; }
    [ObservableProperty] public partial bool IsMissing { get; private set; }
    [ObservableProperty] public partial bool HasOptions { get; private set; }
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
            if (IsInstalled) LoadOptions();
            else Clear();
            HasError = false;
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            Clear();
            Error = UserInterface.Describe(e);
            HasError = true;
        }
        IsMissing = !IsInstalled;
        HasOptions = Groups.Count != 0;
        ShowStatus();
    }

    private void LoadOptions()
    {
        var values = config.Load();
        var schema = config.Schema;
        if (_shown != schema)
        {
            _shown = schema;
            Title = $"GUnlocker {schema.Version}";
            Description = $"{schema.Description} · 参数修改后立即生效";
            var items = new Dictionary<string, PluginOptionItem>();
            foreach (var option in schema.Options)
                items.Add(option.Section,
                    new PluginOptionItem(option, option.Parent == null ? null : items[option.Parent], config, ui));
            var selected = _lastGroup?.Name;
            Query = "";
            Groups = items.Values.GroupBy(i => i.Option.Group).Select(g => new PluginGroup(g.Key, g.ToList())).ToList();
            SelectedGroup = Groups.FirstOrDefault(g => g.Name == selected) ?? Groups[0];
        }
        foreach (var item in Groups.SelectMany(g => g.Options)) item.Load(values[item.Option.Section]);
    }

    private void Clear()
    {
        _shown = null;
        Title = "GUnlocker";
        Description = "";
        Groups = [];
        Shown = [];
    }

    private void ShowStatus()
    {
        Status = this switch
        {
            { IsMissing: true } => "还没有安装",
            { HasError: true } => "参数不可用",
            { NeedsTrust: true } => "插件文件需要确认",
            _ => $"{_shown!.Description}，已开启 {Groups.Sum(g => g.ActiveCount)} 项"
        };
        StatusGlyph = IsMissing || HasError || NeedsTrust ? "\uE7BA" : "\uEA86";
    }

    partial void OnSelectedGroupChanged(PluginGroup? value)
    {
        if (value == null) return;
        _lastGroup = value;
        Query = "";
        Shown = [new PluginSection(value.Name, value.Options)];
    }

    partial void OnQueryChanged(string value)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            // The list of groups also clears the selection when it receives new groups.
            if (_lastGroup != null && Groups.Contains(_lastGroup)) SelectedGroup = _lastGroup;
            return;
        }
        SelectedGroup = null;
        // Options that belong together stay together.
        Shown = Groups.Select(g =>
        {
            var found = g.Options.Where(o => o.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Select(o => o.Root).ToHashSet();
            return new PluginSection(g.Name, g.Options.Where(o => found.Contains(o.Root)).ToList());
        }).Where(g => g.Options.Count != 0).ToList();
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

    [RelayCommand]
    private void OpenFolder() => ui.OpenFolder(Folder);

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
    public DataTemplate? Choice { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) =>
        (item as PluginOptionItem)?.Option switch
        {
            { Choices: not null } => Choice,
            { Kind: PluginValueKind.Bool } => Bool,
            { Kind: PluginValueKind.Int or PluginValueKind.Float } => Number,
            { Kind: PluginValueKind.Key } => Key,
            { Kind: PluginValueKind.String } => Text,
            _ => null
        };
}
