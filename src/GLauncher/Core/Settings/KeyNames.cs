using Windows.System;

namespace GLauncher.Core.Settings;

public static class KeyNames
{
    public static string Get(int key) => key switch
    {
        0 => "未设置",
        >= 0x30 and <= 0x39 => ((char)key).ToString(),
        >= 0x60 and <= 0x69 => $"小键盘 {key - 0x60}",
        0x01 => "鼠标左键",
        0x02 => "鼠标右键",
        0x04 => "鼠标中键",
        0x05 => "鼠标侧键 1",
        0x06 => "鼠标侧键 2",
        0x08 => "Backspace",
        0x0D => "Enter",
        0x10 => "Shift",
        0x11 => "Ctrl",
        0x12 => "Alt",
        0x14 => "Caps Lock",
        0x1B => "Esc",
        0x20 => "空格",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x25 => "←",
        0x26 => "↑",
        0x27 => "→",
        0x28 => "↓",
        0x6A => "小键盘 *",
        0x6B => "小键盘 +",
        0x6D => "小键盘 -",
        0x6E => "小键盘 .",
        0x6F => "小键盘 /",
        0xA0 => "左 Shift",
        0xA1 => "右 Shift",
        0xA2 => "左 Ctrl",
        0xA3 => "右 Ctrl",
        0xA4 => "左 Alt",
        0xA5 => "右 Alt",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => Enum.GetName((VirtualKey)key) ?? $"按键 {key}"
    };
}
