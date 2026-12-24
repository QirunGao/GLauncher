# GLauncher

纯本地的原神启动器，不访问网络。只支持国际服（GenshinImpact.exe）。

功能：启动游戏、加载 GUnlocker 插件并修改其参数、多账号切换、FPS 覆盖层、快捷调帧、截图与画廊。

## 编译

需要 Windows 11 x64、.NET 10 SDK、Visual Studio 2022（C++ 桌面开发）。`GUnlocker` 和 `GLauncher` 两个文件夹必须放在一起，先编译 GUnlocker：

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\amd64\MSBuild.exe" ..\GUnlocker\GUnlocker.sln /p:Configuration=Release /p:Platform=x64
```

```powershell
dotnet build src\GLauncher -c Release -p:Platform=x64
```

输出在 `src\GLauncher\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64`，整个文件夹可以直接复制使用。

测试：

```powershell
dotnet test tests\GLauncher.Tests -c Release -p:Platform=x64
```

部分测试需要真实的游戏程序文件（只读取，不运行），默认位置是上级目录的 `GenshinImpact.exe`，可用环境变量 `GLAUNCHER_TEST_GAME` 指定。

## 启动过程

1. 启动器检查设置和游戏文件；插件开启时，由 GUnlocker 核对游戏文件的版本和特征码。
2. 请求管理员权限，启动同一程序的辅助进程。
3. 辅助进程以挂起状态创建游戏，加载插件并等待其初始化完成，再启动工具。
4. 全部成功后才让游戏运行。

任何一步失败都会结束尚未运行的游戏并显示原因，不会改为不带插件启动。辅助进程一直运行到游戏退出，关闭启动器不影响它。

## 数据

保存在 `%LOCALAPPDATA%\GLauncher`，可用环境变量 `GLAUNCHER_DATA_DIR` 更改：

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 启动器设置 |
| `GUnlocker.ini` | 插件参数 |
| `accounts.json` | 账号登录信息，可用于登录账号，请勿分享 |
| `Logs` | 启动器、辅助进程和插件的日志 |

文件损坏时会报错，不会自动重置。

## 许可证

MIT，见 [LICENSE](LICENSE)。部分代码来自 FufuLauncher，保留其版权声明。GUnlocker 是单独的项目，使用 AGPL-3.0；分发包含它的程序时须同时提供其源代码。
