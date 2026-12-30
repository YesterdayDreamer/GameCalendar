# 游戏日历 · GameCalendar

**[下载 Windows x64 便携版](https://github.com/yesterdaydreamer/GameCalendar/releases/latest)** · [v0.4.2 发布说明](docs/releases/v0.4.2.md) · [GPL-3.0-only](LICENSE) · [English](README.en.md)

你也是个多坑玩家吗？下班回到家，挨个清完日常，差不多就该睡了。新开的活动，留到周末再打吧。好不容易盼到周六，上线一看，**怎么只剩兑换商店了？**

在游戏日历里，几款游戏的活动都排在同一条时间轴上。不用挨个上线翻公告，瞄一眼 Windows 桌面，就知道哪些活动周五就结束，哪些真能留到周末。活动打完了，最晚哪天领奖、商店什么时候关，也能分开看。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/preview-dark.png">
  <img src="docs/preview.png" width="837" alt="五款游戏的七天时间轴，《原神》的一项活动只剩 17 分钟，《明日方舟》的活动商店还有 2 天关闭">
</picture>

图中《原神》的一项活动只剩 17 分钟，《明日方舟》的活动商店还有 2 天才关门。点游戏图标可以单独看一款，再点一次回到全部。

**内置 20 款游戏**，也可以通过[社区插件](docs/community.md)添加游戏、给已有游戏补充日程，或接入自己的日历。游戏日历可以独立运行，无需安装小倒数。

## 从常玩的游戏开始

1. 首次打开点「选择游戏与区服」。之后也能从右上角菜单进入 **游戏与插件**。
2. 选中游戏，勾选「在日历中显示」，确认区服和信息源，点「保存并同步」。
3. 想安排这一周，点右上方的时间范围，选「未来 7 天」。赶时间就切到 **即将截止**，只看未来 24 小时内截止且还没完成的事项。

菜单里的「截止提醒」可以提前 24、6 或 1 小时通知你，也能单独关闭某款游戏的提醒。提醒默认关闭，需要程序在后台运行。

## 活动结束了，商店还开着吗？

有的活动周五结束，商店下周五才关闭。只要来源提供了这两个时间，日历就会保留两条记录。勾掉活动后，兑换截止仍然可见。领奖和卡池也能单独追踪。

同一款游戏可以同时选官网和社区日历。只有区服、活动期次和截止节点都对应得上，日历才会合并重复记录。悬停可核对来源，有原文链接时双击即可打开。

## 社区插件

社区插件把游戏名、区服和订阅地址配好了。你可以直接添加《重返未来：1999》，也可以只给《蔚蓝档案》补上总力战日程，或把 Steam 特卖和游戏活动放在一起看。

1. 打开 **游戏与插件 → 社区插件**，按游戏、区服或来源搜索。可以组合关键词，例如 `蔚蓝档案 日服`。
2. 选中插件，点 **测试并预览** 核对时间和内容，再点 **确认安装**。
3. 勾选想看的来源和「在日历中显示」，点 **保存并同步**。新来源默认关闭。

[查看社区目录](docs/community.md)里的 34 个插件和 64 个来源。内置目录可以离线浏览，点「刷新目录」可获取新条目。已安装的订阅不会自动改变。

## 添加自己的游戏和信息源

在「游戏与插件」中点 **添加游戏**，填上名称。给已有游戏补来源时，直接选中它即可。

- 点「添加信息源」，粘贴 **ICS 日历或 JSON 活动列表** 的订阅地址，支持 `https://` 和 `webcal://`。点「测试并预览」，确认时间后保存。
- 也可以直接选本地的 `.ics` 或 `.json` 文件。用[示例活动列表](examples/events.json)试一下，预览中会看到「春日庆典」和晚一周结束的兑换商店。示例日期在 2030 年，预览不受主窗口时间范围限制。
- 要和朋友分享配置，点 **导出插件**，只勾选公开订阅，并确认网址中没有私人令牌。对方导入并确认来源后即可启用。插件只包含数据，不执行脚本。

20 款内置游戏会自动匹配图标，首次联网加载后，离线也能显示。想换图或给自定义游戏加图标，可以用「搜图标 / 网址」、选本地图片，或设置两个字以内的文字图标。点「恢复默认」即可换回内置游戏的默认图标。

[查看 20 款游戏的区服、来源及自定义字段映射](docs/feeds.md)。

## 运行与常见问题

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。将 Windows 便携包完整解压到可写目录，双击 `GameCalendar.exe` 即可运行。右上角菜单或托盘里的「检查更新」可以查询正式版，程序不会自动替换文件。

<details>
<summary>来源失效或时间对不上，怎么查？</summary>

打开「游戏与插件」查看每个来源的最近尝试、成功时间和错误提示。日历通常每 6 小时同步一次，来源失败时保留旧数据，约 30 分钟后单独重试。点右上角刷新按钮可立即检查已选来源。

时间有冲突、来自过期缓存或缺少明确截止时间的条目不会触发提醒。请以游戏内公告为准。

</details>

<details>
<summary>怎么迁移数据，或找回桌面窗口？</summary>

数据优先保存在程序旁的 `Data`，没有写入权限时改用 `%LOCALAPPDATA%\GameCalendar`。升级或迁移前先从托盘退出，再备份整个数据目录，更新时保留原有数据。订阅地址会保存在本机配置中，反馈问题时请勿上传配置文件。

单击托盘图标可找回窗口。如果反复消失，可在托盘菜单选择「复制桌面诊断」，反馈时说明是否刚切换显示器或从休眠唤醒。

</details>

<details>
<summary>从源码构建并运行离线自测</summary>

在仓库根目录用 Windows PowerShell 5.1 执行以下命令。脚本使用系统的 .NET Framework 编译器，程序输出到 `Source\bin`。

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\Tests\Verify.ps1
.\Source\bin\GameCalendar.exe
```

</details>

## 致谢

感谢 [GameCal](https://github.com/cyrahs/game-cal) 和 [StarRailAssistant（SRA）](https://github.com/Shasnow/starrailassistant.top) 的维护者。游戏日历通过这两个项目的公开接口获取多款游戏的活动日程，部分周常和轮换时间的计算也参考了 GameCal 的规则。

也感谢长期整理和核对各款游戏日程的社区编辑与开发者。

- 《明日方舟》的活动、寻访和保全派驻时间由 [PRTS](https://prts.wiki/) 整理，[anything-ics](https://github.com/SmallZombie/anything-ics) 也提供了活动订阅。
- 《明日方舟：终末地》国服的活动和角色卡池时间可从 [AKEData](https://github.com/NagiYume/AKEDatabase) 维护的数据表中查到。
- [GameKee](https://www.gamekee.com/) 社区维护了《蔚蓝档案》的活动日历和卡池信息，也为多款游戏整理了周历。
- 感谢 [岁岁如约](https://my-koyomi.com/categories/gaming/)、[青花瓷](https://github.com/jacket-sikaha/game-schedule)、[BlueArchive.ics](https://github.com/This-is-XiaoDeng/BlueArchive.ics) 等社区项目的维护者。[社区目录](docs/community.md)列出了各个插件的数据来源。

[GPL-3.0-only](LICENSE) · [联网与第三方说明](THIRD_PARTY.md) · [参与开发](CONTRIBUTING.md)
