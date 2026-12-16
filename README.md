# 实时工资 · TodayPayWidget

Windows 桌面上的迷你计薪器。按日薪、时薪或月薪估算今天已经赚了多少，展开后还能看计薪时长、当日进度和累积收入。

**[下载 Windows 单文件版](https://github.com/MaxEnergy666/TodayPayWidget/releases/latest/download/TodayPayWidget.exe)**　·　[完整 ZIP 与更新说明](https://github.com/MaxEnergy666/TodayPayWidget/releases/latest)　·　[安装和首次设置](#安装和首次设置)　·　[操作速查](#操作速查)

## 功能演示

| 完整窗口 | 迷你悬浮窗 |
| :---: | :---: |
| <img src="outputs/完整窗口示例.png" width="364" alt="完整窗口显示今日已赚、当日进度和累积已赚"> | <img src="outputs/mini-demo.gif" width="280" alt="金额从 99 元滚到 101 元，随后拖动边缘等比例放大窗口"> |
| 查看今日与累积收入 | 金额滚动与窗口缩放 |

演示采用 **320 元日薪，每天计薪 8 小时**。计薪满 2 小时 28 分 30 秒时，今日已赚 99 元。再过 3 分钟，金额变为 101 元。动图省略了等待时间。

- **按需刷新**　每 3 分钟自动更新金额。单击金额可立即重算，下一次自动更新仍按原计划进行。仅变化的数字向下滚动，约 2 秒后减速停稳。
- **灵活计薪**　可设置工作日、上下班时间和不计薪的休息时段，支持跨夜班次。月薪模式按填写的每月计薪天数折算。
- **累积已赚**　可选择入职至今、本月或本年。入职至今支持填写期初金额。历史收入按当前工资和作息重新估算，调薪或更改工作日也会影响此前的估算。
- **自由缩放**　拖动迷你窗边缘或四角，窗口、数字和图标会一起缩放，范围为 60%～300%。可在设置中调整 0%～90% 的透明度。

## 安装和首次设置

适用于安装了 .NET Framework 4.8 的 Windows 10 或 Windows 11。程序是单文件版，无需安装向导。

1. [下载单文件版 TodayPayWidget.exe](https://github.com/MaxEnergy666/TodayPayWidget/releases/latest/download/TodayPayWidget.exe)，或在 [最新版本](https://github.com/MaxEnergy666/TodayPayWidget/releases/latest) 的 **Assets** 中下载 Windows ZIP 包并解压。
2. 将程序放在愿意长期保留的位置，在 Windows 资源管理器中双击 `TodayPayWidget.exe` 或解压后的 `实时工资.exe`。首次启动会在桌面右下角显示带“示例”标记的迷你窗。
3. 点击金额右侧的展开图标，再点齿轮打开 **计薪设置**。选择计薪方式，填写工资、工作日和作息。需要累积收入时，再设置入职日期和累积周期。
4. 点击 **保存并应用**。如果希望每次登录 Windows 时自动显示迷你窗，可在同一页面开启 **开机自启动**。

### 从 ChatGPT、Codex 或开发工具的终端启动

有些工具在退出或更新时会一并关闭从终端启动的程序。需要从这类终端启动时，下载 Windows ZIP 包，解压后在该目录的 PowerShell 中运行 `.\Start-Widget.ps1`。脚本会请 Windows 资源管理器打开同目录的程序，已运行的悬浮窗会保留原来的显示或隐藏状态。

如果当前实例是从受管理的终端直接启动的，先在完整窗口右上角点 **×** 退出一次，再通过脚本或资源管理器启动。日常双击运行和 Windows 登录自启动都无需运行脚本。

<details>
<summary>查看计薪设置示例</summary>

<img src="outputs/settings.png" width="378" alt="日薪、作息、累积周期、悬浮窗透明度和开机自启动设置">

</details>

## 操作速查

| 操作 | 效果 |
| --- | --- |
| 单击今日金额或累积金额 | 立即计算当前已赚金额 |
| 点击“累积已赚”文字 | 打开累积收入设置 |
| 双击金额或点击展开、收起图标 | 切换迷你窗与完整窗口 |
| 拖动窗口中间，右键单击窗口 | 移动窗口，或回到屏幕右下角 |
| 拖动迷你窗边缘，双击边缘 | 调整大小，或恢复默认大小 |
| 拖动缩放时按 `Esc` | 取消本次缩放 |
| `Ctrl` + `,` | 悬浮窗有焦点时打开设置 |
| `F9` | 单独隐藏或恢复工资窗口及其设置 |
| `F8` | 配合“拾词”同步显隐。未检测到拾词时，切换工资窗口显隐 |

隐藏期间仍按时间计薪。要完全退出，请展开窗口并点击右上角的 **×**。

## 本机数据和卸载

工资和作息保存在 `%LOCALAPPDATA%\TodayPayWidget\settings.xml`，迷你窗大小保存在同一目录的 `settings.mini.xml`。程序离线计算，分享程序时无需附带这两个文件。

卸载前先关闭开机自启动并保存，然后退出程序，删除下载的程序和可选的启动脚本。如需保留配置供下次使用，保留上述设置文件即可。

## 从源码构建

项目使用 C#、WPF 和 .NET Framework。源码、界面资源和测试在 [work](work/) 目录中。使用 64 位 Windows，在仓库根目录打开 PowerShell，每次按需运行一条命令。

```powershell
# 构建单文件程序，输出到 outputs 目录
.\work\build.ps1 -Release

# 通过 Windows 资源管理器启动，避免开发工具退出或更新时把悬浮窗一同关闭
.\work\Start-Widget.ps1 -Path .\outputs\实时工资.exe

# 运行计薪逻辑和桌面界面测试
.\work\build.ps1 -Test

# 使用示例数据重新生成 README 截图和动图
.\work\build.ps1 -Demo
```

界面测试需要 Windows 桌面环境。若已有“实时工资”实例在运行，测试会跳过全局快捷键注册，以免和正在运行的程序冲突。
