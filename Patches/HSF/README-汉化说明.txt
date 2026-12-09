HSF 0.10.1 简体中文汉化版（非官方）

本项目中的 hsf.addon64 / hsf.addon32 是在 Capt-Hunter 的 HSF 0.10.1 源码基础上制作的非官方简体中文界面版本，仅用于个人、学习和非商业用途。

原项目：https://github.com/Capt-Hunter/HSF
原作者：Capt-Hunter
原许可证：PolyForm Noncommercial License 1.0.0
Required Notice: Copyright (c) 2026 Capt-Hunter (https://github.com/Capt-Hunter/HSF)

版本说明：
- 基于官方 HSF 0.10.1 源码构建，保留 0.10 的 XeMFG（实验性 Intel XeSS 帧生成）、ReLimiter、REFramework 黑屏修复、MFG-Unlocker 缺失提示和无深度提示等功能，并合入 0.10.1 的 Vulkan + RenoDX HDR 崩溃修复与 OVERLAY CORNER 快捷键。
- Original 文件夹内是官方 0.10.1 英文原版 addon，用于对照或在需要时恢复英文菜单。

汉化范围：
- ReShade 的 HSF 主菜单、状态、选项、按钮、提示、DLSS Finder 步骤和常见说明；
- 高级/设置页中的常用按钮与说明（撤销 LaunchPad 调校、相机数据录制、深度兼容选项等）；
- 保留 DLSS、XEMFG、NVOF、Streamline、LaunchPad、Lumenite、Reflex、MFG-Unlocker 等专有名词；
- 游戏名、日志、文件名和诊断原文不翻译，避免影响排错。

安装：
1. 关闭游戏；
2. 将对应位数的 hsf.addon64（64 位游戏）或 hsf.addon32（32 位游戏）放到游戏 exe 所在目录；
3. 将同目录的 HSF-Font.addon64 / HSF-Font.addon32 一起放到游戏 exe 所在目录（位数与 hsf.addon 一致）。它负责把 ReShade 已加载的 MiSans 中文字体设为 HSF 默认字体，否则 HSF 菜单和 OSD 仍会显示方块；
4. 将 HSF_streamline 文件夹放到游戏 exe 所在目录（32 位游戏也需要）；
5. 将 reshade-shaders 文件夹放到游戏 exe 所在目录；
6. 将 Fonts 文件夹放到游戏 exe 所在目录（ReShade.ini 需要它来显示中文）；
7. 将 HSF.ini 放到游戏 exe 所在目录，覆盖旧文件；0.10.1 要求干净配置，旧设置会被重置；
8. 如果使用自带的 ReShade.ini，请保留其中 Font=.\Fonts\MiSans-Bold.ttf、LatinFont 和 EditorFont 设置；如果用自己的 ReShade.ini，请在 ReShade 的“样式”设置里把字体改为 Fonts\MiSans-Bold.ttf；
9. 启动游戏，按 ReShade 默认快捷键（Home）打开菜单。

字体说明：
- 本包按 ReShade 6.8（内部 ImGui 1.92.5）编译 HSF-Font。ReShade 6.8 的菜单字体和图集使用 MiSans，HSF-Font 只在检测到 1.92.5 时把该字体设为 ImGui 默认字体；更旧的 ReShade 会安全跳过，不会影响游戏。
- HSF-Font 不修改 HSF 的帧生成逻辑，只改 ImGui 默认字体指针。若 HSF 菜单仍是方块，请确认 ReShade 样式字体指向 Fonts\MiSans-Bold.ttf，并查看游戏目录下是否生成 HSF-Font.log。

说明：
- 这是社区汉化修改版，不是 HSF 官方构建；遇到问题请先对照 Original 文件夹内的英文原版复现。
- 汉化只改界面文字，不改变 HSF 的帧生成逻辑。
- XeMFG 仍为实验性功能，需要 HSF_streamline 内的 libxess_fg.dll 和 libxell.dll；3X 以上还需要 MFG-Unlocker 或 RenoDX 的 MFG 解锁插件。
- 字体 MiSans 版权归小米科技，使用前请遵守其字体许可。
