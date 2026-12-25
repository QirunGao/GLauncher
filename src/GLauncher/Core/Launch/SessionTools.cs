/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Collections.Concurrent;
using System.Globalization;
using GLauncher.Core.Plugin;
using GLauncher.Core.Settings;
using GLauncher.Core.Tools;

namespace GLauncher.Core.Launch;

/// <summary>Overlay, frame rate hotkeys and screenshots of one running game.</summary>
internal sealed class SessionTools : IDisposable
{
    private readonly int _gameId;
    private readonly PluginConfig _plugin;
    private readonly Action<SessionMessageKind, string> _report;
    private readonly BlockingCollection<Action> _actions = new(32);
    private readonly Thread _worker;

    private FpsOverlay? _overlay;
    private HotkeyListener? _hotkeys;
    private QuickFpsSettings? _quickFps;
    private ScreenshotSettings? _screenshot;

    public SessionTools(int gameId, PluginConfig plugin, Action<SessionMessageKind, string> report)
    {
        _gameId = gameId;
        _plugin = plugin;
        _report = report;
        _worker = new Thread(RunActions) { IsBackground = true, Name = "Tools" };
        _worker.Start();
    }

    /// <summary>Starts and stops tools to match the settings. Throws when a tool cannot start. The frame rate hotkeys
    /// may only be enabled if GUnlocker is loaded in the game.</summary>
    public void Apply(AppSettings settings)
    {
        if (_quickFps != settings.QuickFps || _screenshot != settings.Screenshot)
        {
            _hotkeys?.Dispose();
            _hotkeys = null;
            _quickFps = null;
            _screenshot = null;
            var actions = CreateActions(settings);
            if (actions.Count != 0) _hotkeys = new HotkeyListener(_gameId, actions.Keys, key => Enqueue(actions[key]));
            _quickFps = settings.QuickFps;
            _screenshot = settings.Screenshot;
        }

        if (settings.FpsOverlayEnabled)
        {
            _overlay ??= new FpsOverlay(_gameId, message => _report(SessionMessageKind.Error, message));
        }
        else
        {
            _overlay?.Dispose();
            _overlay = null;
        }
    }

    private Dictionary<Hotkey, Action> CreateActions(AppSettings settings)
    {
        var actions = new Dictionary<Hotkey, Action>();
        if (settings.Screenshot.Enabled)
        {
            var folder = settings.Screenshot.Folder;
            actions[settings.Screenshot.Hotkey] = () => TakeScreenshot(folder);
        }

        var quickFps = settings.QuickFps;
        if (!quickFps.Enabled) return actions;
        if (quickFps.PresetsEnabled)
        {
            foreach (var preset in quickFps.Presets.Where(p => p.Key != 0))
                actions[new Hotkey(preset.Key)] = () => SetFps(_ => preset.Fps);
        }
        if (quickFps.AdjustEnabled)
        {
            actions[new Hotkey(quickFps.IncreaseKey)] = () => SetFps(fps => quickFps.Adjust(fps, true));
            actions[new Hotkey(quickFps.DecreaseKey)] = () => SetFps(fps => quickFps.Adjust(fps, false));
        }
        return actions;
    }

    private void Enqueue(Action action)
    {
        if (!_actions.TryAdd(action)) _report(SessionMessageKind.Error, "快捷键操作过于频繁，本次按键未处理。");
    }

    private void RunActions()
    {
        foreach (var action in _actions.GetConsumingEnumerable())
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                _report(SessionMessageKind.Error, e is LauncherException ? e.Message : e.ToString());
            }
        }
    }

    private void SetFps(Func<int, int> change)
    {
        LaunchRules.RequireFpsUnlock(_plugin.Load());
        var fps = _plugin.Change("TargetFps", current =>
            change(int.Parse(current, CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture));
        _report(SessionMessageKind.Info, $"目标帧率：{fps}");
    }

    private void TakeScreenshot(string folder)
    {
        try
        {
            var path = Path.Combine(folder, $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            WindowCapture.SaveAsync(GameWindow.Find(_gameId), path).GetAwaiter().GetResult();
            _report(SessionMessageKind.Info, $"截图已保存：{Path.GetFileName(path)}");
        }
        catch (Exception e)
        {
            Log.Write(e.ToString());
            throw new LauncherException($"截图失败：{e.Message}", e);
        }
    }

    public void Dispose()
    {
        _hotkeys?.Dispose();
        _overlay?.Dispose();
        _actions.CompleteAdding();
        // A screenshot still in progress ends within its own timeout.
        _worker.Join(TimeSpan.FromSeconds(5));
    }
}
