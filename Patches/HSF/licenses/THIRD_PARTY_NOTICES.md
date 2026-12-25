# Third-party notices

## In this repository

| Component | Where | Licence |
|---|---|---|
| ReShade add-on API headers, tag v6.0.0, by Patrick Mours | `HSF/third_party/reshade/include` | BSD-3-Clause, see [`HSF/third_party/reshade/LICENSE.md`](HSF/third_party/reshade/LICENSE.md) |
| Dear ImGui headers (`imgui.h`, `imconfig.h`), by Omar Cornut | `HSF/third_party/imgui` | MIT, see [`HSF/third_party/imgui/LICENSE.txt`](HSF/third_party/imgui/LICENSE.txt) |
| MinHook, by Tsuda Kageyu (commit c3fcafd) | `HSF/third_party/minhook` | BSD-2-Clause, see [`HSF/third_party/minhook/LICENSE.txt`](HSF/third_party/minhook/LICENSE.txt) |
| GPU fences for Direct3D 9Ex, ported from RenoDX's `src/utils/gpu_fence.hpp` by Carlos Lopez (ShortFuse), commit d97ad70 | `HSF/src/gpu_fence9.cpp`, `HSF/src/gpu_fence9.h` | MIT, see [`HSF/third_party/renodx/LICENSE`](HSF/third_party/renodx/LICENSE) |
| Colour conversion for DLSS-G from FP16 (scRGB): the BT.709 to BT.2020 matrices, the ST.2084 (PQ) and sRGB curves, from RenoDX's `src/shaders/color/rgb.hlsl`, `pq.hlsl` and `srgb.hlsl`, and its HDR display check and colour space mapping (`ChangeColorSpace`) from `src/utils/swapchain.hpp`, by Carlos Lopez (ShortFuse), commit 216fc64 | `HSF/src/hdr_out.cpp`, `HSF/src/dlssg_core.cpp`, `HSF/src/hsf_addon.cpp` | MIT, see [`HSF/third_party/renodx/LICENSE`](HSF/third_party/renodx/LICENSE) |
| NVIDIA Optical Flow as a motion source, ported from DLSS5 ReShade AIO's `addon/src/nvof-motion-provider.cpp` (Copyright 2026 kibblerz, release 2.2.3, commit 09301f5) and changed for HSF | `HSF/src/nvof_flow.cpp`, `HSF/src/nvof_flow.h` | Apache-2.0, see [`HSF/third_party/kibblerz-aio/LICENSE`](HSF/third_party/kibblerz-aio/LICENSE) and [`NOTICE`](HSF/third_party/kibblerz-aio/NOTICE) |
| NVIDIA Optical Flow SDK 5.0 interface headers (`nvOpticalFlowCommon.h`, `nvOpticalFlowD3D12.h`), by NVIDIA. The engine itself is the display driver's `nvofapi64.dll`, never shipped | `HSF/third_party/nvof` | NVIDIA's permissive licence, in each header |
| XeMFG's hook and generator (Intel's XeSS frame generation run inside DLSS-G), ported from MFGAdaUnlock-RenoDx by ImDreamt (Copyright (c) 2026 ImDreamt), commit 8b854ff: `xmx_hook.hpp`, `xmx_generator.hpp`, `xmx_policy.hpp` and `tag_states.hpp` | `HSF/src/xmx.cpp`, `HSF/src/xmx.h` | MIT, see [`HSF/third_party/mfgadaunlock/LICENSE`](HSF/third_party/mfgadaunlock/LICENSE) |
| XeMFG's 3x to 6x model set-up, ported from MFGAdaUnlock-RenoDx (as above), which took it from MFG Unlocker by dashdogy (Copyright (c) 2026 Michael Robles) | `HSF/src/xmx_model.cpp`, `HSF/src/xmx_model.h` | MIT, see [`HSF/third_party/mfgadaunlock/LICENSE`](HSF/third_party/mfgadaunlock/LICENSE) and [`HSF/third_party/mfg-unlocker/LICENSE`](HSF/third_party/mfg-unlocker/LICENSE) |
| XeMFG on the tensor cores, ported from MFG Unlocker by dashdogy (Copyright (c) 2026 Michael Robles), commit 7539537: `cuda_route.cpp` and `cuda_layers.h`. The kernels `xefg_cuda_layers.cu` and `xefg_cuda_params.h` are unchanged; `xefg_cuda_layers.fatbin` is them compiled with NVIDIA's CUDA Toolkit 13.2 | `HSF/src/xmx_tensor.cpp`, `HSF/src/xmx_tensor.h`, `HSF/shaders/xemfg_tensor` | MIT, see [`HSF/third_party/mfg-unlocker/LICENSE`](HSF/third_party/mfg-unlocker/LICENSE) |
| The built-in MFG unlock for RTX 40, ported from MFGAdaUnlock-RenoDx (as above), commit 5846378: `generic_gate.hpp`, `midpoint.hpp` and `gpu_arch.hpp`. The motion fix in `midpoint.hpp` is by dashdogy (RTX40MFG-Unlock, Copyright (c) 2026 Michael Robles) | `HSF/src/mfg_unlock.cpp`, `HSF/src/mfg_unlock.h` | MIT, see [`HSF/third_party/mfgadaunlock/LICENSE`](HSF/third_party/mfgadaunlock/LICENSE) and [`HSF/third_party/mfg-unlocker/LICENSE`](HSF/third_party/mfg-unlocker/LICENSE) |
| DLSS-G on RTX 30 and 20: the rewriting of its GPU programs, from MFGAmpereUnlock-RenoDx by nefh (Copyright (c) 2026 ImDreamt, mavismmg and nefh), commit 3c70c8b: `architecture.hpp`, `fatbin.hpp`, `ptx_compat.hpp` and `ptx_retarget.hpp`, unchanged. The answers to NVIDIA's card checks are ported from MFGAdaUnlock-RenoDx (as above): `preada_admission.hpp` and `ngx_requirements.hpp`, with findings by dashdogy (MFG Unlocker) | `HSF/third_party/mfgampereunlock`, `HSF/src/mfg_unlock.cpp` | MIT, see [`HSF/third_party/mfgampereunlock/LICENSE`](HSF/third_party/mfgampereunlock/LICENSE), [`HSF/third_party/mfgadaunlock/LICENSE`](HSF/third_party/mfgadaunlock/LICENSE) and [`HSF/third_party/mfg-unlocker/LICENSE`](HSF/third_party/mfg-unlocker/LICENSE) |
| Barlow Condensed (Regular and Medium, version 1.408), by The Barlow Project Authors. HSF Monitor's font, inside `hsf-monitor.exe`; its digits are also in the add-on as shapes (`HSF/src/hud_digits.inc`), for the HUD number style | `HSF/third_party/barlow` | SIL Open Font License 1.1, see [`HSF/third_party/barlow/OFL.txt`](HSF/third_party/barlow/OFL.txt) |
| Reflex 2's warp, ported from Reflex2Warp v0.6.1 by JeanueOW (Copyright (c) 2026 JeanueOW), which builds on Warp Lab and reflex2-framewarp-reshade by chasmlol (Copyright (c) 2026 chasmlol). Only its "in the game's frames" mode, changed for HSF | `HSF/src/reflex2` | MIT, see [`HSF/third_party/reflex2warp/LICENSE`](HSF/third_party/reflex2warp/LICENSE) |
| Vulkan-Headers (`VK_HEADER_VERSION` 296), by The Khronos Group | `HSF/third_party/vulkan-headers` | Apache-2.0 or MIT, see [`HSF/third_party/vulkan-headers/LICENSE.md`](HSF/third_party/vulkan-headers/LICENSE.md) |

## Approaches learned from

Credited for an approach HSF follows.

| Project | What HSF follows | Licence |
|---|---|---|
| [AeonSR](https://github.com/BarbatosAWLS/AeonSR), by BarbatosAWLS | on the Vulkan route, DLSS-G presents from a window of its own over the game's, not a child window (`overlay_presenter.cpp`), in `HSF/src/dlssg_core.cpp` | MIT |

## Needed to build, not in this repository

| Component | Use | Licence |
|---|---|---|
| NVIDIA Streamline SDK 2.14 | headers and `sl.interposer.lib` at build time; its DLLs ship in `HSF_streamline` | Streamline core: MIT. The DLSS-G binaries (`sl.dlss_g.dll`, `nvngx_dlssg.dll`) are under NVIDIA's own terms, which come with the SDK. |

## Used alongside HSF, never shipped with it

Players install these themselves. HSF only reads what they produce, and none of their code or files are in this repository or in an HSF release.

| Tool | What HSF uses it for |
|---|---|
| ReShade | the host for the HSF add-on |
| iMMERSE LaunchPad, by Marty McFly | optical flow and depth for games without DLSS |
| LumeniteFX | optical flow (Kernel) |
| GITC Uplift, by ghostinthecamera | its NR runs alongside HSF |
| ShortFuse's NR mod, DFC NR | run alongside HSF |
| MFG-Unlocker, by dashdogy | multi-frame generation on RTX 20, 30 and 40 cards |
| RTSS | its overlay is kept out of generated frames |
| NVIDIA's Frame Warp (`nvngx_latewarp.dll`) | Reflex 2 |
| Luma, by Pumbo (Filoppi) and contributors | in D3D11 games it adds DLSS to, HSF reads the motion vectors and depth Luma hands to DLSS, and feeds them to frame generation |
| Intel XeSS frame generation (`libxess_fg.dll` 1.3.1.78 and `libxell.dll`), by Intel | the EXPERIMENTAL XeMFG engine, under Intel's own licence |
| MFGAdaUnlock's RenoDX add-on (`renodx-mfgunlock.addon64`), by ImDreamt, or MFG-Unlocker 1.7.1 or newer | A fallback only: HSF makes the 54 shader programs of XeMFG's 3x to 6x model itself (46 from Intel's own, in memory while the game runs, and eight of its own, `HSF/shaders/xemfg.hlsl`, checked against MFG-Unlocker's). If that fails, it reads them from the player's own copy, without loading it. Programs derived from Intel's are never shipped with HSF. |
| ReLimiter, by Mat, Laz and Rank (RankFTW) | a frame limiter that runs alongside HSF; HSF loads NVIDIA's NGX early when ReLimiter is next to it, and tells it the multiplier on the helper route |
