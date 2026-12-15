# 叠翠麻将 · TileGarden

一款 Windows 离线单人麻将接龙游戏。庭院有 72 张牌，长廊有 80 张，叠山有 108 张。每种布局分别保存进度，随时可以切换回来继续玩。

[下载 Windows x64 压缩包](https://github.com/ganc0830/TileGarden/releases/download/v1.0.1/TileGarden-1.0.1-Windows-x64.zip) · [查看版本和校验文件](https://github.com/ganc0830/TileGarden/releases/tag/v1.0.1)

解压全部文件后运行 `TileGarden.exe`。需要 [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0)。发行包内的 EXE 和 DLL 已签名，其他电脑的证书信任状态可能不同。

## 开始游戏

点击两张牌面相同的开放牌即可消除。上方无遮挡、左侧或右侧至少有一边空着的牌才开放。浅灰色的牌暂时无法选择。清空所有牌即获胜。

每个开局都有一条经过验证的清盘路线。自行配对可能走进死局，仍可撤销或重玩。安全提示只在找到完整清盘路线时标出下一对。搜索最多检查 60,000 个状态，时间上限约 1.8 秒。搜索未完成时，余局是否有解仍然未知。

| 操作 | 快捷键 |
| --- | --- |
| 选择开放牌或按钮 | Tab、Enter |
| 取消选择 | Esc |
| 撤销、重做 | Ctrl+Z、Ctrl+Y |
| 安全提示 | H |
| 暂停、继续 | P |

重玩会保留牌序，清零本局计时与提示次数。新开一局仅替换当前布局。存档默认位于 `%LOCALAPPDATA%/TileGarden/data`，可设置进程环境变量 `TILEGARDEN_DATA` 指定其他目录。主存档为 `profile.json`，备份为 `profile.json.bak`。本版不会自动迁移开发版存档。

## 从源码构建

在安装了 .NET 8 SDK 的 Windows 上，从仓库根目录运行以下 PowerShell 命令。自行构建无需签名证书。

```powershell
dotnet publish src/TileGarden.csproj -c Release -r win-x64 --self-contained false -o publish
$report = Join-Path $PWD 'self-tests.txt'
$process = Start-Process ./publish/TileGarden.exe -ArgumentList @('--self-test', ('"' + $report + '"')) -Wait -PassThru
Get-Content $report -Encoding UTF8
if ($process.ExitCode -ne 0) { throw 'Self-tests failed' }
```

自检在系统临时目录的 TileGarden-tests 下创建独立测试存档。它验证三种布局共 300 局的清盘路线，并检查遮挡、提示、撤销重做和备份恢复。测试中的临近清盘存档由程序生成。

游戏使用自绘牌面和原创布局，离线运行。仓库未附开源许可证。
