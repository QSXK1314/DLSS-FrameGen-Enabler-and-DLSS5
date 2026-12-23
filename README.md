# DFGE WebUI 测试版 / DFGE WebUI Beta

一款基于 WebView2 + WebUI 界面的 DLSS5 / 多帧生成 / Smooth Motion 开启工具。

## 下载 / Download

测试版 V1.80 为**基于 V1.77.1 完整包的增量更新包**，需要先安装 V1.77.1 完整包再覆盖；稳定版仍为完整包，解压即用。两个通道的文件各自独立，不要互相覆盖。

| 通道 / Channel | 版本 | 安装包 | 大小 | 下载 |
| --- | --- | --- | --- | --- |
| 测试版 / Beta | V1.80 | `DFGE-V1.80[Beta]-增量包-基于V1.77.1.zip` | 90.61 MB（基于 V1.77.1 增量） | 待发布 |
| 稳定版 / Stable | V1.57 | `DFGE-V1.57.zip` | 1.97 GB | [下载](https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases/download/V1.57/DFGE-V1.57.zip) |

- 官网 / Website：https://qsxk1314.github.io/DLSS-FrameGen-Enabler-and-DLSS5/
- 全部版本 / All releases：https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases
- 校验值 / Checksum：`DFGE-V1.80[Beta]-增量包-基于V1.77.1.zip` SHA-256 `641E3888EB610185772E1E1869F7CE2EF0E63760579680F3DD5AC51A470524CD`

- 当前测试版 / Current beta version：**V1.80.0.0**
- 更新内容版本 / Changelog version：**V1.80（V1.77.7、V1.77.6、V1.77.5、V1.77.4、V1.77.3、V1.77.2、V1.77.1、V1.77、V1.76、V1.75、V1.65 更新内容 + V1.63.2 历史）**
- 测试版源码分支 / Beta source branch：`beta`
- 稳定版源码分支 / Stable source branch：`master`
- 当前为测试版，功能和界面仍可能调整。

## V1.80 更新内容 / V1.80 Changelog

1. **版本号提升到 V1.80.0.0，整合 V1.77.1 基线以来的全部测试更新**
   包含 HSF 0.13（简体中文与官方英文 addon）、MFG-Unlocker 1.8.1（官方部署结构）、多帧生成按钮全游戏开放、封面原生支持绿色标签（多帧生成 / DLSS）、无原生多帧生成游戏仅提供 MFG 方案，以及 Smooth Motion 冲突自动处理与 MFG 还原残留修复。同时提供基于 V1.77.1 完整包的增量更新包 `DFGE-V1.80[Beta]-增量包-基于V1.77.1.zip`。

## V1.77.7 更新内容 / V1.77.7 Changelog

1. **修复 NVIDIA Smooth Motion 与 MFG 冲突导致进游戏崩溃**
   实测 Nomad Drive 时确认：该游戏在 NVIDIA App 中开启了「平滑运动（Smooth Motion）」，游戏启动时会注入 `NvPresent64.dll` 并在 `nvngx` / `nvcuda64` 层与 MFG 的 Streamline 场景流发生 `0xC0000005` 崩溃。现在安装 MFG 前会自动读取该游戏在 NVIDIA 驱动配置里的 Smooth Motion 状态，如已开启会弹窗提示「关闭并继续」；关闭后 MFG 不再触发 `NvPresent64.dll` 注入，游戏可正常进入主菜单并稳定运行。已开启 MFG 多帧生成时也会禁止在本工具内再次打开 Smooth Motion。

2. **修复 MFG 还原残留补丁文件**
   还原逻辑新增 `DeleteWithRetry`（最多 8 次、每次 150ms）：按 `added_files.txt` 删除所有新增补丁文件、`RTXMFG-Streamline`、`MFG-Unlocker` 目录及其日志；如果游戏进程（如 `UnityCrashHandler64`）尚未释放文件，会明确提示「还原失败 / 还原未完成，请完全关闭游戏后再点一次还原」，不再在文件仍残留时显示还原成功。找不到备份记录时同样会返回失败，避免误清开关状态。测试版版本号提升到 V1.77.7.0。

手动处理方式：NVIDIA App → 图形 → 程序设置 → 选择 `Nomad Drive` → 驱动设置 → 将「平滑运动 / Smooth Motion」设为关闭（全局设置里关闭也可以）。

## V1.77.6 更新内容 / V1.77.6 Changelog

1. **修复只支持 DLSS 的游戏提示缺少 `RTXMFG-Streamline`**
   MFGUnlocker 1.8.1 会在所有没有原生多帧生成的游戏里启动场景流（scene feed），只支持 DLSS 的游戏同样需要 `RTXMFG-Streamline`。现在所有无原生多帧生成的游戏都会统一部署该目录，不再出现「MFG Unlocker 自带的 RTXMFG-Streamline 文件夹不见了」的提示。

2. **修复加上 `RTXMFG-Streamline` 后崩溃**
   安装逻辑改为严格遵循 MFGUnlocker 1.8.1 官方包结构：`version.dll` + `RTXMFG-Streamline` + `RTX40MFG-UI.ini`，不再向游戏目录写入或覆盖 `nvngx_dlss.dll`、`nvngx_dlssg.dll`（那是旧版 1.7.x 的部署方式，会覆盖游戏原生 DLSS 模型并与私有 Streamline 冲突）。模型由 NVIDIA 621.24+ 驱动提供；旧驱动按官方说明把模型放进 `RTXMFG-Streamline` 目录内。覆盖升级时还会自动还原或清理旧版留在 exe 目录的 MFG 模型文件。测试版版本号提升到 V1.77.6.0。

## V1.77.5 更新内容 / V1.77.5 Changelog

1. **修复只支持 DLSS 的游戏开启 MFG 后崩溃**
   MFGUnlocker 官方将 `RTXMFG-Streamline` 标注为「Only for games without DLSS」，因为带 DLSS 的游戏本身已带 `sl.interposer.dll`，再放一份会冲突导致进游戏崩溃。现在只给完全没有原生 DLSS 的游戏部署该目录；仅支持 DLSS（或原生支持多帧生成）的游戏不再复制它，沿用游戏自带的 Streamline。

2. **修复新版 MFG 还原残留**
   还原现在会处理该游戏全部 FrameGen 备份记录（包括未还原就重复安装产生的 V2/V3 备份），不再只看最新一份；会删除所有登记为新增的补丁文件，并清理 `RTXMFG-Streamline`、`MFG-Unlocker` 目录及运行日志，同时按最早的原始备份正确恢复被替换的游戏文件。测试版版本号提升到 V1.77.5.0。

## V1.77.4 更新内容 / V1.77.4 Changelog

1. **非原生多帧生成游戏仅允许 MFG 方案**
   只支持 DLSS 或不支持 DLSS 的游戏，点击「多帧生成」后直接进入 MFG 方案确认，不再提供经典模式和 SM86 方案；原生支持多帧生成的游戏仍保留经典 / MFG / SM86 选择。

2. **MFG 安装内容按能力分流**
   原生支持多帧生成的游戏只安装一个 MFGUnlocker 代理 DLL（重命名为 `version.dll`）；只支持 DLSS 或不支持 DLSS 的游戏安装 MFG 1.8.1 全部文件：`nvngx_dlssg.dll`、`nvngx_dlss.dll`、`version.dll`、`RTX40MFG-UI.ini`、`RTXMFG-Streamline` 目录，RE 引擎游戏另加 `dinput8.dll`。测试版版本号提升到 V1.77.4.0。

## V1.77.3 更新内容 / V1.77.3 Changelog

1. **多帧生成按钮开放全游戏**
   「多帧生成」按钮不再按原生 DLSS / 帧生成检测结果置灰，所有游戏都可以点击安装；右键菜单「一键开启多帧生成」同步开放。没有原生 DLSS 的游戏在安装窗口中会提示选择「高级模式」→「MFG 方案」。

2. **封面原生支持标签**
   大图模式游戏封面左上角新增绿色标签：原生支持多帧生成显示「多帧生成」，仅原生支持 DLSS 显示「DLSS」，没有原生支持的游戏不显示标签。检测会排除本工具备份中记录的新增补丁文件，避免把自己装进去的 `nvngx_dlss.dll` / `nvngx_dlssg.dll` 误判为原生支持；旧存档首次启动时自动重新识别一次。

3. **MFG 方案同步 1.8.1 与场景流**
   `Patches\40系原生多帧生成\version.dll` 更新为 MFG-Unlocker 1.8.1；安装 MFG 方案时，若游戏没有原生 DLSS，会自动把 `RTXMFG-Streamline` 部署到 exe 同目录并纳入备份 / 还原清单，让无 DLSS 游戏也能使用多帧生成和 DLSS。测试版版本号提升到 V1.77.3.0。

## V1.77.2 更新内容 / V1.77.2 Changelog

1. **HSF 0.13 简体中文**
   基于官方 0.13 源码重新编译 32/64 位简体中文 addon：新增 Reflex 2 Frame Warp（BETA，仅 DX12，需自行放入 NVIDIA `nvngx_latewarp.dll`）、实验性 OpenGL 桥接、安全尝试 / 全部开关（ALL SWITCHES）崩溃保护、XeMFG 张量核心 / 着色器选择与自动切换、迷你叠加层（MINI）、HSF Monitor、文件版本信息，并修复自带 Streamline 游戏的回退、DX11 取帧和 Vulkan/OpenGL 深度保持。`Original` 同步为官方 0.13 英文原版，`HSF_streamline` 更新新版 helper 并新增 `hsf-monitor.exe`，许可文件同步更新。

2. **MFG-Unlocker 1.8.1**
   升级到 1.8.1：无 DLSS 游戏获得场景流（Vulkan 最高 6x / XeMFG、2D 游戏、辐射 4 / 艾尔登法环 / Unreal Engine / Unity 支持）；RTX 30/20 在 ReShade 及其他帧生成器旁可突破 2x，倍数列表统一显示 2x–6x；修复菜单位置、SR 预设、启动等待、OptiScaler 兼容与退出崩溃等问题。内置 `Only for games without DLSS` 资源，安装 MFG-Unlocker 时会把 `RTXMFG-Streamline` 放到 mod 同目录。

3. **版本号与许可**
   `HsfService` 版本号更新为 0.13，`FilePatcher.CurrentMfgVersion` 更新为 1.8.1；同步 MFG-Unlocker 1.8.1 的 LICENSE / NOTICE；测试版版本号提升到 V1.77.2.0。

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

