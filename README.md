# DFGE WebUI 测试版 / DFGE WebUI Beta

一款基于 WebView2 + WebUI 界面的 DLSS5 / 多帧生成 / Smooth Motion 开启工具。

## 下载 / Download

测试版 V1.81 为**基于 V1.77.1 完整包的增量更新包**，需要先安装 V1.77.1 完整包再覆盖；稳定版仍为完整包，解压即用。两个通道的文件各自独立，不要互相覆盖。

| 通道 / Channel | 版本 | 安装包 | 大小 | 下载 |
| --- | --- | --- | --- | --- |
| 测试版 / Beta | V1.81 | `DFGE-V1.81.Beta.zip`（基于 V1.77.1 增量） | 91.19 MB（基于 V1.77.1 增量） | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.81-beta/DFGE-V1.81.Beta.zip) |
| 稳定版 / Stable | V1.57 | `DFGE-V1.57.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.57/DFGE-V1.57.zip) |

- 官网 / Website：https://qsxk1314.github.io/DLSS-FrameGen-Enabler-and-DLSS5/
- 全部版本 / All releases：https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases
- 校验值 / Checksum：`DFGE-V1.81.Beta.zip` SHA-256 `123C0ADB4726B7CE18B20C7A1CA978240CC91E7968BFBF8D71D9DC1A5AFB9158`

- 当前测试版 / Current beta version：**V1.81.0.0**
- 更新内容版本 / Changelog version：**V1.81（V1.80、V1.77.1、V1.77、V1.76、V1.75、V1.65 更新内容 + V1.63.2 历史）**
- 测试版源码分支 / Beta source branch：`beta`
- 稳定版源码分支 / Stable source branch：`master`
- 当前为测试版，功能和界面仍可能调整。

## V1.81 更新内容 / V1.81 Changelog

1. **版本号提升到 V1.81.0.0，整合 V1.80 与 2026-12-24 晚间更新**
   包含 V1.80 全部内容，以及下载器优化、2077 帧生成选项修复、一键修复显卡选项与巫师3重制版适配。同时提供基于 V1.77.1 完整包的增量更新包（GitHub Release 文件名 `DFGE-V1.81.Beta.zip`）。

2. **下载器优化**
   GitHub 下载新增多线程分段 Range（最多 6 连接）、镜像探测回退、`.part.meta` 断点续传、单流回退与手动代理设置，并统一做 SHA-256 校验，解决大型更新包下载过慢或中断的问题。

3. **修复《赛博朋克2077》开启 MFG 后游戏内 NVIDIA 帧生成选项消失**
   2077 现在固定按原生帧生成游戏处理，只部署单个 MFGUnlocker DLL，并按官方兼容表使用 `xinput9_1_0.dll`，不再覆盖 CET 的 `version.dll`；安装时自动清理旧版误装的 `RTXMFG-Streamline` / `RTX40MFG-UI.ini`，并还原被旧版覆盖的 `nvngx_dlssg.dll` / `nvngx_dlss.dll`。MFG 还原也会完整删除 `xinput9_1_0.dll` 等新增代理文件。

4. **新增「一键修复显卡选项」（首批：赛博朋克2077、巫师3重制版）**
   在游戏卡片右键菜单中选择「一键修复显卡选项」并确认后：自动备份并重置玩家设置文件（2077 为 `UserSettings.json`，巫师3重制版为 `dx12user.settings` 与 `user.settings`，不影响存档）；若存在 DFGE 备份则先还原多帧生成补丁；再把残留的覆盖型 DLL/配置（如 `nvngx.ini`、`nvngx-wrapper.dll`、`dlss-enabler*`、`dlssg_to_fsr3*`、`_nvngx.dll`、`nvapi64-proxy.dll` 以及无备份的 MFG 代理和 `RTXMFG-Streamline` / `MFG-Unlocker`）移入 `backup\显卡选项修复\<游戏>\<时间>`，不误删用户自己的 `version.dll` / `dxgi.dll` / `winmm.dll` 等第三方 Mod 和原生 DLSS 文件。修复后按提示启动游戏一次生成默认设置，退出后重新启动，先开启 DLSS 超分再开启帧生成。

5. **修正《巫师3：狂猎 重制版》识别与 MFG 代理规则**
   扫描时优先识别 `bin\x64_dx12\witcher3.exe`（重制版 DX12 主程序），只对存在 DX12 主程序的重制版开放一键修复；安装 MFG 时按官方兼容表优先使用 `winmm.dll` 代理，已被占用时依次回退 `version.dll`、`d3d11.dll`，不再误用或覆盖 `version.dll`。

## V1.80 更新内容 / V1.80 Changelog

1. **版本号提升到 V1.80.0.0，整合 V1.77.1 基线以来的全部测试更新**
   包含 HSF 0.13（简体中文与官方英文 addon）、MFG-Unlocker 1.8.1（官方部署结构）、多帧生成按钮全游戏开放、封面原生支持绿色标签（多帧生成 / DLSS）、无原生多帧生成游戏仅提供 MFG 方案，以及 Smooth Motion 冲突自动处理与 MFG 还原残留修复。同时提供基于 V1.77.1 完整包的增量更新包（GitHub Release 文件名 `DFGE-V1.80.Beta.zip`）。

2. **列表模式同步显示原生支持标签**
   列表模式游戏名旁同步显示绿色标签：原生支持多帧生成显示「多帧生成」，仅原生支持 DLSS 显示「DLSS」，不支持原生 DLSS 的游戏不显示标签。

3. **HSF 支持 Reflex 2 Frame Warp（BETA）**
   内置 NVIDIA `nvngx_latewarp.dll` 到 `Patches\HSF\HSF_streamline`，安装 HSF 时随 `HSF_streamline` 一并写入游戏目录；已安装旧版 HSF 的游戏可在卡片上一键补齐该文件。进入 64 位 DX12 游戏后按 Home，在 HSF 菜单开启「REFLEX 2 BETA」并重启游戏。

4. **主页显示已安装帧生成 Mod**
   主页大图封面与列表模式显示已安装的帧生成 Mod 标签，只识别 Smooth Motion 与 HSF：Smooth Motion 同时识别 NVIDIA 官方驱动 profile 已开启和 RTX 20/30 内置补丁已部署，HSF 按实际安装状态显示。

5. **扫描游戏库只加入已安装游戏**
   参考 STARs BOX（Orbit）的 Steam 扫描逻辑：只读取 `steamapps\appmanifest_*.acf` 且仅保留 `StateFlags` 含 `4`（Fully Installed）的条目，跳过 Spacewar（480）与 Steamworks Common Redistributables（228980）；同时支持 HKCU `SteamPath` 与 `config\libraryfolders.vdf`，不再把 `steamapps\common` 中已卸载的残留目录加入列表。

6. **HSF LaunchPad 支持导入本地文件**
   点击「安装 LaunchPad」后弹出选择：可继续从 iMMERSE 官方 GitHub 在线下载，也可选择本地文件导入。支持官方 iMMERSE ZIP 压缩包（如 `iMMERSE-main.zip`）或 `MartysMods_LAUNCHPAD.fx`（需保留同级的 `MartysMods` 与 `Textures` 文件夹）；导入前会用 SHA-256 核对全部 LaunchPad 必需文件与官方版本一致，校验通过后自动安装，校验失败则拒绝写入并提示原因。

## V1.77.1 更新内容 / V1.77.1 Changelog

1. **SM86 0.4.3-bugfix2**
   `dlssg_for_sm86` 升级到 0.4.3-bugfix2：修复 `0.4.3-bugfix` 的导入表回归，包含此前所有稳定性修复，并重新生成带签名的 6 个代理 DLL。

2. **兼容性修复**
   修复 Windows 10 19045 开启 `Engine=XeSS` 时报 `root signature deserializer failed: 0x80004002 → 0xbad00001`，以及 OptiScaler `.asi` 部署时报 `load_error 182` / `No DLSSG Support` 的问题。

3. **代理识别与版本号**
   `FilePatcher` 的 SM86 代理 SHA-256 白名单同步 bugfix2 新签名；测试版版本号提升到 V1.77.1.0。

## V1.77 更新内容 / V1.77 Changelog

1. **MFG-Unlocker 1.7.3**
   内置多帧生成解锁器升级到 1.7.3：修复 XeMFG 帧数回退、《巫师 3》光追头发 / 切帧生成崩溃，以及 RTX 20/30 兼容性问题。

2. **HSF 0.10.1 简体中文**
   HSF 升级到 0.10.1 并重新编译 32/64 位简体中文 addon：修复 Vulkan + RenoDX HDR 崩溃（RDR2），新增 `OVERLAY CORNER`（叠加层移角）快捷键，默认不绑定。

3. **SM86 0.4.3**
   `dlssg_for_sm86` 升级到 0.4.3：新增光线重建性能档、超分 `Auto-PERF` / `Auto-INT8` 智能档和统一调试 HUD；内核包缩小约 90%，11 个自研 DLL 完成签名。

4. **SM86 配置页同步**
   配置页新增帧生成档位、光线重建模式和调试 HUD 开关；`FilePatcher` 的代理识别改为兼容 0.4.3 新签名（SHA-256），安装、切换代理和还原不再误判。

5. **版本号**
   测试版提升到 V1.77.0.0；MFG 1.7.3、HSF 0.10.1、SM86 0.4.3 三套组件一起打包。

## V1.76 更新内容 / V1.76 Changelog

1. **HSF 0.10 简体中文 addon**
   HSF 升级为 0.10 简体中文 addon，并加入 `HSF-Font` 中文字体补丁，修复 ReShade 6.8 / ImGui 1.92.5 下 OSD 与菜单中文显示为方块的问题；安装链路会同时校验 `HSF-Font`、`libxell.dll`、`libxess_fg.dll`。

2. **HSF 菜单语言**
   中文界面安装汉化版 HSF，英文界面安装 HSF 0.10 原版；已安装的游戏可以在卡片上直接切换语言。

3. **GITC DLSS5 2.1.0**
   整合 GITC DLSS5 2.1.0：修复与 MFG Unlocker 的钩子冲突（`0xBAD00007`）、Streamline 启动崩溃、After DLSS 一直等待和 Before Framegen 下 NR judder；只保留 2.1.0 选项，可与 MFG 方案同时开启。

4. **界面主题**
   统一为白绿 / 黑绿主题，弹窗遮罩、底部取消按钮和列表首项悬停高光完成柔化与防裁切处理。

## V1.75 更新内容 / V1.75 Changelog

0. **V1.75 测试版重新发布**
   版本号统一为 V1.75.0.0；外置捕获、OptiScaler 默认项和补丁目录保持当前配置，以下保留 V1.65 更新内容与 V1.63.2 历史记录。

1. **OptiScaler 菜单语言跟随软件语言**
   软件切换到简体中文或 English 后，`CaptureHost\OptiScaler.lang` 自动写入对应语言，OptiScaler 菜单约 0.5 秒内同步；捕获运行中切换也生效，无需重启捕获。

2. **外置捕获正式并入测试版**
   帧生成 mod 新增第三张卡「外置捕获（OptiCaptureHost）」，从这张卡进入即可使用；不向游戏目录写文件，用 Windows Graphics Capture 捕获游戏窗口，再由内置 OptiCaptureHost 2.12.00 + OptiScaler 完成超分和多帧生成。1.63.x 外置捕获测试版的页面、状态、配置写回和 Full Pack 资源全部并入 1.65，独立测试包停止维护。

3. **OptiCaptureHost 2.12.00**
   新增「ReShade 真实深度（实验）」开关与深度接收状态。D3D11 / D3D12 走 GPU 共享纹理，D3D9 / D3D10 / OpenGL / Vulkan 走 CPU 共享缓冲；深度只作用于 Host 自己的 FSR / DLSS 输出缩放，不改善 F5Low / MFG 的果冻感。

4. **捕获默认**
   F5Low + 3X，支持 2X-6X、FSR4.1.2、Present Classic；性能模式默认 Max（Boost=3）；OptiScaler 菜单语言跟随软件设置（见第 1 条），`Ctrl+Shift+F9` 可隐藏 / 恢复覆盖层，热键被占用时页面按钮仍可用。

5. **低延迟默认**
   `[Framerate] LowLatencyInput = optiscaler`、`[XeFG] LowLatencyOutput = reflex`、`[Framerate] FramerateLimit = 0`。0 表示关闭固定上限，避免先降帧再补帧。

6. **无 NGX 定制 Host**
   内置定制 2.12 Host，避免与当前 `nvngx_dlss.dll` 310.9.1 卡在 `NVSDK_NGX_D3D12_Init`；Host 自带 DLSS 输出缩放会回退 FSR1，F5Low / MFG / OptiScaler 主链路不受影响。ReShade 深度测试请把输出缩放选为 FSR3/4。

7. **补丁基线**
   测试版补丁目录以 `DFGE-V1.62[Beta]-纯净完整版` 为准，只保留当前仍在使用的 10 个补丁目录；已淘汰的 20系 / 30系 / N卡 / A卡 / dx9 / 燕云 / RE引擎等旧补丁不再打入测试版。

8. **主页小按钮悬停高亮**
   游戏卡片右侧「多帧生成」「DLSS5」「还原」等小按钮增加高亮边框、渐变背景和明显外发光；暗色主题下绿色光晕更强，开启态、危险态和安装态分别使用绿 / 蓝 / 红 / 琥珀色反馈。

9. **GITC DLSS5 2.1.0（唯一版本）**
   GITC DLSS5 只保留 2.1.0：修复与 MFG Unlocker 的钩子冲突（`0xBAD00007`），并修复 Streamline 启动崩溃、After DLSS 一直等待、Before Framegen 下 NR judder 等问题；1.7.0 / 2.0.0 选项和旧补丁目录已移除，实测可与 MFG 同时开启。

