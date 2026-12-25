HSF 0.13

Frame generation for games that lack it: a ReShade add-on that feeds NVIDIA DLSS Frame Generation.
DirectX 9, 11 and 12 and Vulkan, 32-bit and 64-bit, SDR and HDR.

Install (<game> is the folder that holds the game's exe):
1. Install ReShade 6.8 with full add-on support into <game>.
2. Copy hsf.addon64 (64-bit game) or hsf.addon32 (32-bit game) into <game>.
3. Copy the HSF_streamline folder into <game> (32-bit games need it too). It also holds Intel's files for XeMFG.
4. Copy the reshade-shaders folder into <game> (it adds HSF.fx).
5. DirectX 9/11 and Vulkan games, and DirectX 12 games without DLSS, need a flow source you get yourself:
   iMMERSE LaunchPad or LumeniteFX Kernel.
6. Copy HSF.ini into <game> too, replacing the old one: it is a clean start. DirectX 12 games: restart once when the menu asks.

Needs an NVIDIA RTX GPU (RTX 20 or newer). No other unlocker is needed.
RTX 40: HSF unlocks 3x to 6x itself. RTX 30 and 20: HSF unlocks 2x to 6x itself (both EXPERIMENTAL).
In DirectX 12 games MFG-Unlocker loads only when it is named version.dll.
REFramework users: use a current REFramework nightly.
Never use HSF in online games with anti-cheat.

REFLEX 2 BETA (work in progress): NVIDIA Frame Warp, added by HSF. Each picture, real and generated,
is turned to your newest mouse or controller input right before it is shown.
- DirectX 12 games only for now. Off by default: turn on REFLEX 2 BETA in the HSF menu.
- HSF does not ship NVIDIA's nvngx_latewarp.dll. Bring your own and put it in HSF_streamline:
  HSF copies it next to the game's own nvngx_dlss.dll, where NVIDIA looks for it. If the game folder
  cannot be written to, put it there yourself. Hover the button to see the folder. Restart the game after.
- In some games the HUD moves with the picture.
- ReLimiter is not supported with Reflex 2 yet: expect low FPS if both are on.

Full guide: docs/user-guide.md in the repository.
Licences of the bundled NVIDIA Streamline files, Intel's XeSS files and the code HSF uses: the licenses folder.
