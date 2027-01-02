<img src="src/GLauncher/Assets/Icon.svg" width="96" alt="">

# GLauncher

纯本地的原神启动器，不访问网络。只支持国际服（`GenshinImpact.exe`）。

- 启动游戏，可设置启动参数
- 加载 [GUnlocker](https://github.com/QirunGao/GUnlocker) 插件并修改其参数
- FPS 覆盖层、快捷调帧、截图与画廊

> [!WARNING]
> 插件会修改运行中的游戏，可能违反游戏的服务条款并导致账号被封禁，风险自负。

## 安装

需要 Windows 11 x64 和 [.NET 10 运行时](https://dotnet.microsoft.com/download/dotnet/10.0)（x64）。在 [Releases](https://github.com/QirunGao/GLauncher/releases) 下载 `GLauncher-<版本>-unsigned.msix`。

**安装包没有签名，必须先自己签名才能安装。**

### 签名并安装

以**管理员身份**打开 PowerShell，进入下载文件夹，把第一行的文件名改成实际的名称，然后依次运行：

```powershell
$file = Convert-Path .\GLauncher-v1.1.0-unsigned.msix
```

创建一张只属于你自己的证书。名称必须与下面完全相同，否则无法安装：

```powershell
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=GQR Code Signing' -CertStoreLocation Cert:\CurrentUser\My
```

下载微软的签名工具 SignTool（约 22 MB，不需要安装，签完可以删除）：

```powershell
Invoke-WebRequest https://www.nuget.org/api/v2/package/Microsoft.Windows.SDK.BuildTools/10.0.26100.9457 -OutFile signtool.zip
```

```powershell
Expand-Archive signtool.zip signtool
```

签名：

```powershell
& (Convert-Path .\signtool\bin\*\x64\signtool.exe) sign /fd SHA256 /sha1 $cert.Thumbprint $file
```

让这台电脑信任这张证书：

```powershell
Export-Certificate $cert -FilePath "$env:TEMP\GLauncher.cer" | Import-Certificate -CertStoreLocation Cert:\LocalMachine\TrustedPeople
```

安装：

```powershell
Add-AppxPackage $file
```

信任证书后，用它签名的其他安装包也能在这台电脑上安装，所以不要把证书的私钥交给别人。不打算再签名时，可以删除私钥，已安装的程序不受影响：

```powershell
Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
```

更新时同样先给新版本签名，再安装，设置会保留。

## 使用

1. 在主页点击“选择游戏”，选择 `GenshinImpact.exe`。之后可以在设置页更改。
2. 如需插件，从 [GUnlocker Releases](https://github.com/QirunGao/GUnlocker/releases) 下载并解压，在插件页点击“导入”，选择 `GUnlocker.dll`，再打开右上角的开关。
3. 在主页启动游戏，并允许管理员权限。

插件文件变化后，需要在插件页重新确认才会加载。插件不支持当前的游戏版本时不会启动游戏；可以等待插件更新，或在主页关闭插件。

截图和游戏内拍摄的照片在主页的“打开画廊”中查看。截图快捷键在工具页开启。

## 数据

保存在 `%LOCALAPPDATA%\Packages\GLauncher_<发布者 ID>\LocalState`，**卸载时会一起删除**。在设置页可以打开这个文件夹，也可以用环境变量 `GLAUNCHER_DATA_DIR` 更改位置，更改后的数据不会随卸载删除。

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 启动器设置 |
| `GUnlocker.ini` | 插件参数 |
| `Plugin` | 插件文件 |
| `Logs` | 启动器、辅助进程和插件的日志 |

文件损坏时会报错，不会自动重置。

## 其他

编译和开发见 [DEVELOPMENT.md](DEVELOPMENT.md)。

许可证为 MIT，见 [LICENSE](LICENSE)。部分代码来自 FufuLauncher，保留其版权声明。GUnlocker 是单独的项目，使用 AGPL-3.0；分发包含它的程序时须同时提供其源代码。
