# 构建噩梦 MAX 3.10.17

下载 [本版完整源码](https://github.com/txert6/Magicraft-Mods/tree/main/src/NightmareMAX/3.10.17)，保留同目录下的图片资源。
需要 Windows、.NET SDK、游戏 1.2.73 和 BepInEx 5.4。用 PowerShell 进入本版源码目录，执行以下命令。请将示例路径替换为游戏根目录。

```powershell
.\build.ps1 -GameDir '<游戏根目录>'
```

构建结果写到源码目录，脚本不会替换游戏里的插件。复现发布版本时优先使用 .NET SDK 3.0.101，其他编译器可能产生不同的文件摘要。发布前请更新版本号、安装说明和更新记录，并保留上游署名、非商业、相同方式共享的许可。
