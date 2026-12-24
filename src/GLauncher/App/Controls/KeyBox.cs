using GLauncher.Core.Settings;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace GLauncher.App.Controls;

/// <summary>Shows a key and records a new one after a click. Esc cancels.</summary>
public sealed partial class KeyBox : StackPanel
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value),
        typeof(object), typeof(KeyBox), new PropertyMetadata(null, (box, _) => ((KeyBox)box).ShowValue()));

    private readonly Button _record = new() { MinWidth = 130 };
    private readonly Button _clear = new() { Content = "清除", Visibility = Visibility.Collapsed };
    private bool _recording;
    private bool _ignoreRelease;

    public KeyBox()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        VerticalAlignment = VerticalAlignment.Center;
        ToolTipService.SetToolTip(_record, "点击后按下新按键，按 Esc 取消");
        Children.Add(_clear);
        Children.Add(_record);

        _record.Click += (_, _) => SetRecording(true);
        _record.LostFocus += (_, _) => SetRecording(false);
        _record.PreviewKeyDown += OnKeyDown;
        _record.PreviewKeyUp += (_, e) =>
        {
            // The release of Enter or Space would click the button again.
            e.Handled = _recording || _ignoreRelease;
            _ignoreRelease = false;
        };
        _clear.Click += (_, _) => Value = new Hotkey(0);
        ShowValue();
    }

    /// <summary>A <see cref="Hotkey"/>. XAML properties cannot have the type of a plain .NET struct.</summary>
    public object? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool AllowModifiers { get; set; }
    public bool AllowClear { get; set; }

    private void SetRecording(bool recording)
    {
        _recording = recording;
        ShowValue();
    }

    private void ShowValue()
    {
        var hotkey = Value as Hotkey? ?? default;
        _record.Content = _recording ? "请按键…" : hotkey.ToString();
        AutomationProperties.SetName(_record, $"按键：{hotkey}");
        _clear.Visibility = AllowClear && hotkey.Key != 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        if (e.Key == VirtualKey.Escape)
        {
            _ignoreRelease = true;
            SetRecording(false);
            return;
        }

        var isModifier = e.Key is VirtualKey.Control or VirtualKey.Menu or VirtualKey.Shift;
        if (AllowModifiers && isModifier) return; // Wait for the main key.
        if ((int)e.Key is <= 0 or > 254) return;
        _ignoreRelease = true;
        SetRecording(false);
        Value = AllowModifiers
            ? new Hotkey((int)e.Key, IsDown(VirtualKey.Control), IsDown(VirtualKey.Menu), IsDown(VirtualKey.Shift))
            : new Hotkey((int)e.Key);
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
