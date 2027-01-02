using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GLauncher.App.Controls;

/// <summary>A card with an icon, a title and a hint. Its content is the control at the right.</summary>
public sealed partial class SettingCard : ContentControl
{
    public static readonly DependencyProperty GlyphProperty = Register(nameof(Glyph), typeof(string), "");
    public static readonly DependencyProperty HeaderProperty = Register(nameof(Header), typeof(string), "");
    public static readonly DependencyProperty HintProperty = Register(nameof(Hint), typeof(string), "");
    public static readonly DependencyProperty DetailsProperty = Register(nameof(Details), typeof(object), null);
    public static readonly DependencyProperty ShowDetailsProperty = Register(nameof(ShowDetails), typeof(bool), false);

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Header
    {
        get => (string)GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    /// <summary>More settings below the title, visible while <see cref="ShowDetails"/> is set.</summary>
    public object? Details
    {
        get => GetValue(DetailsProperty);
        set => SetValue(DetailsProperty, value);
    }

    public bool ShowDetails
    {
        get => (bool)GetValue(ShowDetailsProperty);
        set => SetValue(ShowDetailsProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        Update();
    }

    private void Update()
    {
        if (GetTemplateChild("HintText") is UIElement hint)
            hint.Visibility = Hint.Length != 0 ? Visibility.Visible : Visibility.Collapsed;
        if (GetTemplateChild("DetailsArea") is UIElement details)
            details.Visibility = ShowDetails ? Visibility.Visible : Visibility.Collapsed;
    }

    private static DependencyProperty Register(string name, Type type, object? value) => DependencyProperty.Register(
        name, type, typeof(SettingCard), new PropertyMetadata(value, (card, _) => ((SettingCard)card).Update()));
}
