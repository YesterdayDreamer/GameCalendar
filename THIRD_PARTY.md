# 来源与联网说明

GameCalendar 是独立桌面工具。项目代码采用 GPL-3.0-only。Windows、.NET Framework 和系统字体由本机提供。项目标识随源码提供。README 截图展示了本机使用的游戏图标与实际活动，相关标识和内容属于各自权利人。发布包不附带单独的游戏图标文件或活动缓存。

## 更新检查

手动选择「检查更新」时，程序向 GitHub API 查询本项目的最新正式版。请求包含应用名称和版本号，不会附上个人日程、订阅地址或配置。确认后才会在浏览器打开发布页。

## 社区目录

[社区插件目录](docs/community.md)逐项列出了上游项目和适用区服。发布包只包含公开订阅地址、来源说明和字段映射。点击「刷新目录」时会从本项目的 GitHub Raw 地址读取新版目录。预览和同步订阅时，程序会访问所选来源的网站、GitHub 数据文件或发布附件。

感谢 [岁岁如约](https://my-koyomi.com/categories/gaming/)、[青花瓷](https://github.com/jacket-sikaha/game-schedule)、[BlueArchive.ics](https://github.com/This-is-XiaoDeng/BlueArchive.ics)、[anything-ics](https://github.com/SmallZombie/anything-ics)、[Sekai-World](https://github.com/Sekai-World)、[mmo-calendar](https://github.com/vmfunc/mmo-calendar)、[GO Calendar](https://github.com/othyn/go-calendar)、[WoW Tracker](https://github.com/RadMageIRL/wowtracker) 和 [Warframe Community Developers](https://docs.warframestat.us/) 提供的游戏日程或公开数据。

《斯普拉遁 3》的日历由 [Shiky](https://shiky.me/splatoon3) 基于 [Splatoon3.ink](https://splatoon3.ink/) 的数据生成。请遵循其[数据使用说明](https://github.com/misenhower/splatoon3.ink/wiki/Data-Access)，避免在一小时内反复请求。其他日历来自 [Free Games Calendar](https://freegamescalendar.com/calendar/)、[ARPG Timeline](https://www.arpg-timeline.com/calendar) 与 [esport_ics](https://github.com/snutij/esport_ics)。

## 活动来源

启用游戏同步后，程序访问所选来源获取日程和公告。上游可能调整接口、暂停服务或缺少某些区服。时间冲突请以游戏内公告为准。以下为部分上游和数据出处。

- [GameCal](https://github.com/cyrahs/game-cal) 提供活动汇总、详情和周期日程参考。
- [StarRailAssistant](https://github.com/Shasnow/starrailassistant.top) 的[公共接口](https://starrailassistant.top/reference/public-api/)提供多款游戏的活动日程。
- [PRTS](https://prts.wiki/) 提供《明日方舟》的活动、寻访和保全派驻日程。程序也可通过 [Jina Reader](https://jina.ai/reader/) 读取这些页面。[anything-ics](https://github.com/SmallZombie/anything-ics) 提供另一份可选的活动订阅（ark-event.json）。
- [AKEData](https://github.com/NagiYume/AKEDatabase) 提供《明日方舟：终末地》国服的配置表，程序在本地解析活动与角色卡池的起止时间。
- [GameKee](https://www.gamekee.com/) 提供《蔚蓝档案》的活动日历与卡池信息，以及多款游戏的周历。
- [米游社](https://www.miyoushe.com/)、[明日方舟](https://ak.hypergryph.com/news)、[终末地](https://endfield.hypergryph.com/news) 和 [蔚蓝档案](https://bluearchive-cn.com/) 提供官方公告。

支持范围和可用性以应用内当前选择为准。某些公开数据由第三方镜像或文本代理提供。联网请求会向相应站点暴露常规连接信息。活动标题、链接、时间和已完成状态在本机缓存。使用、转载或分发上游内容前请核对相应站点的条件。

## 订阅与图片

首次显示内置游戏且没有自选图标时，程序会按[固定的游戏 ID 和图片地址](Source/GameIconCache.cs)，从游戏官网、[米游社](https://www.miyoushe.com/)或 [GameKee](https://www.gamekee.com/) 获取缩略图。打开「游戏与插件」时，列表中未启用的游戏也会加载图标。请求不包含你的自定义游戏名称或订阅地址。感谢各游戏团队与社区维护者，图标权益归各自权利人所有。

自动获取的图标缓存在数据目录的 `GameIcons` 文件夹，导出插件时不会附带。已缓存的图标离线可用。未缓存且下载失败时，程序暂用简称，图标仍在显示时会在约 5 分钟后重试。需要重新获取时，退出程序后可删除该目录中对应的 PNG 文件。

订阅地址与自选缩略图保存在本机配置中。测试来源、更新订阅或主动搜索图标时会访问相应站点。搜索图标时，程序会查询 GameKee，也会通过 Apple 搜索接口查找开发者网站。图片可来自 GameKee、开发者网站、指定网址或本地文件。导出时只分享有权分发的内容，留意网址路径和查询参数中可能包含的私人令牌。
