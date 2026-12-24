using GLauncher.App;
using GLauncher.Core;
using GLauncher.Core.Launch;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GLauncher;

public static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is [SessionArguments.Command, var dataDir, var pipeName]) return GameSession.Run(dataDir, pipeName);
            if (args.Length != 0) throw new LauncherException($"无法识别的启动参数：{string.Join(' ', args)}");
            return RunApp();
        }
        catch (Exception e)
        {
            ReportFatal(e);
            return 1;
        }
    }

    private static int RunApp()
    {
        var paths = AppPaths.ForCurrentUser();
        WinRT.ComWrappersSupport.InitializeComWrappers();

        // One launcher per data folder; a second start brings the first one to the front.
        var instance = AppInstance.FindOrRegisterForKey(paths.DataDir.ToUpperInvariant());
        if (!instance.IsCurrent)
        {
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => instance.RedirectActivationToAsync(activation).AsTask()).Wait();
            return 0;
        }

        Log.Open(paths.LauncherLog);
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new LauncherApp(paths, instance);
        });
        return Environment.ExitCode;
    }

    public static void ReportFatal(Exception exception)
    {
        Log.Write($"严重错误：{exception}");
        PInvoke.MessageBox(HWND.Null, exception is LauncherException ? exception.Message : exception.ToString(),
            "GLauncher", MESSAGEBOX_STYLE.MB_ICONERROR);
    }
}
