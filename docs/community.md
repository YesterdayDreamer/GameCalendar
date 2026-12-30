# 社区插件目录

每个插件都配好了游戏、区服和一组可选的订阅地址。你可以安装一款新游戏，也可以只给现有游戏补一个来源。插件只包含数据，程序不会执行插件代码。

## 安装第一个插件

1. 打开 **游戏与插件 → 社区插件**。按游戏、区服、来源名或项目网址搜索。v0.4.2 起可以用空格组合关键词，例如 `蔚蓝档案 日服`。
2. 选中条目，核对右侧的区服、上游项目和完整网址。点 **测试并预览** 可查看读取数量和最多三条未截止的日程。
3. 点 **确认安装**，回到游戏设置。勾选需要的来源和「在日历中显示」，最后点 **保存并同步**。新来源默认关闭，保存前可以取消。
4. 以后可以在游戏页停用或移除订阅。再次安装会跳过重复地址和相同的字段映射，已有订阅和自选图标会保留。

给内置游戏添加来源时，请先在游戏页选好对应的区服。比如只想看《蔚蓝档案》日服的总力战，可以选日服插件，只勾选「日服 · 总力战与大决战」。如果已有来源也覆盖这部分内容，先预览，避免重复提醒。

## 有哪些日历

v0.4.2 内置 **34 个插件、64 个来源**。一款游戏的不同区服可以各占一个插件，一个插件也能包含多个来源。下表按用途合并列出，具体地址见[目录文件](../Source/community.json)。

### 添加游戏

| 游戏 | 可以订阅的日程 | 社区来源 |
| --- | --- | --- |
| 重返未来：1999、恋与深空 | 国服活动、卡池和维护 | [岁岁如约](https://my-koyomi.com/categories/gaming/game-updates/) |
| 命运-冠位指定（FGO）、闪耀！优俊少女 | 国服公告、限时活动和招募 | [青花瓷](https://github.com/jacket-sikaha/game-schedule) |
| 初音未来：缤纷舞台 / 世界计划 | 国服、日服、国际服各有一个插件，按活动积分截止时间显示 | Sekai-World [国服](https://github.com/Sekai-World/sekai-master-db-cn-diff) · [日服](https://github.com/Sekai-World/sekai-master-db-diff) · [国际服](https://github.com/Sekai-World/sekai-master-db-en-diff) |
| 最终幻想 XIV | 国服活动与维护、国际服单次日程 | [岁岁如约](https://my-koyomi.com/sources/final-fantasy-xiv/) · [mmo-calendar](https://github.com/vmfunc/mmo-calendar) |
| 星际战甲（Warframe） | PC 国际服虚空商人、执刑官猎杀、突击和任务警报 | [Warframe Community Developers](https://docs.warframestat.us/) |
| 斯普拉遁 3 | 鲑鱼跑、特别活动、一般比赛、蛮颓比赛和 X 比赛 | [Shiky](https://shiky.me/splatoon3) · [Splatoon3.ink](https://splatoon3.ink/) |
| 魔兽世界 | 正式服与 WoW Forever 的美服、欧服节日和定期活动 | [WoW Tracker](https://github.com/RadMageIRL/wowtracker) |
| Pokémon GO | 活动、社群日、团体战、聚焦时刻、对战联盟等 11 个可选日历 | [GO Calendar](https://github.com/othyn/go-calendar) |
| 梦幻之星 Online 2 | PSO2 NGS 日服单次活动 | [mmo-calendar](https://github.com/vmfunc/mmo-calendar) |

### 补充内置游戏的来源

| 游戏 | 可以订阅的日程 | 社区来源 |
| --- | --- | --- |
| 蔚蓝档案 | 国服、日服和国际服均可分别选择总力战与大决战、活动或同期卡池 | [BlueArchive.ics](https://github.com/This-is-XiaoDeng/BlueArchive.ics) |
| 原神、绝区零、明日方舟、战双帕弥什 | 国服活动、版本公告和限时玩法 | [青花瓷](https://github.com/jacket-sikaha/game-schedule) |
| 崩坏：星穹铁道、崩坏3、异环、无限暖暖 | 国服版本活动、补给、卡池或兑换截止 | [岁岁如约](https://my-koyomi.com/categories/gaming/game-updates/) |
| 明日方舟：终末地、鸣潮 | 国服活动区间、签到或补给 | [anything-ics](https://github.com/SmallZombie/anything-ics) |
| 胜利女神：妮姬 | 国服与国际服分别提供活动日程 | [岁岁如约](https://my-koyomi.com/sources/nikke-cn/) · [青花瓷](https://github.com/jacket-sikaha/game-schedule) |

### 其他日程

| 插件 | 可以订阅的日程 | 社区来源 |
| --- | --- | --- |
| Steam 特卖与游戏节、新游发售 | 季节特卖、主题游戏节、PC 与主机游戏的发售日 | [岁岁如约](https://my-koyomi.com/categories/gaming/) |
| 游戏限免与会免 | 免费入库、PlayStation Plus、Prime Gaming 分开选择 | [Free Games Calendar](https://freegamescalendar.com/calendar/) |
| 动作 RPG 赛季 | 赛季开服、发布与前瞻直播 | [ARPG Timeline](https://www.arpg-timeline.com/calendar) |
| 英雄联盟赛事 | BLG、T1 和 Karmine Corp 的比赛 | [esport_ics](https://github.com/snutij/esport_ics) |

## 预览时要看什么

- **核对时间含义。** 部分日历同时给出全天活动和单独的「截止」提醒，请以截止条目为准。发售日和开播提示的结束时间只代表提示窗口。商店限免还要核对地区和会员资格。
- **核对区服和时区。** 有时区的日程会换算到本机时间。Pokémon GO 等来源可能使用浮动时间，按电脑所在时区显示。魔兽世界中带 Predicted 的时间为上游估算。
- **留意上游覆盖。** 没有近期活动时，未截止数量可能为零。程序跳过未展开的重复规则，个别来源会显示公告时间。临时调整以对应区服或主办方的公告为准。

## 刷新目录与同步日程

内置目录可以离线浏览。**刷新目录** 会从本项目 GitHub 的 main 分支读取新版目录，本次运行有效。刷新失败会保留当前目录，已经安装的订阅不受影响。想给已安装的游戏加上新来源，再安装一次对应插件，然后勾选新增来源即可。

**测试并预览** 与同步日程会访问相应来源。通常每 6 小时自动同步一次。请避免频繁手动刷新，尤其是场地轮换等更新频繁的来源。[联网与第三方说明](../THIRD_PARTY.md)列出了访问范围。

想自己设计来源，可以先用包含两条虚构日程的[示例活动列表](../examples/events.json)练习字段映射。

## 贡献订阅

编辑 [Source/community.json](../Source/community.json)，在 `Entries` 数组中新增一项。提交时附上公开来源、适用区服、示例日期、在线测试结果及已知限制。请先确认上游允许公开订阅，勿提交带私人令牌、用户 ID 或授权信息的地址。

- `Project` 填写项目主页，`Description` 用不超过 240 个字符介绍覆盖内容、时区和限制。
- `Plugin` 可从「导出插件」的 JSON 整理。自定义游戏填写 `Name`，删除自动生成的 `Id`。为内置游戏补充来源时使用对应的内置 `Id`。区服 `Server` 必须与该游戏支持的 `CN`、`Global` 或 `JP` 一致。简短图标 `ShortLabel` 最多两个字，目录不收录图片。
- `Feeds` 包含 1 到 24 个订阅。每项填写 `Name`、`Address` 和 `Format`，省略本地生成的 `Id`。支持 `ics`、`json` 与 `auto`，详见[信息源格式](feeds.md)。ICS 请提供单次日程或已展开的重复项。
- 所有地址均使用公开的 HTTPS 网址、默认端口，不能带查询参数、片段或凭据。每个游戏与区服组合只能出现一次，请将补充订阅放入已有条目。整个目录不超过 100 项和 256 KiB。
- 在仓库根目录运行 `powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\Tests\Verify.ps1` 检查目录格式与导入规则。离线测试不会访问第三方，请另在应用内预览新订阅，核对名称、开始和结束时间。
