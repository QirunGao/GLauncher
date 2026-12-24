/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Text;
using Microsoft.Win32;

namespace GLauncher.Core.Accounts;

/// <summary>The login data that the game keeps in the registry of the current user.</summary>
public interface IAccountRegistry
{
    string? Read();
    void Write(string login);
}

public sealed class AccountRegistry : IAccountRegistry
{
    private const string KeyPath = @"Software\miHoYo\Genshin Impact";
    private const string ValueName = "MIHOYOSDK_ADL_PROD_OVERSEA_h1158948810";

    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return Decode(key?.GetValue(ValueName) as byte[]);
    }

    public void Write(string login)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(ValueName, Encoding.UTF8.GetBytes(login + '\0'), RegistryValueKind.Binary);
        if (Decode(key.GetValue(ValueName) as byte[]) != login) throw new LauncherException("登录信息写入注册表后校验失败。");
    }

    internal static string? Decode(byte[]? data)
    {
        if (data is not { Length: > 0 } || data[0] == 0) return null;
        var end = Array.IndexOf(data, (byte)0);
        return Encoding.UTF8.GetString(data, 0, end < 0 ? data.Length : end);
    }
}
