/*
Copyright (c) FufuLauncher Dev Team. All rights reserved.
Licensed under the MIT License.
*/

using System.Text.Json;
using System.Text.Json.Serialization;

namespace GLauncher.Core.Accounts;

public sealed record GameAccount
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Login { get; init; }
    public DateTime? LastUsed { get; init; }
}

public sealed class AccountStore(AppPaths paths, IAccountRegistry registry, Func<bool> isGameRunning)
{
    public const int MaxNameLength = 20;

    public IReadOnlyList<GameAccount> Load()
    {
        if (!File.Exists(paths.AccountsFile)) return [];
        try
        {
            var accounts = JsonSerializer.Deserialize(SharedFile.Read(paths.AccountsFile),
                AccountsJson.Default.ListGameAccount) ?? throw new JsonException("文件内容为空");
            if (accounts.Any(a => a is null || string.IsNullOrEmpty(a.Login) || string.IsNullOrWhiteSpace(a.Name)))
                throw new JsonException("账号内容不完整");
            return accounts;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new LauncherException($"无法读取账号文件 {paths.AccountsFile}\n{e.Message}", e);
        }
    }

    /// <summary>Whether switching would lose the login that the game uses now.</summary>
    public bool HasUnsavedLogin() => registry.Read() is { } login && Load().All(a => a.Login != login);

    public GameAccount SaveCurrent(string name)
    {
        var login = registry.Read()
                    ?? throw new LauncherException("没有找到游戏的登录信息，请先在游戏内登录一次。");
        var accounts = Load().ToList();
        if (accounts.Find(a => a.Login == login) is { } existing)
            throw new LauncherException($"当前账号已保存为“{existing.Name}”。");
        var account = new GameAccount
        {
            Id = Guid.NewGuid(), Name = CheckName(name), Login = login, LastUsed = DateTime.Now
        };
        accounts.Add(account);
        Save(accounts);
        return account;
    }

    public void Rename(Guid id, string name) => Change(id, a => a with { Name = CheckName(name) });

    public void Delete(Guid id)
    {
        var accounts = Load().ToList();
        if (accounts.RemoveAll(a => a.Id == id) != 1) throw new LauncherException("账号已不存在，请刷新列表。");
        Save(accounts);
    }

    public void SwitchTo(Guid id)
    {
        if (isGameRunning()) throw new LauncherException("游戏正在运行，请先关闭游戏再切换账号。");
        var account = Load().FirstOrDefault(a => a.Id == id) ?? throw new LauncherException("账号已不存在，请刷新列表。");
        registry.Write(account.Login);
        Change(id, a => a with { LastUsed = DateTime.Now });
    }

    private void Change(Guid id, Func<GameAccount, GameAccount> change)
    {
        var accounts = Load().ToList();
        var index = accounts.FindIndex(a => a.Id == id);
        if (index < 0) throw new LauncherException("账号已不存在，请刷新列表。");
        accounts[index] = change(accounts[index]);
        Save(accounts);
    }

    private static string CheckName(string name)
    {
        name = name.Trim();
        return name.Length is > 0 and <= MaxNameLength
            ? name
            : throw new LauncherException($"账号名称需要 1 到 {MaxNameLength} 个字符。");
    }

    private void Save(List<GameAccount> accounts) =>
        SharedFile.Write(paths.AccountsFile, JsonSerializer.Serialize(accounts, AccountsJson.Default.ListGameAccount));
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<GameAccount>))]
internal sealed partial class AccountsJson : JsonSerializerContext;
