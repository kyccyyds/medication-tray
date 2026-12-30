<p align="center">
  <img src="docs/preview/cover.png" width="100%" alt="MedicationTray 吃药记录 · 首次启动引导、今日记录主界面与设置编辑">
</p>

<p align="center"><strong>把每天要吃的药，安放在右下角托盘里。</strong></p>
<p align="center">
  <a href="https://github.com/kyccyyds/medication-tray/releases/latest/download/medication-tray-win.zip"><strong>下载 Windows 版 ↓</strong></a>　 · 　
  <a href="#想快速部署把下面这段话发给你的-ai"><strong>AI 快速部署</strong></a>　 · 　
  <a href="#界面预览">界面预览</a>　 · 　
  <a href="#快速开始">快速开始</a>　 · 　
  <a href="#从源码构建">从源码构建</a>　 · 　
  <a href="#数据与命令行参数">数据与参数</a>　 · 　
  <a href="#许可证">AGPL v3</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-246653?style=flat-square" alt="Windows 10/11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8%20(Built--in)-1e5646?style=flat-square" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/Zero%20Deps-~320%20KB-375c4b?style=flat-square" alt="Zero Dependencies">
  <img src="https://img.shields.io/badge/Local%20Only-No%20Telemetry-52665e?style=flat-square" alt="Local Only">
  <img src="https://img.shields.io/badge/License-AGPL--3.0--only-246653?style=flat-square" alt="AGPL-3.0-only">
</p>

## 想快速部署？把下面这段话发给你的 AI

推荐用 **Codex / Claude Code / Antigravity 等能运行本机 PowerShell 的 AI 助手**。确认好下面三项，就可以展开提示词直接发给它。

| 准备项 | 你需要做的事 |
| --- | --- |
| **01　系统环境** | Windows 10 / 11 电脑（系统自带 `.NET Framework 4.8`，通常无需额外安装运行库）。 |
| **02　安装目录** | 选一个固定、路径不带引号且尽量简短的目录，例如 `D:\Tools\吃药记录`。开启「开机自启」后请勿随意移动目录。 |
| **03　开机自启** | 想好填 `稍后我自己选`、`开启` 或 `暂不开启`。不确定就填 `稍后我自己选`，首次启动弹窗里再点。 |

如果你更想从源码自己编一份而不是下载预编译包，也可以直接对 AI 补一句：「优先从源码用 `生成.ps1` 在本地编译」。

> [!WARNING]
> **发送前先改第一行的安装目录和开机自启偏好。** 安装路径不要包含双引号 `"`。不要把个人健康档案、账号密码或无关本地文件发进聊天里。
>
> **填写示例**　请将 MedicationTray（吃药记录）部署到「D:\Tools\吃药记录」，开机自启设为「稍后我自己选」。

<details>
<summary><strong>展开部署提示词</strong>　复制代码框中的完整内容，填好第一行后发给你的 AI</summary>

```text
请将 MedicationTray（吃药记录）部署到「填写安装目录」，开机自启设为「填写：稍后我自己选 / 开启 / 暂不开启」。
项目地址为 https://github.com/kyccyyds/medication-tray

先检查第一行。如果有空项、未替换的占位符或示例路径 D:\Tools\吃药记录 且我未明确确认，
请先问我，确认前不要下载、修改注册表或移动现有文件。

1. 检查当前系统为 Windows 且具备 .NET Framework 4.8（查看 %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
   或注册表版本）。检查目标目录是否已存在旧版程序、是否有正在运行的「吃药记录」进程，以及
   %LOCALAPPDATA%\MedicationTray 中是否已有历史数据文件（tracker.json、startup-preference.txt）。
2. 区分新装和升级。如果 %LOCALAPPDATA%\MedicationTray 已有数据，先备份到目标目录外并完整保留
   药品列表、今日次数和开机自启偏好；绝不要清空、重置或用示例数据覆盖。
   如检测到旧版正在运行，先执行「旧版路径\吃药记录.exe --exit」尝试优雅退出；若未能退出，
   请提示我右键托盘图标选择「退出」，不要强杀后再覆盖。
3. 阅读最新正式 Release 页面与说明。优先下载 medication-tray-win.zip 并核对 Release 提供的
   SHA-256 校验值，解压到目标目录（确保目标目录同时包含 吃药记录.exe 和 吃药记录.exe.config）。
   如果无法下载预编译包或我要求本地编译，请先 git clone 上述仓库到临时目录，确认源码无误后运行
   powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\生成.ps1，
   再将生成的 吃药记录.exe、吃药记录.exe.config 和 使用说明.md 复制到目标目录，并清理临时目录。
4. 遵守我在第一行填写的开机自启偏好。填「稍后我自己选」时不要提前写入 startup-preference.txt
   或 HKCU\Software\Microsoft\Windows\CurrentVersion\Run 注册表项，留给首次启动窗口由我决定；
   只有在用户明确同意开启或关闭时才按程序规范设置，且确认目标 exe 路径不含引号且命令行总长度不超过 260 字符。
5. 如需自检运行与退出流程，请使用临时目录配合环境变量 MEDICATION_TRAY_DATA_DIR 做隔离测试，
   验证完成后用 --exit 退出测试实例并删除临时目录，切勿向真实数据目录写入测试记录。
6. 启动正式程序「目标目录\吃药记录.exe --show」，确认进程存活且未报错。若任务栏右下角未直接显示胶囊图标，
   提醒我点开隐藏图标箭头（^）并把胶囊图标拖到箭头右侧的任务栏区域。
7. 最后向我汇报：安装目录、版本号、来源（Release 校验结果或本地源码编译）、是否发现并备份了旧数据、
   开机自启状态、当前运行状态、卸载/回退方法，以及仍需我自行处理的事项（如调整个人药品清单、
   固定托盘图标、决定是否开机自启）。
```

</details>

## 界面预览

### 轻量清晰，点开即记

主界面常驻系统托盘，左键点一下胶囊图标弹出在任务栏上方，点窗口外或按 `Esc` 自动收起。达标药品自动切换为柔和的「吃完啦」状态，点错了随时点底部「撤销上次记录」。

![今日记录与设置编辑界面预览](docs/preview/overview.png)

<sub>以上为 吃药记录（MedicationTray）实际 Windows 界面截图（150% DPI），使用维生素等通用示例数据；程序本身不联网，所有记录仅存本机。</sub>

<details>
<summary><strong>展开新增药品与首次启动界面</strong>　查看用量单位、服用时段与托盘图标拖拽引导</summary>

![新增药品与首次启动界面预览](docs/preview/details.png)

</details>

| 想做什么 | 在哪里操作 |
| --- | --- |
| 记录一次服药 | 左键点击托盘胶囊图标，在对应药品右侧点「记一次」。 |
| 撤销刚刚的误触 | 点击主界面底部的「撤销上次记录」。 |
| 新增、编辑或移除药品 | 点击右上角齿轮进入「设置」，修改药名、每日次数、今日已吃次数、每次用量（片 / 粒）和服用时段。 |
| 开关开机自启 | 在首次启动窗口选择，或随时在「设置」顶部勾选 / 取消「开机自启」。 |
| 把图标固定到任务栏 | 在「设置」点击「怎么拖图标？」查看引导步骤。 |
| 彻底退出程序 | 右键点击托盘胶囊图标，选择「退出」。 |

## 功能特点

- **极简轻量，零外部依赖** — 纯 C# + WinForms 编写，直接用 Windows 自带的 `.NET Framework 4.8` 编译，生成的单程序仅约 320 KB，无需安装额外运行时。
- **跨天自动归零** — 按电脑本地日期换天后自动把今日次数归零并保留药品配置；电脑休眠或关机跨夜后恢复使用时也会同步刷新到当天。
- **原子写入，不易丢数据** — 每次记录与设置修改都通过临时文件写入并刷盘后原子替换，避免异常断电或崩溃导致记录文件损坏。
- **单实例 + 高分屏清晰** — 启用 `PerMonitorV2` 高 DPI 感知，重复启动时只会唤起已有窗口，不会堆积多个托盘图标。
- **灵活的用量与时段** — 每次用量可留空，填写时支持小数和「片 / 粒」单位；服用时段支持多选「早 / 中 / 晚」，或单独选「随时」。
- **100% 本地隐私** — 无联网请求、无后台服务、无云端账号，所有记录只保存在本机 `%LOCALAPPDATA%\MedicationTray`。

> [!NOTE]
> 源码内置的首次启动默认清单已脱敏为「维生素 C、维生素 D3、复合维生素、钙片」四项通用示例。打开后可以在右上角齿轮「设置」里自由删除或换成你自己的药品。

## 快速开始

1. 前往 [最新发布页（Releases）](https://github.com/kyccyyds/medication-tray/releases/latest) 下载 `medication-tray-win.zip`（建议核对附带的 SHA-256）。
2. 将压缩包解压到一个固定目录（如 `D:\Tools\吃药记录`），确保 `吃药记录.exe` 和 `吃药记录.exe.config` 在同一文件夹内。
3. 双击 `吃药记录.exe` 启动，按首次启动提示选择是否开启「开机自启」。
4. 如果胶囊图标藏在任务栏右下角的上箭头（`^`）里，点开箭头，按住胶囊图标拖到箭头右侧的任务栏区域后松开，之后单击即可快速记录。详见 [Microsoft 的任务栏自定义说明](https://support.microsoft.com/en-us/windows/experience/personalization/customize-the-taskbar-in-windows)。

## 从源码构建

仓库只提交源代码与构建脚本，不提交编译后的二进制文件。Windows 10 / 11 自带所需编译器（`csc.exe`），无需安装 Visual Studio 或 .NET SDK：

```powershell
git clone https://github.com/kyccyyds/medication-tray.git
cd medication-tray
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\生成.ps1
```

运行成功后会在当前目录生成 `吃药记录.exe` 和配套的 `吃药记录.exe.config`。如需自定义输出文件名，可传入 `-OutputName`，例如：

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\生成.ps1 -OutputName MedicationTray
```

重新编译覆盖前，请先右键托盘图标选择「退出」（或在命令行执行 `.\吃药记录.exe --exit`）。

## 数据与命令行参数

程序默认把数据保存在 `%LOCALAPPDATA%\MedicationTray`（可通过环境变量覆盖）：

| 文件 / 参数 | 说明 |
| --- | --- |
| `tracker.json` | 药品列表、当日日期、今日已吃次数及最近一次可撤销记录 ID。 |
| `startup-preference.txt` | 首次启动与开机自启偏好标记（`1` 开启 / `0` 暂不开启）。 |
| `--show` | 启动并立即展开记录窗口；若程序已在运行，则唤起已有窗口。 |
| `--exit` | 优雅通知正在运行的实例退出（对应当前数据目录）。 |
| `MEDICATION_TRAY_DATA_DIR` | 可选环境变量。指定自定义数据目录，适合测试或便携运行（设置后会跳过 Windows 开机自启注册表读写）。 |

### 目录结构

| 文件 | 作用 |
| --- | --- |
| `Program.cs` | 入口、单实例互斥锁、数据目录与 `--show` / `--exit` 控制。 |
| `TrayHost.cs` | 托盘图标、右键菜单、跨线程唤起与退出生命周期管理。 |
| `Tracker.cs` | 药品与今日记录模型、跨天归零、校验与原子 JSON 持久化。 |
| `TrackerWindow.cs` | 无边框圆角弹出窗口，涵盖主界面、设置、新增、删除确认、首次启动与拖拽提示页。 |
| `StartupPreferences.cs` | 开机自启偏好文件与 `HKCU\...\Run` 注册表事务化读写。 |
| `app.config` / `app.manifest` | `.NET Framework 4.8` 运行时配置与 `PerMonitorV2` DPI / 通用控件清单。 |
| `app.ico` | 应用与任务栏托盘胶囊图标。 |
| `生成.ps1` | 调用系统自带 `csc.exe` 的一键构建脚本。 |
| `使用说明.md` | 随 Release 压缩包附带的离线精简说明。 |

## 常见问题

<details>
<summary><strong>Windows Defender / SmartScreen 弹出「未知发布者」提示怎么办？</strong></summary>

开源个人小工具未购买商业代码签名证书。你可以点击「更多信息 → 仍要运行」，也可以核对 Release 页面的 SHA-256，或者直接按上方[从源码构建](#从源码构建)步骤在自己电脑上用系统自带编译器生成 exe。

</details>

<details>
<summary><strong>开启「开机自启」后移动了文件夹怎么办？</strong></summary>

移动前先在「设置」里取消勾选「开机自启」；移到新位置启动后再重新勾选，程序会自动把注册表项更新到新路径。

</details>

<details>
<summary><strong>怎么备份、迁移或彻底卸载？</strong></summary>

- **备份 / 迁移**：直接复制 `%LOCALAPPDATA%\MedicationTray\tracker.json` 到新电脑同位置即可。
- **彻底卸载**：先在「设置」取消「开机自启」，右键托盘图标选择「退出」，再删除程序文件夹；如不再需要历史记录，一并删除 `%LOCALAPPDATA%\MedicationTray`。

</details>

## 许可证

Copyright © 2026 YKM

MedicationTray（吃药记录）采用 [GNU Affero 通用公共许可证第 3 版](LICENSE)（`AGPL-3.0-only`）。你可以自用、修改、分发，也可以收费。软件按现状提供，不附带任何担保。具体权利与义务以许可证全文为准。

- **分发修改版**时，请保留版权与许可声明，注明修改内容和日期，按同一协议许可受覆盖的作品，并按协议要求提供对应源码。
- **保护个人数据**。分享源码、构建包或截图时请使用示例药品，切勿打包真实的 `tracker.json` 或个人健康记录。

> [!IMPORTANT]
> 本工具仅用于日常服药次数打卡与个人提醒记录，不构成任何医疗建议、诊断或处方依据；具体用药与剂量请遵医嘱。

<p align="center"><a href="https://github.com/kyccyyds/medication-tray/releases/latest">最新发布</a> · <a href="#想快速部署把下面这段话发给你的-ai">AI 快速部署</a> · <a href="#界面预览">回看界面</a></p>
