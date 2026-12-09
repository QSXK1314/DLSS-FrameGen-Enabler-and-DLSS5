# DFGE · DLSS 5 / 多帧生成开启工具

一款用于在 Windows 上开启 **DLSS 5、多帧生成（Frame Generation）、Smooth Motion 与 HSF 帧生成**的桌面工具。基于 WebView2 + WebUI 界面，支持 RTX 20 / 30 / 40 / 50，覆盖 DX9 / DX11 / DX12 / Vulkan。

A Windows desktop tool for enabling **DLSS 5, Frame Generation, Smooth Motion and HSF frame generation**, built with WebView2 + WebUI. Supports RTX 20 / 30 / 40 / 50 across DX9 / DX11 / DX12 / Vulkan.

## 下载 / Download

两个通道都改成**完整包**：补丁、组件、第三方许可与源码清单一次给全，解压即用，不需要先下载基线包，也不需要再打增量包。两个通道的文件各自独立，**不要互相覆盖**。

| 通道 / Channel | 版本 | 安装包 | 大小 | 下载 |
| --- | --- | --- | --- | --- |
| 稳定版 / Stable | V1.57 | `DFGE-V1.57.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.57/DFGE-V1.57.zip) |
| 测试版 / Beta | V1.77.1 | `DFGE-V1.77.1.Beta.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.77.1-beta/DFGE-V1.77.1.Beta.zip) |

- 官网 / Website：https://qsxk1314.github.io/DLSS-FrameGen-Enabler-and-DLSS5/
- 全部版本 / All releases：https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases
- 国内下载慢可以用官网上的 GitProxy / GH-Proxy 加速链接。

校验值 / Checksums：

```text
DFGE-V1.57.zip          SHA-256 fa925d405737a8e2128ecd9faecdd8940be7db2f273fa3a5796769d3e4751780
DFGE-V1.77.1.Beta.zip   SHA-256 3017cb08698291837635acbc54f6c4a61a48eae6416b022376b0a86eede70e78
```

\* 稳定版与测试版都是 1.97 GB（2,119,742,629 / 2,119,746,406 字节），完整包内根目录是 `DLSS5+MFG Enable`、`DFGE.exe`、`Feedback.exe` 和 `使用说明(Instructions for Use).txt`。

## 版本信息 / Version Info

- 当前稳定版 / Current stable：**V1.57.0.0**（源码分支 `master`）
- 当前测试版 / Current beta：**V1.77.1.0**（源码分支 `beta`）
- 主程序 / Main executable：源码编译产物为 `WebUI.exe`，发布包中重命名为 `DFGE.exe`
- 更新通道 / Update channel：正式版 `version.json`
- 本版本已同步测试版 V1.77.1 可用组件与功能；Smooth Motion 保留 Beta 标识，外置捕获保留「实验性」标识。

## V1.57 更新内容 / V1.57 Changelog

1. **组件同步 / Component sync**
   同步测试版组件：MFG-Unlocker 1.7.3、HSF 0.10.1 简体中文、SM86 0.4.3-bugfix2、GITC DLSS5 2.1.0。
   Synced the beta component set: MFG-Unlocker 1.7.3, HSF 0.10.1 Simplified Chinese, SM86 0.4.3-bugfix2 and GITC DLSS5 2.1.0.

2. **HSF 0.10.1 / HSF 0.10.1**
   修复 Vulkan + RenoDX HDR 崩溃（RDR2），新增「叠加层移角」（OVERLAY CORNER）快捷键；重新编译 32/64 位简体中文 addon，并用 HSF-Font 修复 ReShade 6.8 / ImGui 1.92.5 下 OSD 与菜单中文方块。
   Fixes the Vulkan + RenoDX HDR crash (RDR2), adds the OVERLAY CORNER hotkey, rebuilds the 32/64-bit Simplified Chinese add-on and uses HSF-Font to fix Chinese boxes in the OSD and menus under ReShade 6.8 / ImGui 1.92.5.

3. **SM86 0.4.3-bugfix2 / SM86 0.4.3-bugfix2**
   修复 0.4.3-bugfix 的导入表回归、Windows 10 19045 + `Engine=XeSS` 的 root signature deserializer failed，以及 OptiScaler `.asi` 部署的 `load_error 182` / `No DLSSG Support`；配置页新增帧生成档位、光线重建模式和统一调试 HUD。
   Fixes the 0.4.3-bugfix import-table regression, Windows 10 19045 + `Engine=XeSS` root signature deserializer failures, and OptiScaler `.asi` deployment failing with `load_error 182` / `No DLSSG Support`. The config page adds frame-generation tier, ray-reconstruction mode and the unified Debug HUD.

4. **GITC DLSS5 2.1.0 / GITC DLSS5 2.1.0**
   只保留 2.1.0：修复与 MFG Unlocker 的钩子冲突（`0xBAD00007`）、Streamline 启动崩溃、After DLSS 一直等待和 Before Framegen 下 NR judder；可与 MFG 方案同时开启。
   Ships only 2.1.0: fixes the MFG Unlocker hook conflict (`0xBAD00007`), Streamline startup crashes, After DLSS waiting forever and NR judder at Before Framegen; it can run alongside MFG.

5. **安装与更新 / Install and update**
   新增安装路径识别、独立更新安装器和 HSF 安装目录选择；SM86 代理改为 SHA-256 识别，覆盖升级后切换代理和还原不再误判。
   Adds install-path detection, the standalone update installer and HSF install-folder selection; SM86 proxies now use SHA-256 detection so switching and restoring after an in-place upgrade no longer misjudge them.

6. **界面 / UI**
   统一白绿 / 黑绿主题，柔化弹窗遮罩、底部取消按钮和列表首项悬停高光；游戏卡片右侧「多帧生成」「DLSS5」「还原」按钮增加更明显的悬停高亮。
   Unified white-green / black-green themes, softer modal masks, cancel buttons and first-row hover highlights; game-card action buttons get stronger hover feedback.

7. **外置捕获（实验性）/ External capture (experimental)**
   帧生成 mod 新增「外置捕获（OptiCaptureHost）」入口：不向游戏目录写文件，用 Windows Graphics Capture 捕获窗口，再由内置 OptiCaptureHost 2.12.00 + OptiScaler 完成超分和多帧生成；仅支持窗口化 / 无边框，最高 6X。
   Adds an External Capture (OptiCaptureHost) entry under Frame Gen Mods. It writes nothing into the game folder, captures the window with Windows Graphics Capture and uses the bundled OptiCaptureHost 2.12.00 + OptiScaler for upscaling and frame generation; windowed / borderless only, up to 6X.

## V1.55 更新内容 / V1.55 Changelog

1. **稳定版版本更新 / Stable build version**
   版本号更新为 V1.55.0.0；界面、关于页和更新记录同步 V1.55 标识，保留 V1.40 起的全部稳定功能。
   Stable build version updated to V1.55.0.0; the UI, About page and changelog now show V1.55, keeping all stable features from V1.40.

## V1.40 更新内容 / V1.40 Changelog

1. **HSF 帧生成并入稳定版 / HSF frame generation**
   基于 ReShade add-on 捕获画面插帧，把游戏画面、深度和运动数据交给 NVIDIA DLSS-G，支持 DX9 / DX11 / DX12 / Vulkan，最高 6X；MFG-Unlocker 可在 HSF helper 的 mods 目录解锁 3X-6X。

2. **HSF 菜单语言 / HSF menu language**
   中文界面安装汉化版 add-on，英文界面安装 HSF 原版；「跟随软件语言」保持 HSF 菜单与软件界面一致，已安装游戏可以在卡片上切换。

3. **精确渲染 API 识别 / Accurate render API detection**
   读取 PE 普通导入表和延迟导入表，识别 DX9 / DX11 / DX12 / Vulkan / OpenGL；不再用 exe 位数或目录里是否有 `d3d9.dll` 猜测。

4. **Source 1 DX9 自动安装到 bin / Source 1 DX9 installs into bin**
   识别 `bin\engine.dll`、`materialsystem.dll`、`shaderapidx9/11.dll` 和 Source 游戏目录；Source 1 DX9 游戏自动把 ReShade / HSF 安装到 `bin`，卡片显示实际安装目录，并允许在安装前选择「自动识别 / 游戏根目录 / bin 子目录」。

5. **安装记录与旧版兼容 / Install record and legacy compatibility**
   `install.json` 新增 `InstallDir`；状态检测、安装、还原、LaunchPad、MFG-Unlocker 和 ReShade 代理检测统一使用记录目录。旧版根目录安装仍能还原。

## 功能特性 / Features

### 多帧生成 / Frame Generation
- RTX 20/30/40/50 统一安装流程。
- RTX 40 系经典模式与高级模式；高级模式可选 MFG 或 SM86。
- SM86 方案不替换游戏原文件，自带内核优化，可搭配 DLSS 超分 + XeSS 补帧。
- SM86 与 MFG 只能二选一开启。
- RE 引擎、赛博朋克 2077、老驱动分支保留。

### DLSS5 / GITC DLSS5
- GITC DLSS5 2.1.0（唯一版本），修复与 MFG 的钩子冲突、Streamline 启动崩溃和 NR judder。
- 支持 DX11/DX12 游戏、RE 引擎、DX9 32/64 位与燕云十六声。
- AMD 显卡不再由本软件直接安装补丁；检测到 A 卡时显示 NeuralHub v0.8.0 操作指引。

### Smooth Motion（Beta）
- 为不支持原生帧生成的游戏提供 AI 插帧。
- RTX 40/50 使用官方驱动能力；RTX 20/30 使用内置 Smooth Motion Mod。
- 支持逐游戏开关、API 选择、状态检测与日志查看。

### HSF 帧生成
- 在 HSF 页面按游戏一键安装 / 还原 ReShade 6.8 add-on + HSF 0.10.1。
- 中文界面安装简体中文 add-on + HSF-Font；英文界面安装 HSF 0.10.1 原版。
- Vulkan / DX11 / 无 DLSS 的 DX12 游戏可一键安装 iMMERSE LaunchPad 光流源。
- RTX 20/30/40 可一键把 MFG-Unlocker 1.7.3 放入 `HSF_streamline\mods`，解锁 3X-6X。

### 外置捕获（实验性）
- 不向游戏目录写文件，使用 Windows Graphics Capture 捕获窗口。
- 内置 OptiCaptureHost 2.12.00 + OptiScaler，支持 F5Low / XeFG / DLSSG / FSR3-4 等帧生成模式。
- 仅支持窗口化 / 无边框，最高 6X；游戏内 `Ctrl+Shift+F9` 可隐藏 / 恢复覆盖层。

### WebUI 与其他功能
- WebView2 前端界面，深浅色、卡片列表、右键菜单、设置与关于页。
- 游戏库扫描、手动添加游戏、进程检测、配置名修改、备注标签。
- 一键开启 / 还原、备份管理、补丁排错、日志导出。
- 安装路径识别、独立更新安装器、完整包直接覆盖安装。
- 中英文切换、自动检查更新、GitHub 下载与断点续传。

## 系统要求 / System Requirements

- Windows 10 1809 或更高版本，推荐 Windows 11。
- .NET 8 Runtime（或使用自包含发布）。
- Microsoft Edge WebView2 Runtime。
- Visual Studio 2022（仅编译需要）。

## 编译说明 / Build Instructions

### 直接编译 / Build
```powershell
dotnet build .\WebUI稳定版.csproj -c Release
```

### 自包含发布 / Self-contained publish
```powershell
dotnet publish .\WebUI稳定版.csproj -c Release -r win-x64 --self-contained true
```

发布输出中的 `WebUI.exe` 需要与 `wwwroot`、`Patches`、`CaptureHost` 保持同级目录结构；正式发布时会重命名为 `DFGE.exe` 并补上完整包里的补丁目录。
The published `WebUI.exe` expects `wwwroot`, `Patches` and `CaptureHost` beside it; release builds rename it to `DFGE.exe` and ship the full patch set.

## 项目结构 / Project Structure

```text
WebUI稳定版/
├── Models/              # 数据模型 / Data models
├── Services/            # 补丁、扫描、Smooth Motion、HSF、捕获、设置、翻译 / Services
├── Patches/             # HSF 与 Smooth Motion 组件 / HSF and Smooth Motion assets
├── wwwroot/             # HTML / CSS / JS / 图标 / WebUI frontend
├── Feedback/            # 反馈工具 / Feedback tool
├── Launcher/            # 启动器 / Launcher
├── App.cs               # 应用入口 / App entry
├── MainForm.cs          # WinForms 主窗口与 WebView2 桥接 / Host and bridge
├── Program.cs
├── UpdateInstallerForm.cs
├── UpdateInstallService.cs
├── WebUI稳定版.csproj
└── app.ico
```

仓库说明 / Repo notes：GitHub 上只提交源码与 HSF、Smooth Motion 这类小体积组件；`CaptureHost/` 捕获引擎、多帧生成 / GITC / SM86 等上百 MB 的补丁二进制不随源码提交，直接从完整包里取。这样仓库能保持轻量，也避免第三方组件的重复分发。

## 使用提醒 / Usage Notes

- 先在游戏内开启 DLSS / 帧生成相关选项，再关闭游戏，最后安装补丁。
- 安装或还原前建议备份游戏文件。
- SM86 与 MFG 只能二选一；切换前先还原当前方案。
- HSF 0.10.1 建议使用干净配置：安装器会重写 HSF.ini，旧的 0.10 设置会被重置。
- 外置捕获仍为实验性；部分反作弊游戏可能仍会判定风险，在线游戏请先确认。
- Smooth Motion 仍为 Beta；RTX 20/30 的补丁兼容性以实际游戏测试为准。
- Source 1 DX9 游戏的 ReShade / HSF 会自动装到 `bin`；如果卡片显示旧版根目录安装，先还原再重新安装。
- 米哈游系列游戏因反作弊较严，暂不适配。
- 本软件不再直接为 AMD 显卡安装补丁；A 卡用户请按软件内 NeuralHub 指引操作。

## 致谢 / Credits

- Universal RTX 40 MFG Unlock（社区版）
- MFG-Unlocker 1.7.3（Michael Robles / dashdogy，MIT License）
- HSF 0.10.1（Capt-Hunter，PolyForm Noncommercial License 1.0.0）
- iMMERSE LaunchPad（Pascal Gilcher / Marty McFly，按原作者许可仅从官方 GitHub 下载，不随本软件分发）
- ReShade（Crosire）
- RE Framework / DLSS5 on RE（社区版）
- GITC DLSS5 2.1.0（ghostinthecamera）
- DLSSG for SM86 0.4.3-bugfix2（sdli1995、pipotoufikxyz-lgtm 及社区分支）
- Smooth Motion Mod（ItsAdeline / NVSmooth30；RTXMFG SmoothMotion-next 社区版）
- Magpie（大力喜鹊）

## 免责声明 / Disclaimer

本软件仅供学习交流使用，请勿用于商业用途。不建议在网游和带反作弊的游戏上使用；修改游戏文件可能导致封号，本软件概不负责。
This software is for learning and research only. Modifying game files may lead to bans in online or anti-cheat games; use at your own risk.

## 许可证 / License

MIT License
