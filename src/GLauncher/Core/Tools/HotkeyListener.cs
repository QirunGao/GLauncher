/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using GLauncher.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace GLauncher.Core.Tools;

/// <summary>Reports hotkeys pressed while the game is in front, without taking them away from the game.</summary>
internal sealed unsafe class HotkeyListener : WindowThread
{
    private const uint KeyboardInput = 1; // RIM_TYPEKEYBOARD
    private const int KeyReleased = 1; // RI_KEY_BREAK
    private const int KeyExtended = 2; // RI_KEY_E0

    private readonly int _gameId;
    private readonly HashSet<Hotkey> _hotkeys;
    private readonly HashSet<int> _down = [];
    private readonly Action<Hotkey> _pressed;

    public HotkeyListener(int gameId, IEnumerable<Hotkey> hotkeys, Action<Hotkey> pressed)
    {
        _gameId = gameId;
        _hotkeys = [.. hotkeys];
        _pressed = pressed;
        Start("Hotkeys", new WindowOptions { Parent = new HWND((void*)-3) }); // HWND_MESSAGE
    }

    protected override void OnCreated() => Register(RAWINPUTDEVICE_FLAGS.RIDEV_INPUTSINK, Window);

    protected override void OnClosing() => Register(RAWINPUTDEVICE_FLAGS.RIDEV_REMOVE, HWND.Null);

    private static void Register(RAWINPUTDEVICE_FLAGS flags, HWND target)
    {
        var keyboard = new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 6, dwFlags = flags, hwndTarget = target };
        if (!PInvoke.RegisterRawInputDevices(&keyboard, 1, (uint)sizeof(RAWINPUTDEVICE)))
            throw LauncherException.FromLastError("注册快捷键输入失败");
    }

    protected override LRESULT? OnMessage(uint message, WPARAM wParam, LPARAM lParam)
    {
        if (message != PInvoke.WM_INPUT) return null;
        RAWINPUT input;
        var size = (uint)sizeof(RAWINPUT);
        var read = PInvoke.GetRawInputData(new HRAWINPUT((void*)lParam.Value), RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT,
            &input, &size, (uint)sizeof(RAWINPUTHEADER));
        if (read == uint.MaxValue) Log.Write("读取键盘输入失败");
        else if (input.header.dwType == KeyboardInput) OnKey(input.data.keyboard);
        return null; // Windows requires the default handling to release the input data.
    }

    private void OnKey(RAWKEYBOARD keyboard)
    {
        var key = SideOf(keyboard.VKey, keyboard.MakeCode, (keyboard.Flags & KeyExtended) != 0);
        if (key == 0) return;
        if ((keyboard.Flags & KeyReleased) != 0)
        {
            _down.Remove(key);
            return;
        }
        if (!_down.Add(key)) return; // Key repeat.

        if (GameWindow.ProcessOf(PInvoke.GetForegroundWindow()) != _gameId) return;
        if (Match(key, _hotkeys, IsDown(VIRTUAL_KEY.VK_CONTROL), IsDown(VIRTUAL_KEY.VK_MENU),
                IsDown(VIRTUAL_KEY.VK_SHIFT)) is { } hotkey)
            _pressed(hotkey);
    }

    private static bool IsDown(VIRTUAL_KEY key) => (PInvoke.GetAsyncKeyState((int)key) & 0x8000) != 0;

    /// <summary>Finds the hotkey for a pressed key. Hotkeys without modifiers also work while a modifier is held,
    /// because players hold Shift to sprint, unless a more specific hotkey matches.</summary>
    internal static Hotkey? Match(int key, IReadOnlySet<Hotkey> hotkeys, bool ctrl, bool alt, bool shift)
    {
        var generic = key switch { 0xA0 or 0xA1 => 0x10, 0xA2 or 0xA3 => 0x11, 0xA4 or 0xA5 => 0x12, _ => key };
        foreach (var candidate in new[]
                 {
                     new Hotkey(key, ctrl, alt, shift), new Hotkey(key), new Hotkey(generic)
                 })
        {
            if (hotkeys.Contains(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>Raw input reports Shift, Ctrl and Alt without their side.</summary>
    internal static int SideOf(int key, int scanCode, bool extended) => key switch
    {
        0 or 0xFF => 0,
        0x10 => scanCode == 0x36 ? 0xA1 : 0xA0,
        0x11 => extended ? 0xA3 : 0xA2,
        0x12 => extended ? 0xA5 : 0xA4,
        _ => key
    };
}
