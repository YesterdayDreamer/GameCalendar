# GameCalendar

**[Windows x64 download](https://github.com/yesterdaydreamer/GameCalendar/releases/latest)** · [v0.4.0 notes (中文)](docs/releases/v0.4.0.md) · [GPL-3.0-only](LICENSE) · [简体中文](README.md)

A Windows desktop timeline for game events. Compare overlapping events, see which shops will close next and keep separate deadlines for claiming rewards. GameCalendar runs independently of LittleCountdown.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/preview-dark.png">
  <img src="docs/preview.png" width="837" alt="Seven days of activities for five games, with separate event and shop deadlines">
</picture>

The screenshot uses locally selected game icons. The public build starts with short names. Use 搜图标 / 网址 to look up an icon or choose a local image.

## Get started

The interface is in Simplified Chinese. On Windows 10 or 11 x64 with .NET Framework 4.8, unpack the entire `GameCalendar-0.4.0-windows-x64.zip` into a writable folder. Run `GameCalendar.exe`.

1. Choose **选择游戏与区服** to pick a game, region and sources. Enable 在日历中显示, then select 保存并同步 to save and sync. Click a game icon to filter the timeline.
2. Open **游戏与插件 → 社区插件** to browse additional calendars for Final Fantasy XIV, Pokémon GO, League of Legends teams and PSO2. Preview the URLs, confirm installation, enable your preferred feeds and save. The bundled directory works offline. Testing a feed contacts its publisher.
3. To add your own game or extend an existing one, select 添加信息源. Use a local ICS or JSON file, HTTPS or webcal. Try the [2030 sample](examples/events.json) with 测试并预览. Use expanded single occurrences for recurring ICS events.

The 20 built-in games and the [community directory](docs/community.md) are separate. Plugins carry data only. Export only public subscriptions you are allowed to share. Anyone with a private calendar URL may be able to read it.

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
