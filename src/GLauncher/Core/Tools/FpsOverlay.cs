/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Diagnostics;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;
using FILETIME = System.Runtime.InteropServices.ComTypes.FILETIME;

namespace GLauncher.Core.Tools;

/// <summary>Draws frame rate, CPU and GPU usage in the top left corner of the primary screen.</summary>
internal sealed unsafe class FpsOverlay : WindowThread
{
    private const string SessionName = "GLauncher.Fps";
    private const string Broken = "错误";
    private const int TimerId = 1;
    private const int PresentStart = 42;
    private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly COLORREF Background = new(0);
    private static readonly COLORREF Foreground = new(0x00FF00);

    private readonly int _gameId;
    private readonly Action<string> _reportError;
    private readonly TraceEventSession _trace;
    private readonly Thread _traceThread;
    private readonly Thread _statsThread;
    private readonly ManualResetEvent _stop = new(false);
    private readonly int _dpi = (int)PInvoke.GetDpiForSystem();

    private long _lastTick = Stopwatch.GetTimestamp();
    private int _frames;
    private volatile bool _traceFailed;
    private volatile string _fps = "--";
    private volatile string _cpu = "--";
    private volatile string _gpu = "--";
    private HBRUSH _brush;
    private HFONT _font;

    public FpsOverlay(int gameId, Action<string> reportError)
    {
        _gameId = gameId;
        _reportError = reportError;
        // Tracing would fail later with a less helpful error.
        if (!Environment.IsPrivilegedProcess) throw new LauncherException("FPS 覆盖层需要管理员权限。");
        // The fixed name replaces a session left over from a crash.
        _trace = new TraceEventSession(SessionName) { StopOnDispose = true };
        _traceThread = new Thread(Trace) { IsBackground = true, Name = "FpsTrace" };
        _statsThread = new Thread(CollectStats) { IsBackground = true, Name = "FpsStats" };
        try
        {
            _trace.EnableProvider(DxgiProvider);
            _trace.Source.Dynamic.All += OnEvent;
            Start("Overlay", new WindowOptions(
                WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_TOPMOST |
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                WINDOW_STYLE.WS_POPUP, Scale(20), Scale(20), Scale(260), Scale(100), HWND.Null));
        }
        catch
        {
            _trace.Dispose();
            throw;
        }
        _traceThread.Start();
        _statsThread.Start();
    }

    private int Scale(int value) => value * _dpi / 96;

    private void OnEvent(TraceEvent data)
    {
        if (data.ProcessID == _gameId && (int)data.ID == PresentStart) Interlocked.Increment(ref _frames);
    }

    private void Trace()
    {
        var reason = "系统结束了事件跟踪";
        try
        {
            _trace.Source.Process();
        }
        catch (Exception e)
        {
            reason = e.Message;
        }
        if (_stop.WaitOne(0)) return;
        _traceFailed = true;
        _reportError($"FPS 统计已停止：{reason}");
    }

    protected override void OnCreated()
    {
        _brush = PInvoke.CreateSolidBrush(Background);
        var font = new LOGFONTW
        {
            lfHeight = Scale(24),
            lfWeight = 700,
            lfCharSet = FONT_CHARSET.DEFAULT_CHARSET,
            lfQuality = FONT_QUALITY.NONANTIALIASED_QUALITY,
            lfFaceName = "Consolas"
        };
        _font = PInvoke.CreateFontIndirect(&font);
        if (_brush.IsNull || _font.IsNull) throw new LauncherException("无法创建 FPS 覆盖层的绘图资源。");
        if (!PInvoke.SetLayeredWindowAttributes(Window, Background, 0, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_COLORKEY))
            throw LauncherException.FromLastError("无法设置 FPS 覆盖层透明");
        if (PInvoke.SetTimer(Window, TimerId, 1000, null) == 0)
            throw LauncherException.FromLastError("无法创建 FPS 覆盖层计时器");
        PInvoke.ShowWindow(Window, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
    }

    protected override void OnClosing()
    {
        PInvoke.KillTimer(Window, TimerId);
        PInvoke.DeleteObject(_font);
        PInvoke.DeleteObject(_brush);
    }

    protected override LRESULT? OnMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_TIMER:
                var now = Stopwatch.GetTimestamp();
                var frames = Interlocked.Exchange(ref _frames, 0);
                _fps = _traceFailed
                    ? Broken
                    : $"{frames / Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds:0}";
                _lastTick = now;
                // Stay above a game window that became topmost later.
                PInvoke.SetWindowPos(Window, new HWND((void*)-1), 0, 0, 0, 0,
                    SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE |
                    SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
                PInvoke.InvalidateRect(Window, null, false);
                return new LRESULT(0);
            case PInvoke.WM_PAINT:
                Paint();
                return new LRESULT(0);
            default:
                return null;
        }
    }

    private void Paint()
    {
        PAINTSTRUCT paint;
        var context = PInvoke.BeginPaint(Window, &paint);
        var area = new RECT(0, 0, Scale(260), Scale(100));
        _ = PInvoke.FillRect(context, &area, _brush);
        var previous = PInvoke.SelectObject(context, _font);
        _ = PInvoke.SetBkMode(context, BACKGROUND_MODE.TRANSPARENT);
        _ = PInvoke.SetTextColor(context, Foreground);
        var text = $"FPS: {_fps}\nCPU: {_cpu}\nGPU: {_gpu}";
        fixed (char* pointer = text)
            _ = PInvoke.DrawText(context, pointer, text.Length, &area, DRAW_TEXT_FORMAT.DT_NOCLIP);
        PInvoke.SelectObject(context, previous);
        PInvoke.EndPaint(Window, &paint);
    }

    private void CollectStats()
    {
        try
        {
            using var gpu = new GpuUsage(_gameId);
            var (idle, total) = CpuTimes();
            while (!_stop.WaitOne(1000))
            {
                var (nextIdle, nextTotal) = CpuTimes();
                if (nextTotal > total)
                    _cpu = $"{100.0 * (nextTotal - total - (nextIdle - idle)) / (nextTotal - total):0.0}%";
                (idle, total) = (nextIdle, nextTotal);
                _gpu = $"{gpu.Read():0.0}%";
            }
        }
        catch (Exception e)
        {
            _cpu = _gpu = Broken;
            _reportError($"CPU/GPU 占用统计已停止：{e.Message}");
        }
    }

    private static (ulong Idle, ulong Total) CpuTimes()
    {
        FILETIME idle, kernel, user;
        if (!PInvoke.GetSystemTimes(&idle, &kernel, &user))
            throw LauncherException.FromLastError("无法读取 CPU 占用");
        return (Ticks(idle), Ticks(kernel) + Ticks(user)); // Kernel time includes idle time.
    }

    private static ulong Ticks(FILETIME time) => ((ulong)(uint)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;

    public override void Dispose()
    {
        _stop.Set();
        base.Dispose();
        _trace.Dispose();
        _traceThread.Join(TimeSpan.FromSeconds(5));
        _statsThread.Join(TimeSpan.FromSeconds(5));
    }

    /// <summary>3D engine usage of one process.</summary>
    private sealed class GpuUsage(int processId) : IDisposable
    {
        private readonly PerformanceCounterCategory _category = new("GPU Engine");
        private readonly Dictionary<string, PerformanceCounter> _counters = [];

        public float Read()
        {
            var instances = _category.GetInstanceNames()
                .Where(n => n.Contains($"pid_{processId}_") && n.EndsWith("engtype_3D", StringComparison.Ordinal)).ToHashSet();
            foreach (var gone in _counters.Keys.Where(k => !instances.Contains(k)).ToList()) Remove(gone);

            var total = 0f;
            foreach (var instance in instances)
            {
                try
                {
                    if (!_counters.TryGetValue(instance, out var counter))
                    {
                        counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instance, true);
                        _counters[instance] = counter;
                    }
                    total += counter.NextValue();
                }
                catch (InvalidOperationException)
                {
                    Remove(instance); // The engine went away between listing and reading.
                }
            }
            return total;
        }

        private void Remove(string instance)
        {
            if (_counters.Remove(instance, out var counter)) counter.Dispose();
        }

        public void Dispose()
        {
            foreach (var counter in _counters.Values) counter.Dispose();
        }
    }
}
