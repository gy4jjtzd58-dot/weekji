# Week记

Week记 是一款常驻 Windows 桌面的透明周计划。左边安排一周的任务，右边随手记下想法，平时不遮挡其他应用。

> **查看待办**　点击 Windows「显示桌面」或按 `Win + D`，**Week记 仍会留在桌面上**，方便快速查看今天的安排。
>
> **隐藏或恢复**　按 **`Ctrl + D`** 隐藏 Week记，再按一次 **`Ctrl + D`** 恢复。

**[下载 Windows 便携版 · V1.8](https://github.com/gy4jjtzd58-dot/weekji/raw/refs/heads/main/downloads/WeekJi-Offline-1.8-Windows.zip)**　·　**[产品功能介绍视频](https://github.com/user-attachments/assets/068d2f4f-0d81-48f0-a4f8-4a9fc373881d)**　·　[快速上手](#快速上手)

无需注册，离线可用，数据保存在本机

![Week记实际桌面效果，左侧周计划突出今天和当前时段，右侧随心记列出待办](assets/desktop.png)

## 从记下来到安排好

- **一眼看清本周。** 七天横向排开，每天分为上午、下午、晚上和备注。今天整列有青绿色边框，当前时段另有淡色底纹。
- **一句话排进周表。** 在速记栏输入日常说法，Week记 会在本机识别日期和时间。点识别结果可修改，按 Enter 添加。
- **随手写，随手勾。** 在随心记里另起一行输入「12.28 交论文」，日期前会自动出现复选框。勾选后整行变淡并划掉，普通笔记仍可自由编辑。

| 在速记栏输入 | Week记 会怎么安排 |
| --- | --- |
| 明天下午两点到四点上课 | 放到明天下午，标注 14:00–16:00 |
| 这个月25号晚上聚会 | 放到本月 25 日晚上，具体时间留空 |
| 后天或者周五去医院 | 列出两个日期供你选择 |
| 买牛奶 | 先放进待办，等确定日期后再安排 |

## 快速上手

1. [下载便携版](https://github.com/gy4jjtzd58-dot/weekji/raw/refs/heads/main/downloads/WeekJi-Offline-1.8-Windows.zip)，完整解压后运行 `WeekJi\App\WeekJi.exe`。
2. 点击窗口，按 `Ctrl + K` 开始速记。也可以双击周表里上午、下午或晚上的空白格，直接新建任务。
3. 时间下拉框每半小时一档，也能手动输入任意分钟。在时间框里输入 `12.30` 或 `1230` 都会识别为 `12:30`。

<img src="assets/new-task.png" alt="新建任务窗口，可选择日期、时段和起止时间" width="520">

## 更多实用功能

| 功能 | 用法 |
| --- | --- |
| 拖拽调整日期和顺序 | 按住任务名称拖到其他日期或时段，在同一格内上下拖动即可排序。 |
| 任务完成率统计 | 左上角圆环显示本周完成比例，点击查看该周任务清单。 |
| 自动适应壁纸明暗 | 点击周表左上角的 ◐，选择自动适应，文字和边框会跟随背景亮度调整。 |
| 快捷键隐藏与唤起 | 默认使用 `Ctrl + D`，可在托盘菜单「显隐快捷键」中更换或关闭。 |

<details>
<summary>常用操作与退出方式</summary>

| 操作 | 方法 |
| --- | --- |
| 修改周任务 | 单击任务名称，按 Enter 保存，按 Esc 取消 |
| 删除周任务 | 清空名称后按 Enter 直接删除，无需确认 |
| 保存随心记 | 自动保存，也可按 `Ctrl + S` 立即保存 |
| 退出应用 | 右上角 × 收起到托盘，右键托盘图标选择「退出」 |

</details>

<details>
<summary>数据备份与版本升级</summary>

周任务、随心记和个人设置保存在 `WeekJi\Data` 中。升级前从托盘退出应用，备份整个 `Data` 文件夹，再用新版 `App` 文件夹替换旧版同名文件夹，保留原有 `Data`。

</details>

<details>
<summary>从源码构建</summary>

在装有 .NET Framework 4.x 的 Windows 10/11 上，从仓库根目录打开 PowerShell，运行以下命令。构建脚本会自动执行本地测试。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build.ps1
.\dist\WeekJi\App\WeekJi.exe --week
```

</details>
