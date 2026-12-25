# 开发说明

## 编译

需要 Windows 11 x64 和 .NET SDK 10.0.4xx（版本由 `global.json` 固定，因为新版 SDK 会增加警告，而警告会使编译失败）。

不打包的程序，用于开发和测试：

```powershell
dotnet build src\GLauncher -c Release -p:Platform=x64
```

输出在 `src\GLauncher\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64`。

未签名的安装包，输出在 `src\GLauncher\bin\msix\package`：

```powershell
dotnet build src\GLauncher -c Release -p:Platform=x64 -p:Msix=true
```

加上 `-p:PackageCertificateThumbprint=<指纹>` 会用当前用户的这张证书签名。证书主题必须与 `Package.appxmanifest` 中的 `Publisher` 一致。

## 测试

测试会加载真实的插件，因此 `GUnlocker` 和 `GLauncher` 两个文件夹必须放在一起，并先编译 GUnlocker：

```powershell
dotnet test tests\GLauncher.Tests -c Release -p:Platform=x64
```

这些测试用 `cmd.exe` 代替游戏，不需要游戏文件。

## 发布

1. 修改 `GLauncher.csproj` 的 `Version`（如 `1.1.0`）和 `Package.appxmanifest` 的 `Version`（如 `1.1.0.0`）。
2. 推送标签 `v1.1.0`。GitHub Actions 编译、测试并创建 Release；标签与版本不一致时会失败。

## 启动过程

1. 启动器检查设置和游戏文件；插件开启时，由 GUnlocker 核对游戏文件的版本和特征码。
2. 请求管理员权限，启动同一程序的辅助进程。
3. 辅助进程以挂起状态创建游戏，加载插件并等待其初始化完成，再启动工具。
4. 全部成功后才让游戏运行。

任何一步失败都会结束尚未运行的游戏并显示原因，不会改为不带插件启动。辅助进程一直运行到游戏退出，关闭启动器不影响它。
