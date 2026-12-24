/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Diagnostics;

namespace GLauncher.Core.Game;

/// <summary>The game executable selected by the user.</summary>
public sealed record GameInstallation(string ExePath)
{
    private const string ExeName = "GenshinImpact.exe";

    public string Directory => Path.GetDirectoryName(ExePath)!;
    public string ScreenshotFolder => Path.Combine(Directory, "ScreenShot");

    public static GameInstallation Open(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) throw new LauncherException("还没有选择游戏程序，请先在设置中选择。");
        if (!Path.GetFileName(exePath).Equals(ExeName, StringComparison.OrdinalIgnoreCase))
            throw new LauncherException($"请选择 {ExeName}：\n{exePath}");
        if (!Path.IsPathFullyQualified(exePath) || !File.Exists(exePath))
            throw new LauncherException($"找不到游戏程序：\n{exePath}");
        return new GameInstallation(Path.GetFullPath(exePath));
    }

    /// <summary>Whether a game process exists.</summary>
    public static bool IsRunning()
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName));
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }
}
