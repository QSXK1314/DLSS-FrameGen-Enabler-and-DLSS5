# DFGE · DLSS 5 / 多帧生成开启工具

一款用于在 Windows 上开启 **DLSS 5、多帧生成（Frame Generation）、Smooth Motion 与 HSF 帧生成**的桌面工具。基于 WebView2 + WebUI 界面，支持 RTX 20 / 30 / 40 / 50，覆盖 DX9 / DX11 / DX12 / Vulkan。

A Windows desktop tool for enabling **DLSS 5, Frame Generation, Smooth Motion and HSF frame generation**, built with WebView2 + WebUI. Supports RTX 20 / 30 / 40 / 50 across DX9 / DX11 / DX12 / Vulkan.

## 下载 / Download

稳定版 V1.60 是基于 **V1.57 完整包**制作的增量更新包：先下载并解压 V1.57 完整包，再把 V1.60 增量包解压覆盖到安装根目录即可。测试版 V1.81 是基于 **V1.77.1 完整包**制作的增量更新包，先装基线再覆盖。两个通道的文件**不要互相覆盖**。

Stable V1.60 is an incremental update based on the **V1.57 full package**: download and extract V1.57 first, then extract V1.60 over the install root. Beta V1.81 is an incremental update based on the **V1.77.1 full package**. Do not mix files from the two channels.

| 通道 / Channel | 版本 | 安装包 | 大小 | 下载 |
| --- | --- | --- | --- | --- |
| 稳定版增量包 / Stable update | V1.60（基于 V1.57） | `DFGE-V1.60.zip` | 81.5 MB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.60/DFGE-V1.60.zip) |
| 稳定版基线完整包 / Stable base full | V1.57 | `DFGE-V1.57.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.57/DFGE-V1.57.zip) |
| 测试版增量包 / Beta update | V1.81-Beta（基于 V1.77.1） | `DFGE-V1.81.Beta.zip` | 91.2 MB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.81-beta/DFGE-V1.81.Beta.zip) |
| 测试版基线完整包 / Beta base full | V1.77.1-beta | `DFGE-V1.77.1.Beta.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.77.1-beta/DFGE-V1.77.1.Beta.zip) |

- 官网 / Website：https://qsxk1314.github.io/DLSS-FrameGen-Enabler-and-DLSS5/
- 全部版本 / All releases：https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases
- 国内下载慢可以用官网上的 GitProxy / GH-Proxy 加速链接。

校验值 / Checksums：

```text
DFGE-V1.60.zip          SHA-256 02c0d24aff43e7a63c7e057fbc7eeaafae2c52f0cad49a88d45b4a2c748d3ea4
DFGE-V1.57.zip          SHA-256 f4cf73fb54b3ac8acd9045ed3b0f51fcb4f8b68be6d6903f9bec0180757bc452
DFGE-V1.77.1.Beta.zip   SHA-256 3017cb08698291837635acbc54f6c4a61a48eae6416b022376b0a86eede70e78
DFGE-V1.81.Beta.zip     SHA-256 123c0adb4726b7ce18b20c7a1ca978240cc91e7968bfbf8d71d9dc1a5afb9158
```

## 版本信息 / Version Info

- 当前稳定版 / Current stable：**V1.60.0.0**（源码分支 `master`，增量基线 V1.57）
- 当前测试版 / Current beta：**V1.81.0.0**（源码分支 `beta`）
- 主程序 / Main executable：稳定版源码编译产物为 `WebUI.exe`；完整包外层启动器为 `DFGE.exe`，内层 `DLSS5+MFG Enable\WebUI.exe`
- 更新通道 / Update channel：正式版 `version.json`
- 稳定版 V1.60 已同步测试版 V1.81 的可用组件与功能；Smooth Motion、外置捕获保留 Beta / 实验性标识。

## V1.60 更新内容 / V1.60 Changelog

1. **组件同步 / Component sync**
   HSF 升级到 0.13（简体中文 / 官方英文），MFG-Unlocker 升级到 1.8.1；HSF 内置 Reflex 2 Frame Warp（BETA，`nvngx_latewarp.dll`，仅 64 位 DX12）。
   Syncs HSF 0.13 (Simplified Chinese / official English) and MFG-Unlocker 1.8.1; HSF bundles Reflex 2 Frame Warp (BETA, `nvngx_latewarp.dll`, 64-bit DX12 only).

2. **多帧生成与标签 / MFG and badges**
   「多帧生成」按钮对全部游戏开放，封面与列表显示原生「多帧生成 / DLSS」绿色标签；主页封面与列表同步显示已安装的 Smooth Motion / HSF 标签；游戏库扫描只收录已安装游戏（Steam 按 appmanifest `StateFlags` 判断并跳过 Spacewar）。
   The Frame Generation button is available for every game; covers and list rows show native MFG / DLSS green badges and installed Smooth Motion / HSF badges. Library scan now only includes installed games (Steam checks appmanifest `StateFlags` and skips Spacewar).

3. **HSF LaunchPad 导入 / HSF LaunchPad import**
   安装 LaunchPad 时可选择在线下载或导入本地文件（iMMERSE ZIP 或 `MartysMods_LAUNCHPAD.fx`），本地文件会先按官方 SHA-256 核对全部必需文件，通过后自动安装。
   Installing LaunchPad now offers an online download or a local file import (iMMERSE ZIP or `MartysMods_LAUNCHPAD.fx`); local files are verified against all required official SHA-256 hashes before installation.

4. **下载器改进 / Downloader**
   多线程分段 Range 下载（最多 6 连接）、GitHub 与镜像节点自动测速和失败回退、断点续传、下载代理设置以及 SHA-256 校验。
   Multi-threaded segmented Range downloads (up to 6 connections), GitHub/mirror speed testing and fallback, resume support, a download proxy setting and SHA-256 verification.

5. **2077 帧生成修复 / Cyberpunk 2077 fix**
   修复先安装多帧生成补丁后《赛博朋克2077》游戏内 NVIDIA 帧生成选项消失、只剩 AMD FSR 的问题：2077 按原生帧生成游戏处理，只部署 MFGUnlocker 单个 DLL 并使用 `xinput9_1_0.dll` 代理，同时清理旧版 `RTXMFG-Streamline` 与误覆盖的 `nvngx` 文件。
   Fixes Cyberpunk 2077 losing the in-game NVIDIA Frame Generation option after installing MFG first: 2077 is treated as a native Frame Generation title, gets a single MFGUnlocker DLL under the `xinput9_1_0.dll` proxy name, and stale `RTXMFG-Streamline` / overwritten `nvngx` files are cleaned up.

6. **一键修复显卡选项 / Repair Graphics Options**
   首批支持《赛博朋克2077》和《巫师3：狂猎 重制版》：在游戏卡片右键菜单执行，自动备份并重置玩家设置、还原 DFGE 补丁并移走残留覆盖 DLL，不影响存档。巫师3重制版优先识别 `bin\x64_dx12\witcher3.exe` 并使用 `winmm.dll` 代理。
   First supports Cyberpunk 2077 and The Witcher 3 Remastered: run from the game card context menu to back up and reset player settings, restore DFGE patches and move leftover proxy DLLs without touching saves. The Witcher 3 Remastered prefers `bin\x64_dx12\witcher3.exe` and the `winmm.dll` proxy.

7. **安全与还原 / Safety and restore**
   安装 MFG 前检测 Smooth Motion 冲突并提示，已开启 MFG 时禁止再开 Smooth Motion；还原会重试清理占用文件并完整删除新增补丁与 `RTXMFG-Streamline` / `MFG-Unlocker` 目录。
   MFG installation checks for Smooth Motion conflicts first, and Smooth Motion cannot be enabled while MFG is active; restore retries locked files and fully removes added patch files plus `RTXMFG-Streamline` / `MFG-Unlocker` folders.

## 功能特性 / Features

### 多帧生成 / Frame Generation
- RTX 20/30/40/50 统一安装流程；MFG-Unlocker 1.8.1 按官方包结构部署。
- 原生多帧生成游戏只放一个 MFGUnlocker 代理 DLL（2077 使用 `xinput9_1_0.dll`），其余游戏按官方结构安装完整文件。
- RTX 40 系经典模式与高级模式；高级模式可选 MFG 或 SM86。
- 封面与列表显示原生「多帧生成 / DLSS」绿色标签与已安装的 Smooth Motion / HSF 标签。
- 右键菜单提供「一键修复显卡选项」（2077 / 巫师3重制版）。

### DLSS5 / GITC DLSS5
- GITC DLSS5 2.1.0（唯一版本），修复与 MFG 的钩子冲突、Streamline 启动崩溃和 NR judder。
- 支持 DX11/DX12 游戏、RE 引擎、DX9 32/64 位与燕云十六声。
- AMD 显卡不再由本软件直接安装补丁；检测到 A 卡时显示 NeuralHub v0.8.0 操作指引。

### Smooth Motion（Beta）
- 为不支持原生帧生成的游戏提供 AI 插帧。
- RTX 40/50 使用官方驱动能力；RTX 20/30 使用内置 Smooth Motion Mod。
- 支持逐游戏开关、API 选择、状态检测与日志查看。

### HSF 帧生成
- 在 HSF 页面按游戏一键安装 / 还原 ReShade 6.8 add-on + HSF 0.13。
- 中文界面安装简体中文 add-on + HSF-Font；英文界面安装 HSF 0.13 原版。
- HSF 支持 Reflex 2 Frame Warp（BETA，`nvngx_latewarp.dll`），旧版安装可在卡片上一键补齐。
- Vulkan / DX11 / 无 DLSS 的 DX12 游戏可安装 iMMERSE LaunchPad：支持在线下载或导入本地文件并校验 SHA-256。
- RTX 20/30/40 可一键把 MFG-Unlocker 1.8.1 放入 `HSF_streamline\mods`，解锁 3X-6X。

### 外置捕获（实验性）
- 不向游戏目录写文件，使用 Windows Graphics Capture 捕获窗口。
- 内置 OptiCaptureHost 2.12.00 + OptiScaler，支持 F5Low / XeFG / DLSSG / FSR3-4 等帧生成模式。
- 仅支持窗口化 / 无边框，最高 6X；游戏内 `Ctrl+Shift+F9` 可隐藏 / 恢复覆盖层。

### WebUI 与其他功能
- WebView2 前端界面，深浅色、卡片/列表模式、右键菜单、设置与关于页。
- 游戏库扫描只识别已安装游戏（Steam / Epic），支持手动添加、进程检测、配置名修改、备注标签。
- 一键开启 / 还原、备份管理、补丁排错、日志导出。
- 内置下载器支持分段下载、镜像回退、断点续传、代理与 SHA-256 校验。
- 中英文切换、自动检查更新、独立更新安装器。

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

### 自包含单文件发布 / Self-contained single-file publish
```powershell
dotnet publish .\WebUI稳定版.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:SkipPatchesCopy=true `
  -p:DebugType=None -p:DebugSymbols=false
```

发布输出中的 `WebUI.exe` 需要与 `wwwroot`、`Patches`、`CaptureHost` 保持同级目录结构。V1.60 增量包只包含相对 V1.57 变更的程序、前端与补丁文件，覆盖到稳定版安装根目录即可。
The published `WebUI.exe` expects `wwwroot`, `Patches` and `CaptureHost` beside it. The V1.60 incremental package only carries files changed since V1.57 and is extracted over the existing stable install root.

## 项目结构 / Project Structure

```text
WebUI稳定版编译/
├── Models/              # 数据模型 / Data models
├── Services/            # 补丁、扫描、Smooth Motion、HSF、捕获、下载、修复 / Services
├── Patches/             # HSF、Smooth Motion 等组件 / Component assets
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

仓库说明 / Repo notes：GitHub `master` 分支同时存放稳定版源码、`docs/index.html` 官网页面与小体积组件；`CaptureHost/` 捕获引擎、多帧生成 / GITC / SM86 等上百 MB 的补丁二进制不随源码提交，放在发布包里分发。

## 使用提醒 / Usage Notes

- 先在游戏内开启 DLSS / 帧生成相关选项，再关闭游戏，最后安装补丁。
- 安装或还原前建议备份游戏文件；使用前完全退出游戏。
- SM86 与 MFG 只能二选一；切换前先还原当前方案。
- 已开启 MFG 时不要同时开启 Smooth Motion；安装/画面异常可先用右键「一键修复显卡选项」。
- HSF 0.13 建议使用干净配置：安装器会重写 HSF.ini。
- 外置捕获仍为实验性；部分反作弊游戏可能仍会判定风险，在线游戏请先确认。
- Smooth Motion 仍为 Beta；RTX 20/30 的补丁兼容性以实际游戏测试为准。
- Source 1 DX9 游戏的 ReShade / HSF 会自动装到 `bin`；如果卡片显示旧版根目录安装，先还原再重新安装。
- 米哈游系列游戏因反作弊较严，暂不适配。
- 本软件不再直接为 AMD 显卡安装补丁；A 卡用户请按软件内 NeuralHub 指引操作。

## 致谢 / Credits

- Universal RTX 40 MFG Unlock（社区版）
- MFG-Unlocker 1.8.1（Michael Robles / dashdogy，MIT License）
- HSF 0.13（Capt-Hunter，PolyForm Noncommercial License 1.0.0）
- iMMERSE LaunchPad（Pascal Gilcher / Marty McFly，按原作者许可从官方 GitHub 下载或由用户本地导入，不随本软件分发）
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