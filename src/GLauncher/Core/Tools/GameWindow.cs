using Windows.Win32;
using Windows.Win32.Foundation;

namespace GLauncher.Core.Tools;

internal static unsafe class GameWindow
{
    public static int ProcessOf(HWND window)
    {
        uint id = 0;
        _ = PInvoke.GetWindowThreadProcessId(window, &id);
        return (int)id;
    }

    /// <summary>The visible titled window of the game. Prefers the one in front.</summary>
    public static HWND Find(int processId)
    {
        var front = PInvoke.GetForegroundWindow();
        if (!front.IsNull && ProcessOf(front) == processId) return front;

        var found = HWND.Null;
        PInvoke.EnumWindows((window, _) =>
        {
            if (ProcessOf(window) != processId || !PInvoke.IsWindowVisible(window) ||
                PInvoke.GetWindowTextLength(window) == 0) return true;
            found = window;
            return false;
        }, 0);
        return found.IsNull ? throw new LauncherException("没有找到游戏窗口。") : found;
    }
}
