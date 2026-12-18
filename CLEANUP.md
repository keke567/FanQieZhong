# FanQieZhong 本机环境与清理清单

> 记录时间：2026-12-18
> 用途：记录为本项目在本机新增/修改的全部内容，便于最后一次性清理。
> 状态：环境已配置完成，项目已成功构建（0 错误 / 7 个可空性警告）并启动验证通过。
> 更新：项目目标框架已由 `net10.0-windows` 调整为 `net9.0-windows`，可直接使用本机已有的 .NET 9 SDK / Visual Studio 2022 构建运行；下方记录的 `.dotnet10` 等安装项不再为运行项目所必需，但仍保留在本机，清理步骤不变。

## 一、本次新增的系统环境（需清理）

| 项目 | 路径 / 内容 | 大小 | 说明 |
| --- | --- | --- | --- |
| .NET 10 SDK | `C:\Users\binga\.dotnet10` | 789 MB | 用户级安装（无管理员权限），包含 SDK `10.0.405`、运行时 `10.0.16`（Microsoft.NETCore.App / Microsoft.AspNetCore.App / Microsoft.WindowsDesktop.App） |
| 用户环境变量 PATH | 在用户 PATH 最前面新增 `C:\Users\binga\.dotnet10` | - | 原用户 PATH 为：`C:\Program Files\nodejs;C:\Users\binga\AppData\Local\Microsoft\WindowsApps;D:\Microsoft VS Code\bin;C:\Users\binga\AppData\Local\Python\bin;C:\Users\binga\AppData\Roaming\npm;C:\Users\binga\.dotnet\tools;D:\Microsoft VS Code\bin\copilot-shim` |
| HTTPS 开发证书 | 证书存储 `CurrentUser\My`，`CN=localhost`，指纹 `1383EE69FE7041584B9B12D48C4F4B9EFBAD1237` | - | 首次运行 `dotnet` 时自动创建，有效期 2026-12-18 ~ 2027-12-18 |
| 首次运行标记文件 | `C:\Users\binga\.dotnet` 下新增：`10.0.405.aspNetCertificateSentinel`、`10.0.405.dotnetFirstUseSentinel`、`10.0.405.toolpath.sentinel`、`10.0.405_IsDockerContainer.dotnetUserLevelCache`、`10.0.405_MachineId.dotnetUserLevelCache`、`.workloadAdvertisingManifestSentinel10.0.400` | 极小 | 仅删除带 `10.0.405` / `10.0.400` 的这几个，**不要删原有 `9.0.317` 的标记文件** |
| 应用本地数据 | `C:\Users\binga\AppData\Local\FanQieZhong`（`settings.json`、`tasks.json`、`stats.json` 等） | 极小 | 应用运行后生成的设置/任务/统计持久化数据（各版本共用） |
| 版本安装目录 | `C:\Users\binga\AppData\Local\Programs\FanQieZhong\V2.0`（18 MB）、`V3.0`（19 MB）、`V4.0`（19 MB） | 约 56 MB | 由 `dotnet publish -c Release` 生成，双击各自目录中的 `FanQieZhong.exe` 运行 |
| 桌面快捷方式 | `C:\Users\binga\Desktop\番茄钟 V2.0.lnk`、`番茄钟 V3.0.lnk`、`番茄钟 V4.0.lnk` | 极小 | 分别指向对应版本安装目录中的 `FanQieZhong.exe` |

## 二、本次新增的 NuGet 缓存（需清理）

还原依赖时下载到 `C:\Users\binga\.nuget\packages`（原有 25 个包 / 112 MB，清理前 183 MB）：

| 包目录 | 大小 |
| --- | --- |
| `C:\Users\binga\.nuget\packages\materialdesignthemes` | 69 MB |
| `C:\Users\binga\.nuget\packages\materialdesigncolors` | 1.2 MB |
| `C:\Users\binga\.nuget\packages\microsoft.xaml.behaviors.wpf` | 2.2 MB |

其他 NuGet 相关目录（还原时可能写入缓存）：

- `C:\Users\binga\AppData\Local\NuGet\v3-cache`（约 37 MB，含原有缓存，建议按需清理）
- `C:\Users\binga\AppData\Roaming\NuGet\NuGet.Config`（原有，未修改）
- `C:\Users\binga\.templateengine`（原有，未修改）

## 三、仓库内文件

仓库根目录：`D:\FanQieZhong`（约 57 MB）

| 路径 | 大小 | 说明 |
| --- | --- | --- |
| `D:\FanQieZhong\.git` | 16 MB | Git 仓库 |
| `D:\FanQieZhong\FanQieZhong\bin` | 18 MB | 构建输出（本次构建已更新，被 Git 跟踪） |
| `D:\FanQieZhong\FanQieZhong\obj` | 16 MB | 中间产物（本次还原/构建已更新，被 Git 跟踪） |
| `D:\FanQieZhong\.vs` | 223 KB | Visual Studio 缓存（原有） |
| `D:\FanQieZhong\FanQieZhong\Font` | 7.4 MB | 项目字体资源（原有） |
| `D:\FanQieZhong\.gitignore` | - | 本次新增（未跟踪） |
| `D:\FanQieZhong\README.md` | - | 本次新增（未跟踪） |
| `D:\FanQieZhong\CLEANUP.md` | - | 本清理清单（未跟踪） |

本次构建修改的已跟踪文件（`git status`）：

- `FanQieZhong/bin/Debug/net10.0-windows/` 下 3 个文件：`FanQieZhong.dll`、`FanQieZhong.exe`、`FanQieZhong.pdb`
- `FanQieZhong/obj/` 下 24 个文件：`project.assets.json`、`project.nuget.cache`、`FanQieZhong.csproj.nuget.*`、`Debug/net10.0-windows/` 下各类 `.cs`/`.cache`/`.dll`/`.pdb`/`apphost.exe` 等

临时文件：`dotnet-install.ps1` 及 NuGet 包清单已删除，无残留。

## 四、清理步骤（按顺序）

1. 从用户 PATH 移除 `C:\Users\binga\.dotnet10`（保留其余项不变）：

```powershell
$p = [Environment]::GetEnvironmentVariable('Path','User')
$p = ($p -split ';' | Where-Object { $_ -ne 'C:\Users\binga\.dotnet10' }) -join ';'
[Environment]::SetEnvironmentVariable('Path', $p, 'User')
```

2. 删除 .NET 10 SDK：

```powershell
Remove-Item -Recurse -Force 'C:\Users\binga\.dotnet10'
Remove-Item -Force 'C:\Users\binga\.dotnet\10.0.405.*', 'C:\Users\binga\.dotnet\.workloadAdvertisingManifestSentinel10.0.400'
```

3. 删除本次创建的 HTTPS 开发证书：

```powershell
dotnet dev-certs https --clean   # 或仅在 certmgr.msc 的“个人”中删除指纹 1383EE69FE7041584B9B12D48C4F4B9EFBAD1237
```

4. 删除应用本地数据（各版本共用）：

```powershell
Remove-Item -Recurse -Force 'C:\Users\binga\AppData\Local\FanQieZhong' -ErrorAction SilentlyContinue
```

5. 卸载各版本安装目录与桌面快捷方式：

```powershell
Remove-Item -Recurse -Force 'C:\Users\binga\AppData\Local\Programs\FanQieZhong' -ErrorAction SilentlyContinue
Remove-Item -Force "$env:USERPROFILE\Desktop\番茄钟 V2.0.lnk","$env:USERPROFILE\Desktop\番茄钟 V3.0.lnk","$env:USERPROFILE\Desktop\番茄钟 V4.0.lnk" -ErrorAction SilentlyContinue
```

6. 删除本次下载的 NuGet 包（只删新增的 3 个，不影响原有缓存）：

```powershell
Remove-Item -Recurse -Force 'C:\Users\binga\.nuget\packages\materialdesignthemes','C:\Users\binga\.nuget\packages\materialdesigncolors','C:\Users\binga\.nuget\packages\microsoft.xaml.behaviors.wpf'
# 可选：清理 NuGet 缓存
Remove-Item -Recurse -Force 'C:\Users\binga\AppData\Local\NuGet\v3-cache' -ErrorAction SilentlyContinue
```

7. 清理仓库改动与新增文件：

```powershell
cd D:\FanQieZhong
git checkout -- FanQieZhong/bin FanQieZhong/obj
Remove-Item -Force .gitignore, README.md, CLEANUP.md
# 如整个项目不再需要：
# Remove-Item -Recurse -Force D:\FanQieZhong
```

8. 关闭并重开终端，确认 `dotnet --list-sdks` 恢复为仅显示 `9.0.317`。
