using System.Diagnostics;
using GLauncher.Core;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace GLauncher.App;

/// <summary>Dialogs and error reporting of one window. Must be created on the UI thread.</summary>
public sealed class UserInterface
{
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly SemaphoreSlim _dialogGate = new(1, 1);
    private Window? _window;

    public void Attach(Window window) => _window = window;

    public void Post(Action action) => _dispatcher.TryEnqueue(() => action());

    /// <summary>Runs an action and shows its error, if any. Returns whether it succeeded.</summary>
    public bool Try(string failure, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            Report(failure, e);
            return false;
        }
    }

    public async Task<bool> TryAsync(string failure, Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception e)
        {
            Report(failure, e);
            return false;
        }
    }

    private void Report(string failure, Exception exception)
    {
        Log.Write($"{failure}：{exception}");
        _ = ShowAsync(failure, Describe(exception), null, "关闭");
    }

    public static string Describe(Exception exception) =>
        exception is LauncherException ? exception.Message : $"{exception.GetType().Name}：{exception.Message}";

    public async Task<bool> ConfirmAsync(string title, string text, string confirm) =>
        await ShowAsync(title, text, confirm, "取消") == ContentDialogResult.Primary;

    /// <summary>Returns null when the user cancels.</summary>
    public async Task<string?> AskAsync(string title, string text, int maxLength)
    {
        var box = new TextBox { Text = text, MaxLength = maxLength };
        box.Loaded += (_, _) =>
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        };
        return await ShowAsync(title, box, "确定", "取消") == ContentDialogResult.Primary ? box.Text : null;
    }

    private async Task<ContentDialogResult> ShowAsync(string title, object content, string? primary, string close)
    {
        // WinUI allows only one dialog at a time.
        await _dialogGate.WaitAsync();
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = _window!.Content.XamlRoot,
                Title = title,
                Content = content is string text
                    ? new ScrollViewer
                    {
                        Content = new TextBlock
                        {
                            Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true
                        }
                    }
                    : content,
                CloseButtonText = close,
                // Confirmations ask before something is lost, so Enter cancels them.
                DefaultButton = content is string ? ContentDialogButton.Close : ContentDialogButton.Primary
            };
            if (primary != null) dialog.PrimaryButtonText = primary;
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogGate.Release();
        }
    }

    private WindowId WindowId => _window!.AppWindow.Id;

    public async Task<string?> PickExeAsync()
    {
        var picker = new FileOpenPicker(WindowId) { CommitButtonText = "选择" };
        picker.FileTypeFilter.Add(".exe");
        return (await picker.PickSingleFileAsync())?.Path;
    }

    public async Task<string?> PickFolderAsync() =>
        (await new FolderPicker(WindowId) { CommitButtonText = "选择" }.PickSingleFolderAsync())?.Path;

    public void OpenFolder(string folder) => Try("无法打开文件夹", () =>
    {
        if (!Directory.Exists(folder)) throw new LauncherException($"文件夹还不存在：\n{folder}");
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
    });
}
