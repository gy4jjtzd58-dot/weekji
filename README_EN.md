# WeekJi (Week记)

**A notepad you never have to remember to open.**

[简体中文](README.md) · English · [MIT License](LICENSE)

WeekJi is a transparent weekly planner that lives on your Windows desktop. Plan your week on the left and jot down ideas on the right. It stays behind your other windows, so your plans are there whenever you return to the desktop.

> **`Win + D`** shows the desktop and leaves WeekJi in view. **`Ctrl + D`** hides or restores WeekJi. You can change this shortcut in Appearance.

**[Download for Windows · Portable v2.3.0](https://github.com/gy4jjtzd58-dot/weekji/raw/refs/heads/main/downloads/WeekJi-Offline-2.3.0-Windows.zip)** · [Watch the AI-generated trailer](https://github.com/user-attachments/assets/068d2f4f-0d81-48f0-a4f8-4a9fc373881d) · [Quick start](#quick-start) · [Changelog](#changelog)

No account required. Your schedule and notes stay on your computer and work offline. By default, WeekJi checks for updates the first time you launch it each day. You can turn this off under Check for updates (检查更新).

![WeekJi on a Windows desktop, with today highlighted in the weekly grid and a checklist on the right](assets/desktop.png)

## Plan your week

- **See all seven days at once.** Each day has space for morning, afternoon, evening and notes. A teal outline marks today, and a subtle tint highlights the current time of day.
- **Type a schedule in Chinese.** Quick Entry (速记) recognizes dates and times locally. Click a result to edit it, then press Enter to add it.
- **Turn a note into a task.** Select **＋** beside Quick Notes (随心记) and type next to the new checkbox. Start a line with a date, such as `12.28 交论文`, to get a checkbox automatically. Completed tasks fade and appear crossed out.
- **Keep notes in order.** Clearing a line closes the gap. Plain notes and undated tasks come first, followed by dated tasks in chronological order. In late December, `1.1` sorts after `12.28`. An explicit year takes precedence.

### Quick Entry examples

The app UI and scheduling commands are in Chinese. Try the text in the first column.

| Type this | What WeekJi does |
| --- | --- |
| 明天下午两点到四点上课 | Schedules a class tomorrow from 14:00 to 16:00. |
| 这个月25号晚上聚会 | Adds a gathering on the evening of the 25th this month, with no exact time. |
| 后天或者周五去医院 | Offers two dates for a hospital visit so you can choose one. |
| 买牛奶 | Keeps “buy milk” on the to-do list until you pick a date. |
| 明天上午开会，下午打游戏 | Schedules a meeting tomorrow morning and gaming tomorrow afternoon. |
| 明天上午组会、论文、洗衣服 | Creates three separate tasks for tomorrow morning. |
| 下周一三五组会 | Schedules a group meeting on Monday, Wednesday and Friday of next week only. |
| 每周一三五上午组会，三周 | Creates nine morning meetings over three weeks. |
| 每周二下午两点到四点组会 | Schedules a meeting every Tuesday from 14:00 to 16:00 for one month. |
| 从明天开始连续七天上午背单词 | Schedules vocabulary practice for seven mornings starting tomorrow. |
| 1号到5号每天早上背单词 | Schedules vocabulary practice every morning from the 1st through the 5th. |
| 从今天开始，每隔两天的上午跑步 | Schedules a morning run starting today, with two days off between runs. Starting on the 1st gives the 1st, 4th, 7th and 10th. |
| 半小时后拿外卖 | Schedules a food pickup 30 minutes from now, rolling over to tomorrow if needed. |

Repeating schedules start today unless you specify another date. The default duration is one month, for example January 10 through February 9. You can specify a duration (`连续三周`, three weeks), a count (`共六次`, six times) or an end date (`直到3月1号`, through March 1).

Press Enter to preview a batch and check the task count. Edit or remove individual tasks before confirming. If you enter only a schedule such as `每周一三五，三周`, fill in the task name once in the preview. Each occurrence can be checked off, moved or deleted independently.

### Quick Notes history

Checking off a task leaves it in place with a line through it. Delete a completed task to archive it. Click the clock at the top right of Quick Notes to see the archive, then click again to return to your notes. Archived tasks keep their checkmarks and faded, crossed-out text. The earliest deletions appear first. Tasks deleted together keep their original order. Plain notes and incomplete tasks are never archived.

## Quick start

1. [Download the portable ZIP](https://github.com/gy4jjtzd58-dot/weekji/raw/refs/heads/main/downloads/WeekJi-Offline-2.3.0-Windows.zip), extract the entire archive to a permanent location and run `WeekJi\App\WeekJi.exe`.
2. WeekJi enables startup on first launch and updates any startup entry pointing to an older copy. To disable it, right-click the tray icon, open Appearance (外观设置), turn off 开机自动启动 and click Save (保存).
3. Click the window and press `Ctrl + K` for Quick Entry. You can also double-click an empty morning, afternoon or evening cell to create a task.
4. Pick a time in 30-minute increments or type any minute manually. Both `12.30` and `1230` become `12:30`.

<img src="assets/new-task.png" alt="New task dialog with date, time of day, start time and end time" width="520">

## More features

| Feature | How to use it |
| --- | --- |
| Drag and drop | Drag a task by its name to a different day or time of day. Drag within a cell to reorder tasks. |
| Weekly progress | The ring at the top left shows the percentage of tasks completed this week. Click it to see the week's tasks. |
| Wallpaper contrast | Click ◐ at the top left of the grid and select automatic adjustment. Text and borders adapt to the background brightness. |
| Show or hide | The default shortcut is `Ctrl + D`. WeekJi registers it again after wake or unlock. When paused for a full-screen app, it releases the shortcut until you leave full-screen mode. |
| Custom shortcut | Choose 显隐快捷键 → 自定义 from the tray menu or click the current shortcut in Appearance. Use Ctrl or Alt with a letter or digit, optionally adding Shift, or use F1–F11. Press Esc to cancel or Backspace to disable the shortcut. Click Save to apply. If the combination is taken, the old shortcut stays active. |

<details>
<summary>Editing, saving and quitting</summary>

| Action | How |
| --- | --- |
| Edit a scheduled task | Click its name. Press Enter to save or Esc to cancel. |
| Delete a scheduled task | Clear its name and press Enter. This deletes it without confirmation. |
| Save Quick Notes | Notes save automatically. Press `Ctrl + S` to save immediately. |
| Quit | The × button sends WeekJi to the system tray. Right-click the tray icon and choose Exit (退出) to quit. |

</details>

<details>
<summary>Backups and updates</summary>

**From v2.2.0 or v2.2.1**, right-click the tray icon and choose 检查更新 → 立即更新 to update in the app. You can also check for updates in Appearance. WeekJi downloads and verifies the package, saves your notes, replaces the program files and restarts. The version check requests a version file from GitHub. Your schedule and notes stay on your computer.

**From v2.1.0 or earlier**, perform one manual upgrade. Quit from the tray, back up the entire `Data` folder and replace only the `App` folder with the one from the new package. Keep your original `Data` folder. Quick Notes history lives in `Data/notes.txt.history`.

</details>

<details>
<summary>Build from source</summary>

On Windows 10 or 11 with .NET Framework 4.8, open PowerShell at the repository root and run the commands below. The build script also runs the local tests.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build.ps1
.\dist\WeekJi\App\WeekJi.exe --week
```

For a release, update the assembly version and both READMEs, then run `.\scripts\Package.ps1 -Notes "Release notes"`. Commit the portable archive and `downloads/stable.txt` to main together. The package contains only the app, both READMEs, the MIT license, shortcut scripts and images.

</details>

<details>
<summary><h2>Changelog</h2></summary>

### v1.0.0 · First release · October 19, 2026

The weekly planner and Quick Notes share one transparent desktop window. Press `Win + D` to see your plans or `Ctrl + D` to hide and restore WeekJi. Changes save locally and work offline.

### v2.0.0 · Scheduling and task management · December 19, 2026

- **Quick Entry.** Type `明天下午两点开会` to schedule a meeting for 14:00 tomorrow.
- **Flexible planning.** Drag tasks to reschedule or reorder them, set up recurring tasks and track weekly progress. Today's column is highlighted.
- **Quick Notes checkboxes.** Lines starting with a date become tasks. Completed items fade and appear crossed out.

### v2.1.0 · Quick Notes and shortcuts · December 26, 2026

- **Undated tasks.** Click ＋ beside Quick Notes to add a checkbox and start typing.
- **Sorting across years.** Empty lines close up. Notes and undated tasks stay at the top. In December, `12.28` comes before next year's `1.1`.
- **Progress at a glance.** Enlarged the completion ring and percentage.
- **Shortcut recovery.** Fixed an issue where `Ctrl + D` could fail to restore a minimized window. Registration retries after wake, unlock or leaving full-screen mode.

### v2.2.0 · History, in-app updates and interface changes · December 30, 2026

- **Quick Notes history.** Deleted completed tasks are archived in deletion order with their checkmarks, faded text and strikethrough.
- **Launch at startup.** Toggle this in Appearance.
- **Window visibility.** Fixed an issue where creating a task or opening Appearance could leave the planner hidden behind the desktop.
- **Update checks.** Check manually or enable a silent daily check. A red dot indicates a new version.
- **Interface.** Updated the tray, grid and contrast menus, plus the task and Appearance windows.

### v2.2.1 · Custom shortcuts, startup and hints · December 31, 2026

- **Direct upgrade from v2.2.0.** Choose 检查更新 → 立即更新.
- **Startup.** Enabled by default on first launch. Fixed stale entries pointing to older versions. You can disable startup in Appearance.
- **Quick Entry hint.** The example disappears after your first successful entry and stays hidden after restart.
- **Custom shortcut.** Record a combination in Appearance or the tray menu. It takes effect on save and persists across restarts. A conflict leaves the old shortcut in place.

### v2.2.2 · More natural Chinese scheduling · December 31, 2026

- **Multiple tasks in one sentence.** Quick Entry carries dates and times across phrases and recognizes multiple dates for the same task.
- **Flexible repeats.** Specify consecutive days, several weekdays, date ranges or intervals. The default duration is one month.
- **Relative times.** Phrases such as `半小时后` (in half an hour) and `两个小时后` (in two hours) set the date and time automatically.
- **Batch preview.** Review, edit or remove tasks before adding them together.

### v2.3.0 · Lower memory use and faster weekly updates · January 2, 2027

- Reuse task controls in unchanged cells. Appearance changes still refresh all cells.
- Build menu entries on first use. The first context menu may take a few extra milliseconds.
- Share the archive prefix among undo snapshots and rebuild the text on undo or redo. File formats, archive order and saving behavior are unchanged.
- Use one timestamp per overdue scan. Global shortcuts and sleep behavior are unchanged.

</details>
