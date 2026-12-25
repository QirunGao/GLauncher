using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GLauncher.Core;

/// <summary>An expected failure whose message is shown to the user as is.</summary>
public sealed class LauncherException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Describes the failure of the Windows function that was just called.</summary>
    public static LauncherException FromLastError(string action)
    {
        var error = new Win32Exception(Marshal.GetLastPInvokeError());
        return new LauncherException($"{action}：{error.Message}（{error.NativeErrorCode}）", error);
    }
}
