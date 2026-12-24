using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace GLauncher.Core.Tools;

internal readonly record struct WindowOptions(WINDOW_EX_STYLE ExStyle, WINDOW_STYLE Style, int X, int Y, int Width,
    int Height, HWND Parent);

/// <summary>A Win32 window with its own thread and message loop.</summary>
internal abstract unsafe class WindowThread : IDisposable
{
    private readonly ManualResetEventSlim _ready = new();
    private readonly WNDPROC _procedure;
    private Thread? _thread;
    private Exception? _failure;

    protected WindowThread() => _procedure = Procedure;

    protected HWND Window { get; private set; }

    /// <summary>Runs on the window thread after creation. An exception makes the start fail.</summary>
    protected abstract void OnCreated();

    /// <summary>Returns null to use the default handling.</summary>
    protected abstract LRESULT? OnMessage(uint message, WPARAM wParam, LPARAM lParam);

    protected virtual void OnClosing()
    {
    }

    /// <summary>Returns once the window works, or throws.</summary>
    protected void Start(string name, WindowOptions options)
    {
        _thread = new Thread(() => Run(name, options)) { IsBackground = true, Name = name };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _ready.Wait();
        if (_failure == null) return;
        _thread.Join();
        ExceptionDispatchInfo.Throw(_failure);
    }

    private void Run(string name, WindowOptions options)
    {
        var className = $"GLauncher.{name}.{Guid.NewGuid():N}";
        var instance = new HINSTANCE((void*)NativeLibrary.GetMainProgramHandle());
        ushort atom = 0;
        try
        {
            fixed (char* classNamePointer = className, namePointer = name)
            {
                var windowClass = new WNDCLASSEXW
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                    lpfnWndProc = _procedure,
                    hInstance = instance,
                    lpszClassName = classNamePointer
                };
                atom = PInvoke.RegisterClassEx(in windowClass);
                if (atom == 0) throw LastError("注册窗口类失败");
                Window = PInvoke.CreateWindowEx(options.ExStyle, classNamePointer, namePointer, options.Style,
                    options.X, options.Y, options.Width, options.Height, options.Parent, HMENU.Null, instance, null);
                if (Window.IsNull) throw LastError("创建窗口失败");
            }
            OnCreated();
            _ready.Set();
            MSG message;
            while (PInvoke.GetMessage(&message, HWND.Null, 0, 0).Value > 0)
            {
                PInvoke.TranslateMessage(&message);
                PInvoke.DispatchMessage(&message);
            }
        }
        catch (Exception e)
        {
            if (_ready.IsSet) Log.Write($"窗口线程 {name} 异常：{e}");
            else _failure = e;
            if (!Window.IsNull) PInvoke.DestroyWindow(Window);
        }
        finally
        {
            if (atom != 0)
            {
                fixed (char* classNamePointer = className) PInvoke.UnregisterClass(classNamePointer, instance);
            }
            _ready.Set();
        }
    }

    private LRESULT Procedure(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_CLOSE:
                OnClosing();
                PInvoke.DestroyWindow(window);
                return new LRESULT(0);
            case PInvoke.WM_DESTROY:
                PInvoke.PostQuitMessage(0);
                return new LRESULT(0);
            default:
                return OnMessage(message, wParam, lParam) ?? PInvoke.DefWindowProc(window, message, wParam, lParam);
        }
    }

    protected static LauncherException LastError(string action)
    {
        var error = new Win32Exception(Marshal.GetLastPInvokeError());
        return new LauncherException($"{action}：{error.Message}（{error.NativeErrorCode}）", error);
    }

    public virtual void Dispose()
    {
        if (_thread is not { IsAlive: true }) return;
        PInvoke.PostMessage(Window, PInvoke.WM_CLOSE, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(5));
    }
}
