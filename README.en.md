# GameCalendar

**[Windows x64 download](https://github.com/yesterdaydreamer/GameCalendar/releases/latest)** · [v0.4.2 notes (中文)](docs/releases/v0.4.2.md) · [GPL-3.0-only](LICENSE) · [简体中文](README.md)

Ever get home from work, finish your dailies in a few games, and realize it’s already bedtime? That new event can wait until the weekend, right? Then you log in on Saturday and **all that’s left is the event shop**.

GameCalendar puts events from the games you play on a single timeline on your Windows desktop. You can see which ones end on Friday and which can actually wait until the weekend. Already finished an event? You can still see how long you have to claim your rewards and when the shop closes.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/preview-dark.png">
  <img src="docs/preview.png" width="837" alt="A seven-day timeline for five games, with 17 minutes left in a Genshin Impact event and two days left to shop in Arknights">
</picture>

In this example, a Genshin Impact event ends in 17 minutes, while an Arknights event shop stays open for two more days. Click a game icon to see that game alone, then click it again to see all five.

GameCalendar runs independently of LittleCountdown. The 20 built-in games load and cache their icons for offline use. If an icon is unavailable, a short label appears until it loads. You can also choose your own image or label.

## Get started

The interface is in Simplified Chinese. On Windows 10 or 11 x64 with .NET Framework 4.8, unpack the entire `GameCalendar-0.4.2-windows-x64.zip` into a writable folder. Run `GameCalendar.exe`.

Choose **选择游戏与区服** to pick a game, region and sources. Enable 在日历中显示, then select 保存并同步 to save and sync. Click a game icon to filter the timeline.

## Community plugins

The [community directory](docs/community.md) includes 34 plugins with 64 feeds. Add a new game like Reverse: 1999, add a raid calendar to Blue Archive, or see Steam sales alongside in-game events.

1. Open **游戏与插件 → 社区插件**. Search by game, region or source. Combine words to narrow the results, for example `蔚蓝档案 JP`.
2. Choose **测试并预览** to preview a feed, then **确认安装** to install the plugin.
3. Select the feeds you want, enable **在日历中显示** and click **保存并同步**. New feeds start disabled.

You can browse the bundled directory offline. **刷新目录** checks GitHub for new entries without changing installed feeds. Previewing or syncing a feed contacts its publisher.

## Your own feeds

Use **添加游戏** to create a game, or select an existing one. Choose **添加信息源** to add an ICS or JSON file or an HTTPS or webcal URL. Try the [2030 sample](examples/events.json) with 测试并预览. Recurring events must be expanded into individual occurrences.

Plugins contain data only. Export only public subscriptions you are allowed to share. Anyone with a private calendar URL may be able to read it.

Hover over an event to see its source. A shop or a reward window may stay open after the event ends. A failed sync retains cached events. Check the official notice for late changes. See the [feed reference](docs/feeds.md) for regional coverage and JSON field mapping.

## Updates, backups and building

- Choose 检查更新 in the tray menu for a manual release check. The app never downloads or runs an update automatically.
- Exit from the tray and back up `Data` before upgrading. If the program directory is read-only, check `%LOCALAPPDATA%\GameCalendar` instead. Keep subscription files and logs private.
- Click the tray icon to recover a hidden widget. Please redact personal information before sharing diagnostic details.

Run the following from the repository root in Windows PowerShell 5.1 to build and run offline checks.

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\Tests\Verify.ps1
.\Source\bin\GameCalendar.exe
```

[Contributing](CONTRIBUTING.md) · [Sources and network access](THIRD_PARTY.md) · [License](LICENSE)
