# 魔法工艺 · Magicraft Mods

三个自研模组和一个非商业修改分支，最新版适配 Windows x64 Steam 版《魔法工艺》1.2.74 和 BepInEx 5.4。下载所需的 ZIP 即可。游戏本体和 BepInEx 需自行安装。

## 最新版本

| 模组 | 安装包 | 功能 | 开发资料 |
| --- | --- | --- | --- |
| **魔导货栈** | [0.5.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.5.1.zip) | 靠近商店刷新球旁的晶球按 E。支持搜索、筛选、悬停预览、按等级选购、批量买卖和带法术的备用杖估价。不交易遗物。 | [源码与说明](src/IndependentChoiceShop/0.5.1) |
| **独特遗物叠加** | [1.0.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/UniqueRelicStacks-1.0.0.zip) | 同一独特遗物可重复拾取并在续关时保留层数。效果按游戏本身的成长公式计算。 | [源码与说明](src/UniqueRelicStacks/1.0.0) |
| **退出修复** | [1.0.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/MagicraftExitGuard-1.0.1.zip) | 针对特定 Windows 构建的退出清理问题。游戏更新后请核对版本。 | [源码与说明](src/MagicraftExitGuard/1.0.1) |
| **噩梦 MAX** | [3.10.20 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.20.zip) | 基于天柱《鲸鱼娘》3.10.12 的非商业分支。开局打草获史诗遗物，首个小首领起进入三倍难度。与原鲸鱼娘只能二选一。 | [源码与说明](src/NightmareMAX/3.10.20) |

## 安装和回退

1. 备份存档并退出游戏。确认游戏根目录里已有 `BepInEx/plugins`。
2. 将所选 ZIP 中的 `BepInEx` 文件夹合并到游戏根目录，或只把包内的插件 DLL 放进 `BepInEx/plugins`。
3. 每个模组只保留一个版本。重新启动游戏后，可在 `BepInEx/LogOutput.log` 核对加载情况。
4. 回退时先退出游戏，再用旧版同名 DLL 替换。停用独特遗物叠加前建议先结束当前局，原版读档可能把层数截回上限。

魔导货栈 0.5.1 的法术回收价为当前模式正常金币购买价的 80%，逐件向下取整。出售备用杖时会把杖身和可计价法术列开，确认后一起卖出。保留某个法术时，请先把它从备用杖卸下。0.5.0 的出售范围不同，切换版本前请阅读对应说明。

## 历史版本

表内为保留下来的原始插件，按模组分别列出。早期版本包含候选构建，建议优先使用最新版。[安装包 SHA-256 校验表](SHA256SUMS.txt) 可用于检查下载完整性。

### 魔导货栈

| 下载 | 说明 | 源码 |
| --- | --- | --- |
| [0.5.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.5.1.zip) | 可连同已装法术出售备用杖。法术按正常金币购买价的 80% 回收，不交易遗物。 | [源码与说明](src/IndependentChoiceShop/0.5.1) |
| [0.5.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.5.0.zip) | 增加出售模式，可出售背包法术、药水、备用空杖和非独特遗物。 | [源码与说明](src/IndependentChoiceShop/0.5.0) |
| [0.4.3 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.4.3.zip) | 按法术实际可用等级上架，移除统一的五级限制。 | [源码与说明](src/IndependentChoiceShop/0.4.3) |
| [0.4.2 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.4.2.zip) | 鼠标悬停预览与左键选择分开，侧栏即时筛选。 | [源码与说明](src/IndependentChoiceShop/0.4.2) |
| [0.4.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.4.1.zip) | 10 × 5 货架，折叠法术等级，批量购买，补回缺失的一级报价。 | [源码与说明](src/IndependentChoiceShop/0.4.1) |
| [0.3.5 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.5.zip) | 固定场景晶球位置，接入原版交互键。 | [源码与说明](src/IndependentChoiceShop/0.3.5) |
| [0.3.4 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.4.zip) | 调整晶球、商品格和交互方式。此版晶球交互有已知问题。 | [源码与说明](src/IndependentChoiceShop/0.3.4) |
| [0.3.3 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.3.zip) | 增加场景晶球，修复退出商店后的移动锁。 | [源码与说明](src/IndependentChoiceShop/0.3.3) |
| [0.3.2 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.2.zip) | 独立商店的中间测试版本。 | [源码与说明](src/IndependentChoiceShop/0.3.2) |
| [0.3.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.1.zip) | 支持按类别浏览、分页、查看说明与购买。 | [源码与说明](src/IndependentChoiceShop/0.3.1) |
| [0.3.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.3.0.zip) | 改为菜单内直接结账，早期验证版。 | [源码与说明](src/IndependentChoiceShop/0.3.0) |
| [0.2.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.2.0.zip) | 增加法术图标和效果详情。 | [源码与说明](src/IndependentChoiceShop/0.2.0) |
| [0.1.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/IndependentChoiceShop-0.1.0.zip) | 刷新球旁自选法杖、法术和药水，通过原版交互购买。 | [源码与说明](src/IndependentChoiceShop/0.1.0) |

### 独特遗物叠加

| 下载 | 说明 | 源码 |
| --- | --- | --- |
| [1.0.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/UniqueRelicStacks-1.0.0.zip) | 独立解除独特遗物的拾取和续关层数限制。具体效果仍由游戏计算。 | [源码与说明](src/UniqueRelicStacks/1.0.0) |

### 退出修复

| 下载 | 说明 | 源码 |
| --- | --- | --- |
| [1.0.1 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/MagicraftExitGuard-1.0.1.zip) | 修复特定 Windows 版本退出时的窗口和 ECS 清理问题，加载前检查游戏构建。 | [源码与说明](src/MagicraftExitGuard/1.0.1) |
| [1.0.0 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/MagicraftExitGuard-1.0.0.zip) | 历史版。只保留了原始 DLL，没有对应源码。 | [版本说明](src/MagicraftExitGuard/1.0.0) |

### 噩梦 MAX

基于天柱（Tianzhu）的 Magicraft 鲸鱼娘 Mod v3.10.12 修改，以下均为非官方分支版本。遵循[上游项目许可](src/NightmareMAX/3.10.20/LICENSE.md)，保留[素材署名](src/NightmareMAX/3.10.20/NOTICE.md)，署名、非商业、相同方式共享。此条款仅针对噩梦 MAX 分支。

**安装前请备份存档和原有插件。** 本分支与鲸鱼娘共用 `EnchantingCoinDrop.dll`，只能保留一份。安装游戏 1.2.74 的玩家建议选 3.10.20。通关噩梦 3 后，在难度选择界面按 F8 切换。开局打草掉落三个史诗遗物，小首领前沿用噩梦 6，之后各章维持三倍规则。精英和首领只增加血量，不复制数量。

| 下载 | 游戏版本 | 改动 | 开发资料 |
| --- | --- | --- | --- |
| [3.10.20 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.20.zip) | 1.2.74 | 修复 1.2.74 的两合一合成和收割者进门自动合成。 | [源码与说明](src/NightmareMAX/3.10.20) |
| [3.10.19 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.19.zip) | 1.2.74 | 适配游戏 1.2.74 的结算接口，保留额外难度的排行榜隔离。 | [源码与说明](src/NightmareMAX/3.10.19) |
| [3.10.18 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.18.zip) | 1.2.73 | 第一大关首个小首领前采用噩梦 6 的强度，从小首领房开始启用三倍规则。 | [源码与说明](src/NightmareMAX/3.10.18) |
| [3.10.17 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.17.zip) | 1.2.73 | 加入 MAX 专属卷轴地图和开战过场。 | [源码与说明](src/NightmareMAX/3.10.17) |
| [3.10.16 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.16.zip) | 1.2.73 | 开局奖励改为 3 个史诗遗物，排除重启之钥。 | [源码与说明](src/NightmareMAX/3.10.16) |
| [3.10.15 · 下载 ZIP](https://github.com/txert6/Magicraft-Mods/raw/refs/heads/main/downloads/NightmareMAX-3.10.15.zip) | 1.2.73 | 首次加入噩梦 MAX。开局打草可掉 3 个随机遗物，普通怪数量和敌人血量增加，小首领房可通往血色遗物房。 | [源码与说明](src/NightmareMAX/3.10.15) |

### 归档缺口

魔导货栈 0.4.0 只有旧校验记录，没有找到能验证的原始 DLL 或源码快照。原目录内留存的实际构建为 0.4.1，按其插件元数据归档。退出修复 1.0.0 只有原始 DLL，1.0.1 包含源码。

## 从源码构建

进入对应的 `src/模组名/版本号` 目录。在已装 .NET SDK 的 Windows 上运行 PowerShell。把下例路径换成本地游戏目录。

```powershell
$GameDir = '<游戏根目录>'
.\build.ps1 -GameDir $GameDir
```

各版本的脚本按需引用本机游戏和 BepInEx 程序集。这些依赖不随仓库分发。源码目录含该版本留存的开发说明及可用测试。涉及安装状态的校验脚本会检查特定构建，部分旧脚本只接受其开发时的基线。归档整理将本机专用路径改为传参，并补充了退出修复 1.0.1 的构建脚本。

三个自研模组中保留源码的版本及噩梦 MAX 3.10.19、3.10.20 均已重新构建并核对 DLL 的 SHA-256。噩梦 MAX 3.10.15 至 3.10.18 提供原始分支 DLL 和按备份还原的源码，未在游戏 1.2.73 重新编译。魔导货栈 0.5.1 另通过交易与界面离线回归，独特遗物叠加通过本机程序集离线测试。测试未覆盖每个版本的完整实机流程。

本项目为非官方玩家模组，未包含游戏本体、个人存档和运行日志。噩梦 MAX 中的第三方素材及许可见各版说明。
