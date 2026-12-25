using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DLSSFrameGenEnabler_WinUI3.Models;
using DLSSFrameGenEnabler_WinUI3.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WebUI.Stable;

/// <summary>
/// WebUI 稳定版宿主：无边框窗口 + WebView2 铺满，界面全部由 HTML/CSS/JS 绘制。
/// 列表数据单独存在 games_webui.json，首次从正式列表读取，不写正式 games.json。
/// </summary>
public class MainForm : Form
{
    private readonly WebView2 _web = new WebView2();
    private readonly Dictionary<string, string> _iconCache = new Dictionary<string, string>();
    private readonly List<GameInfo> _games = new List<GameInfo>();
    private readonly Dictionary<string, TaskCompletionSource<string?>> _dialogs =
        new Dictionary<string, TaskCompletionSource<string?>>();
    private readonly bool _snapMode;
    private readonly bool _scanMode;
    private readonly bool _demoDialogMode;
    private readonly bool _demoSm86Mode;
    private readonly string _demoPage;
    private readonly bool _demoDetectMode;
    private readonly bool _demoDarkMode;
    private readonly bool _demoEnglishMode;
    private readonly bool _demoScrollEnd;
    private readonly bool _demoStartupMode;
    private readonly bool _demoOnMode;
    private readonly bool _demoSelectMode;
    private readonly bool _demoBackupMode;
    private readonly bool _demoCheckMode;
    private readonly bool _demoBetaMode;
    private readonly bool _demoBigMode;
    private bool _busy;
    private bool _hsfBusy;
    private bool _hsfRefreshPending;
    private int _dialogSeq;
    private DownloadJob? _downloadJob;
    private readonly string _installRoot;
    private readonly Dictionary<string, LaunchPadDownloadJob> _hsfLaunchPadJobs =
        new Dictionary<string, LaunchPadDownloadJob>();
    private readonly object _modBadgeLock = new object();
    private Dictionary<string, GameModBadges> _modBadges =
        new Dictionary<string, GameModBadges>(StringComparer.OrdinalIgnoreCase);
    private int _modBadgeRefreshSeq;

    private sealed class GameModBadges
    {
        public bool Hsf;
        public bool SmoothMotion;
    }
    private readonly System.Windows.Forms.Timer _windowAnimTimer = new System.Windows.Forms.Timer();
    private readonly System.Windows.Forms.Timer _captureLifecycleTimer = new System.Windows.Forms.Timer();
    private DateTime _windowAnimStart;
    private Rectangle _windowAnimFrom;
    private Rectangle _windowAnimTo;
    private bool _windowAnimToMax;
    private bool _windowAnimating;
    private bool _windowMaximized;
    private Rectangle _windowRestoreBounds;
    private bool _captureWindowMinimized;
    private bool _captureOverlayHotkeyRegistered;

    private static readonly string OfficialGamesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DLSSFrameGenEnabler", "games.json");

    private static readonly string StableGamesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DLSSFrameGenEnabler", "games_webui.json");

    private readonly SettingsService _settings = SettingsService.Instance;

    public MainForm(bool snapMode = false, bool scanMode = false, bool demoDialog = false, bool demoSm86 = false, string demoPage = "", bool demoDetect = false, bool demoDark = false, bool demoEnglish = false, bool demoScrollEnd = false, bool demoStartup = false, bool demoOn = false, bool demoSelect = false, bool demoBackup = false, bool demoCheck = false, bool demoBeta = false, bool demoBig = false)
    {
        WriteStartupLog("MainForm 构造函数开始");
        _snapMode = snapMode;
        _scanMode = scanMode;
        _demoDialogMode = demoDialog;
        _demoSm86Mode = demoSm86;
        _demoPage = demoPage;
        _demoDetectMode = demoDetect;
        _demoDarkMode = demoDark;
        _demoEnglishMode = demoEnglish;
        _demoScrollEnd = demoScrollEnd;
        _demoStartupMode = demoStartup;
        _demoOnMode = demoOn;
        _demoSelectMode = demoSelect;
        _demoBackupMode = demoBackup;
        _demoCheckMode = demoCheck;
        _demoBetaMode = demoBeta;
        _demoBigMode = demoBig;
        _installRoot = UpdateInstallService.DetectInstallRoot();
        if (!string.Equals(_settings.InstallRoot, _installRoot, StringComparison.OrdinalIgnoreCase))
        {
            _settings.InstallRoot = _installRoot;
            _settings.Save();
        }
        Translator.CurrentLanguage = (AppLanguage)_settings.Language;
        if (_demoEnglishMode)
        {
            Translator.CurrentLanguage = AppLanguage.English;
        }
        CaptureHostService.SyncMenuLanguage();
        Text = Translator.IsEnglish
            ? "Frame Gen + DLSS5 Enabler"
            : "多帧生成+DLSS5开启工具";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        // 默认窗口不能超过当前屏幕工作区，避免 1366×768 等小屏上底部被屏幕外裁掉。
        Rectangle workingArea = Screen.PrimaryScreen != null
            ? Screen.PrimaryScreen.WorkingArea
            : SystemInformation.WorkingArea;
        int initialWidth = Math.Min(1285, Math.Max(820, workingArea.Width - 40));
        int initialHeight = Math.Min(844, Math.Max(560, workingArea.Height - 60));
        ClientSize = new Size(initialWidth, initialHeight);
        MinimumSize = new Size(820, 560);
        try
        {
            // 与正式版一致：标题栏和任务栏都使用 app.ico，而不是 .NET 默认图标。
            string iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            Icon = File.Exists(iconPath)
                ? new Icon(iconPath)
                : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
        }
        BackColor = _settings.DarkMode ? Color.FromArgb(0x13, 0x18, 0x14) : Color.FromArgb(0xF3, 0xF8, 0xF2);
        // 给 WebView2 留出 6px 边框：WebView2 是独立子窗口，会盖住客户区并吞掉
        // WM_NCHITTEST；留边后鼠标落在窗体自身，才能命中四边缩放。
        Padding = new Padding(6);
        MaximizedBounds = Screen.FromControl(this).WorkingArea;

        _web.Dock = DockStyle.Fill;
        _web.DefaultBackgroundColor = BackColor;
        Controls.Add(_web);

        _windowAnimTimer.Interval = 15;
        _windowAnimTimer.Tick += WindowAnimTimer_Tick;

        _captureLifecycleTimer.Interval = 1000;
        _captureLifecycleTimer.Tick += CaptureLifecycleTimer_Tick;

        LoadGames();
        try
        {
            // 启动时先执行一次旧配置迁移，保证外置捕获页首次打开就显示 F5Low + 4X，
            // 而不是等到用户点击“开始捕获”才把旧的 3X 改回 4X。
            CaptureHostService.ReadConfig();
        }
        catch
        {
        }
        Load += OnFormLoad;
        WriteStartupLog("MainForm 构造函数完成");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            // WinForms 的 MinimumSize 使用物理像素；按当前 DPI 换算，
            // 保证 125%/150% 缩放下实际仍保留 820x560 的逻辑窗口尺寸。
            int dpi = DeviceDpi;
            MinimumSize = new Size(
                (int)Math.Round(820 * dpi / 96.0),
                (int)Math.Round(560 * dpi / 96.0));
            int pref = 2;
            _ = DwmSetWindowAttribute(Handle, 33, ref pref, sizeof(int));
            int dark = _settings.DarkMode ? 1 : 0;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            _captureOverlayHotkeyRegistered = RegisterHotKey(
                Handle, CaptureOverlayHotkeyId, MOD_CONTROL | MOD_SHIFT, VK_F9);
        }
        catch
        {
            _captureOverlayHotkeyRegistered = false;
        }
    }

    private const int WM_NCHITTEST = 0x0084;
    private const int WM_SIZING = 0x0214;
    private const int WM_HOTKEY = 0x0312;
    private const int CaptureOverlayHotkeyId = 0x4F39; // Ctrl+Shift+F9
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint VK_F9 = 0x78;
    private const int WMSZ_LEFT = 1;
    private const int WMSZ_RIGHT = 2;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;
    private const int WMSZ_BOTTOMLEFT = 7;
    private const int WMSZ_BOTTOMRIGHT = 8;
    private const int HTLEFT = 0x000A;
    private const int HTRIGHT = 0x000B;
    private const int HTTOP = 0x000C;
    private const int HTTOPLEFT = 0x000D;
    private const int HTTOPRIGHT = 0x000E;
    private const int HTBOTTOM = 0x000F;
    private const int HTBOTTOMLEFT = 0x0010;
    private const int HTBOTTOMRIGHT = 0x0011;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == CaptureOverlayHotkeyId)
        {
            _ = ToggleCaptureOverlayAsync();
            return;
        }

        // Windows 的原生边缘拖拽不会完全按 WinForms 的 MinimumSize 处理，
        // 这里在 WM_SIZING 阶段直接修正候选矩形，保证真实拖拽也不会小于最小尺寸。
        if (m.Msg == WM_SIZING
            && !_windowAnimating
            && !_windowMaximized
            && WindowState == FormWindowState.Normal)
        {
            base.WndProc(ref m);
            if (m.LParam != IntPtr.Zero)
            {
                RECT rect = Marshal.PtrToStructure<RECT>(m.LParam);
                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                int minWidth = MinimumSize.Width;
                int minHeight = MinimumSize.Height;
                int sizingEdge = m.WParam.ToInt32();

                if (width < minWidth && minWidth > 0)
                {
                    if (sizingEdge == WMSZ_LEFT || sizingEdge == WMSZ_TOPLEFT || sizingEdge == WMSZ_BOTTOMLEFT)
                    {
                        rect.Left = rect.Right - minWidth;
                    }
                    else
                    {
                        rect.Right = rect.Left + minWidth;
                    }
                }
                if (height < minHeight && minHeight > 0)
                {
                    if (sizingEdge == WMSZ_TOP || sizingEdge == WMSZ_TOPLEFT || sizingEdge == WMSZ_TOPRIGHT)
                    {
                        rect.Top = rect.Bottom - minHeight;
                    }
                    else
                    {
                        rect.Bottom = rect.Top + minHeight;
                    }
                }

                Marshal.StructureToPtr(rect, m.LParam, false);
            }
            return;
        }

        // 无边框窗口默认不能拖边缩放；在客户区四周返回系统非客户区命中值，
        // 让 Windows 自己完成拖拽缩放、尺寸约束和鼠标指针变化。
        if (m.Msg == WM_NCHITTEST
            && !_windowAnimating
            && !_windowMaximized
            && WindowState == FormWindowState.Normal)
        {
            base.WndProc(ref m);
            if (m.Result == (IntPtr)1)
            {
                long lParam = m.LParam.ToInt64();
                int screenX = unchecked((short)(lParam & 0xFFFF));
                int screenY = unchecked((short)((lParam >> 16) & 0xFFFF));
                Point point = PointToClient(new Point(screenX, screenY));
                int width = ClientSize.Width;
                int height = ClientSize.Height;
                const int edge = 6;
                const int corner = 10;

                bool left = point.X >= 0 && point.X < edge;
                bool right = point.X <= width - 1 && point.X >= width - edge;
                bool top = point.Y >= 0 && point.Y < edge;
                bool bottom = point.Y <= height - 1 && point.Y >= height - edge;
                bool cornerLeft = point.X >= 0 && point.X < corner;
                bool cornerRight = point.X <= width - 1 && point.X >= width - corner;
                bool cornerTop = point.Y >= 0 && point.Y < corner;
                bool cornerBottom = point.Y <= height - 1 && point.Y >= height - corner;

                if (cornerTop && cornerLeft)
                {
                    m.Result = (IntPtr)HTTOPLEFT;
                }
                else if (cornerTop && cornerRight)
                {
                    m.Result = (IntPtr)HTTOPRIGHT;
                }
                else if (cornerBottom && cornerLeft)
                {
                    m.Result = (IntPtr)HTBOTTOMLEFT;
                }
                else if (cornerBottom && cornerRight)
                {
                    m.Result = (IntPtr)HTBOTTOMRIGHT;
                }
                else if (left)
                {
                    m.Result = (IntPtr)HTLEFT;
                }
                else if (right)
                {
                    m.Result = (IntPtr)HTRIGHT;
                }
                else if (top)
                {
                    m.Result = (IntPtr)HTTOP;
                }
                else if (bottom)
                {
                    m.Result = (IntPtr)HTBOTTOM;
                }
                return;
            }
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_captureOverlayHotkeyRegistered)
        {
            try { UnregisterHotKey(Handle, CaptureOverlayHotkeyId); } catch { }
            _captureOverlayHotkeyRegistered = false;
        }
        base.OnHandleDestroyed(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_windowAnimating || _windowMaximized || WindowState != FormWindowState.Normal)
        {
            return;
        }

        int minWidth = MinimumSize.Width;
        int minHeight = MinimumSize.Height;
        if ((minWidth > 0 && Width < minWidth) || (minHeight > 0 && Height < minHeight))
        {
            Size = new Size(
                Math.Max(Width, minWidth),
                Math.Max(Height, minHeight));
        }
    }

    private async void OnFormLoad(object? sender, EventArgs e)
    {
        try
        {
            WriteStartupLog("OnFormLoad 开始");
            ApplyNativeWindowTransitions();
            // WebView2 默认会把用户数据放在 exe 同级的 .WebView2 目录；如果软件放在
            // Program Files 等只读目录，初始化会失败。固定放到当前用户的 LocalAppData。
            string webViewDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DLSSFrameGenEnabler",
                "WebView2");
            Directory.CreateDirectory(webViewDataFolder);
            CoreWebView2Environment webViewEnvironment =
                await CoreWebView2Environment.CreateAsync(null, webViewDataFolder, null);
            await _web.EnsureCoreWebView2Async(webViewEnvironment);
            CoreWebView2 core = _web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            string root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            core.SetVirtualHostNameToFolderMapping("app.local", root, CoreWebView2HostResourceAccessKind.Allow);
            core.WebMessageReceived += OnWebMessage;
            core.NavigationCompleted += (_, args) =>
            {
                if (!args.IsSuccess)
                {
                    return;
                }
                PushGames();
                _ = RefreshModBadgesAsync();
                if (_demoDialogMode)
                {
                    _ = DemoDialogAsync();
                }
                if (_demoSm86Mode)
                {
                    _ = DemoSm86Async();
                }
                if (_demoPage.Length > 0)
                {
                    _ = SwitchDemoPageAsync(_demoPage);
                }
                if (_demoDetectMode)
                {
                    _ = DemoDetectAsync();
                }
                if (_demoDarkMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.theme(true, 2)");
                }
                if (_demoEnglishMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.lang(true)");
                }
                if (_demoStartupMode)
                {
                    _ = ShowStartupNoticeAsync();
                }
                if (_demoBetaMode)
                {
                    _ = ShowBetaFeedbackAsync();
                }
                if (_demoBigMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.big(true)");
                }
                if (_demoOnMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.demoOn()");
                }
                if (_demoSelectMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.demoSelect()");
                }
                if (_demoBackupMode)
                {
                    _ = core.ExecuteScriptAsync("window.__beta && window.__beta.demoBackup()");
                }
                if (_demoCheckMode)
                {
                    _ = core.ExecuteScriptAsync("document.getElementById('btnCheckUpdate') && document.getElementById('btnCheckUpdate').click()");
                }
                if (_snapMode)
                {
                    _ = (_scanMode ? ScanThenSnapAsync() : SnapAsync());
                }
                else
                {
                    bool showStartupDialogs =
                        (_settings.ShowStartupDialog ||
                         (DLSSFrameGenEnabler_WinUI3.App.IsBeta && _settings.ShowBetaFeedback)) &&
                        !_demoDialogMode && !_demoSm86Mode && !_demoDetectMode &&
                        !_demoStartupMode && !_demoBetaMode && _demoPage.Length == 0;
                    _ = RunStartupSequenceAsync(showStartupDialogs);
                }
            };
            core.Navigate("https://app.local/index.html");
            WriteStartupLog("WebView2 初始化完成，开始导航");
        }
        catch (Exception ex)
        {
            WriteLog("OnFormLoad FAILED: " + ex.Message);
            WriteStartupLog("OnFormLoad FAILED: " + ex.Message);
            MessageBox.Show(
                "WebView2 初始化失败：\r\n" + ex.Message + "\r\n\r\n请确认已安装 Microsoft Edge WebView2 Runtime。\r\n\r\nWebView2 initialization failed: " + ex.Message + "\r\nMake sure Microsoft Edge WebView2 Runtime is installed.",
                "启动失败 / Startup Failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    // ---------------- 数据 ----------------

    private void LoadGames()
    {
        try
        {
            string source = File.Exists(StableGamesPath) ? StableGamesPath : OfficialGamesPath;
            if (File.Exists(source))
            {
                List<GameInfo>? list = JsonSerializer.Deserialize<List<GameInfo>>(File.ReadAllText(source));
                if (list != null)
                {
                    int originalCount = list.Count;
                    list = list.Where(g => !IsObsoleteGameEntry(g)).ToList();

                    // 旧列表里存在被重复转义成双反斜杠的路径；按归一化路径去重，
                    // 避免修正 8-Zip 后同一款 PBZ 出现两条记录。
                    var unique = new List<GameInfo>();
                    foreach (GameInfo g in list)
                    {
                        string gp = Norm(g.GamePath);
                        string ep = Norm(g.ExePath);
                        bool exists = unique.Any(x =>
                            (gp.Length > 0 && Norm(x.GamePath) == gp) ||
                            (ep.Length > 0 && Norm(x.ExePath) == ep));
                        if (!exists)
                        {
                            unique.Add(g);
                        }
                    }
                    _games.AddRange(unique);
                    // 旧存档没有原生 DLSS 标记：启动时迁移一次，按当前目录重新识别原生支持
                    bool supportChanged = false;
                    foreach (GameInfo g in _games)
                    {
                        if (!g.NativeSupportChecked)
                        {
                            bool oldFrame = g.SupportsFrameGen;
                            bool oldDlss = g.SupportsDlss;
                            GameScanner.RefreshNativeSupport(g);
                            if (oldFrame != g.SupportsFrameGen || oldDlss != g.SupportsDlss)
                            {
                                supportChanged = true;
                            }
                        }
                    }
                    if (unique.Count != originalCount || supportChanged)
                    {
                        SaveGames();
                    }
                }
            }
            SettingsService.WriteSaveDebug($"加载游戏列表，数量：{_games.Count}");
        }
        catch (Exception ex)
        {
            WriteLog("LoadGames FAILED: " + ex.Message);
            SettingsService.WriteSaveDebug("加载游戏列表失败：" + ex.Message + "\n" + ex.StackTrace);
        }
    }

    // 旧扫描把 PBZ 目录中的 8-Zip 控制台误识别成游戏，启动时清理历史条目
    private static bool IsObsoleteGameEntry(GameInfo game)
    {
        string name = (game.Name ?? "").Trim();
        string exe = Path.GetFileName(game.ExePath ?? "").ToLowerInvariant();
        return exe == "8za_v2.exe"
            || exe == "8za.exe"
            || name.Equals("8-Zip", StringComparison.OrdinalIgnoreCase)
            || name.Equals("8Zip", StringComparison.OrdinalIgnoreCase)
            || name.Equals("8 Zip", StringComparison.OrdinalIgnoreCase);
    }

    private void SaveGames()
    {
        try
        {
            string? dir = Path.GetDirectoryName(StableGamesPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            if (!_settings.RememberGames)
            {
                // 不记住列表：清掉已保存数据，下次启动为空
                File.WriteAllText(StableGamesPath, "[]");
                SettingsService.WriteSaveDebug("清空保存的游戏列表");
                return;
            }
            File.WriteAllText(StableGamesPath, JsonSerializer.Serialize(_games));
            SettingsService.WriteSaveDebug($"保存游戏列表，数量：{_games.Count}");
        }
        catch (Exception ex)
        {
            WriteLog("SaveGames FAILED: " + ex.Message);
            SettingsService.WriteSaveDebug("保存游戏列表失败：" + ex.Message + "\n" + ex.StackTrace);
        }
    }

    private static string Norm(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string original = path.Trim();
        string p = original;
        // 兼容旧数据里被重复转义的反斜杠（D:\\SteamLibrary）
        while (p.Contains("\\\\"))
        {
            p = p.Replace("\\\\", "\\");
        }
        // 保留 UNC 路径开头的 \\
        if (original.StartsWith("\\\\") && !p.StartsWith("\\\\"))
        {
            p = "\\" + p;
        }
        return p.TrimEnd('\\', '/').ToLowerInvariant();
    }

    private bool IsDuplicate(GameInfo game)
    {
        string gp = Norm(game.GamePath);
        string ep = Norm(game.ExePath);
        foreach (GameInfo x in _games)
        {
            if (Norm(x.GamePath) == gp && gp.Length > 0)
            {
                return true;
            }
            if (ep.Length > 0 && Norm(x.ExePath) == ep)
            {
                return true;
            }
        }
        return false;
    }

    // ---------------- 消息 ----------------

    private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        JsonElement root;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(e.WebMessageAsJson);
            root = doc.RootElement.Clone();
        }
        catch
        {
            return;
        }

        string type = root.TryGetProperty("type", out JsonElement t) ? (t.GetString() ?? "") : "";
        switch (type)
        {
            case "ready":
                PostAppInfo();
                PostSettings();
                PushGames();
                break;
            case "rescan":
                PushGames();
                break;
            case "scan":
                _ = RunScanAsync();
                break;
            case "detect":
                _ = DetectRunningAsync();
                break;
            case "openPath":
                string target = root.TryGetProperty("target", out JsonElement tp) ? (tp.GetString() ?? "") : "";
                OpenPath(target);
                break;
            case "refresh":
                _ = RefreshStatusAsync();
                break;
            case "addFolder":
                AddFolder();
                break;
            case "addExe":
                AddExe();
                break;
            case "exportLog":
                _ = ExportLogsAsync();
                break;
            case "configName":
                ApplyConfigName(root);
                break;
            case "troubleshootFiles":
                SendTroubleshootFiles(root);
                break;
            case "troubleshootRun":
                RunTroubleshoot(root);
                break;
            case "saveRemark":
                SaveRemark(root);
                break;
            case "clear":
                ClearGames();
                break;
            case "sm86save":
                SaveSm86(root);
                break;
            case "sm86reset":
                ResetSm86(root);
                break;
            case "action":
                string op = root.TryGetProperty("op", out JsonElement o) ? (o.GetString() ?? "") : "";
                string exe = root.TryGetProperty("exe", out JsonElement x) ? (x.GetString() ?? "") : "";
                _ = HandleActionAsync(op, exe);
                break;
            case "dialogResult":
                string id = root.TryGetProperty("id", out JsonElement i) ? (i.GetString() ?? "") : "";
                string? value = root.TryGetProperty("value", out JsonElement v) && v.ValueKind == JsonValueKind.String
                    ? v.GetString()
                    : null;
                CompleteDialog(id, value);
                break;
            case "setSetting":
                SetSetting(root);
                break;
            case "wallpaperPick":
                PickWallpaper();
                break;
            case "wallpaperReset":
                ResetWallpaper();
                break;
            case "backupOpen":
                OpenBackup();
                break;
            case "backupDelete":
                DeleteBackups(root);
                break;
            case "openUrl":
                OpenUrl(root);
                break;
            case "checkUpdate":
                _ = CheckUpdateAsync(true);
                break;
            case "smoothRefresh":
                _ = RefreshSmoothMotionAsync();
                break;
            case "smoothApply":
                _ = ApplySmoothMotionAsync(root);
                break;
            case "smoothReset":
                _ = ResetSmoothMotionAsync(root);
                break;
            case "smoothDeployMod":
                _ = DeploySmoothMotionModAsync(root);
                break;
            case "smoothRestoreMod":
                _ = RestoreSmoothMotionModAsync(root);
                break;
            case "smoothOpenLog":
                OpenSmoothMotionLog();
                break;
            case "smoothOpenMod":
                OpenSmoothMotionModFolder();
                break;
            case "smoothOpenModLog":
                OpenSmoothMotionModLog();
                break;
            case "hsfRefresh":
                _ = RefreshHsfAsync();
                break;
            case "hsfInstall":
                _ = InstallHsfAsync(root);
                break;
            case "hsfSwitchLanguage":
                _ = SwitchHsfLanguageAsync(root);
                break;
            case "hsfSetInstallMode":
                SetHsfInstallMode(root);
                break;
            case "hsfInstallLaunchPad":
                _ = InstallHsfLaunchPadAsync(root);
                break;
            case "hsfInstallMfg":
                _ = InstallHsfMfgAsync(root);
                break;
            case "hsfRestore":
                _ = RestoreHsfAsync(root);
                break;
            case "hsfOpenPatch":
                OpenHsfPatchFolder();
                break;
            case "hsfOpenGame":
                OpenHsfGameFolder(root);
                break;
            case "hsfOpenLog":
                OpenHsfLog(root);
                break;
            case "hsfOpenDocs":
                OpenUrl("https://github.com/Capt-Hunter/HSF");
                break;
            case "captureRefresh":
                PostCaptureState(root.TryGetProperty("windows", out JsonElement captureWindows) && captureWindows.GetBoolean());
                break;
            case "capturePickWindow":
                _ = PickCaptureWindowAsync();
                break;
            case "captureStart":
                _ = StartCaptureAsync(root);
                break;
            case "captureStop":
                _ = StopCaptureAsync();
                break;
            case "captureApply":
                _ = ApplyCaptureConfigAsync(root);
                break;
            case "captureMenu":
                CaptureMenu();
                break;
            case "captureFocus":
                CaptureFocus();
                break;
            case "captureOverlay":
                _ = ToggleCaptureOverlayAsync();
                break;
            case "captureOpenLog":
                OpenCaptureLog();
                break;
            case "downloadLatest":
                _ = DownloadFromGitHubAsync(_settings.GithubUrl);
                break;
            case "downloadPause":
                PauseDownload();
                break;
            case "downloadResume":
                ResumeDownload();
                break;
            case "downloadCancel":
                _ = CancelDownloadAsync(GetDownloadId(root));
                break;
            case "downloadOpenFolder":
                OpenDownloadFolder(GetDownloadId(root));
                break;
            case "downloadClear":
                ClearDownloadRecord(GetDownloadId(root));
                break;
            case "installDownloaded":
                _ = InstallDownloadedUpdateAsync(GetDownloadId(root));
                break;
            case "drag":
                BeginDragMove();
                break;
            case "minimize":
                _ = SendMessage(Handle, 0x0112, (IntPtr)0xF020, IntPtr.Zero);
                break;
            case "maximize":
                ToggleMaximize();
                break;
            case "close":
                Close();
                break;
        }
    }

    // ---------------- 弹窗 ----------------

    private sealed class DialogOption
    {
        public string Value { get; set; } = "";
        public string Label { get; set; } = "";
        public string Desc { get; set; } = "";
        public string Icon { get; set; } = "";
    }

    private sealed class DownloadJob
    {
        public string Id { get; set; } = "release";
        public string Kind { get; set; } = "release";
        public string FileName { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string TargetPath { get; set; } = "";
        public string PartialPath { get; set; } = "";
        public string ReleaseVersion { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public long TotalBytes { get; set; }
        public long DownloadedBytes { get; set; }
        public DateTime StartedAt { get; set; } = DateTime.UtcNow;
        public bool Paused { get; set; }
        public bool Cancelled { get; set; }
        public bool Completed { get; set; }
        public CancellationTokenSource? ReadCts { get; set; }
        public Task? Task { get; set; }
    }

    private sealed class LaunchPadDownloadJob
    {
        public string Id { get; set; } = "";
        public string GameExe { get; set; } = "";
        public string GameName { get; set; } = "";
        public string FileName { get; set; } = "";
        public string TargetPath { get; set; } = "";
        public long TotalBytes { get; set; }
        public long DownloadedBytes { get; set; }
        public DateTime StartedAt { get; set; } = DateTime.UtcNow;
        public bool Cancelled { get; set; }
        public bool Completed { get; set; }
        public CancellationTokenSource Cts { get; } = new CancellationTokenSource();
    }

    private Task<string?> ShowChoiceAsync(string title, string text, List<(string, string, string)> options)
    {
        List<DialogOption> list = new List<DialogOption>();
        foreach ((string value, string label, string desc) in options)
        {
            list.Add(new DialogOption { Value = value, Label = label, Desc = desc });
        }
        return ShowDialogAsync(title, text, list);
    }

    private Task<string?> ShowDialogAsync(string title, string text, List<DialogOption> options)
    {
        int seq = ++_dialogSeq;
        string dialogId = "d" + seq;
        TaskCompletionSource<string?> tcs = new TaskCompletionSource<string?>();
        _dialogs[dialogId] = tcs;

        List<object> optionsPayload = new List<object>();
        foreach (DialogOption option in options)
        {
            optionsPayload.Add(new { value = option.Value, label = option.Label, desc = option.Desc, icon = option.Icon });
        }

        PostJson(new { type = "dialog", id = dialogId, title, text, options = optionsPayload });
        return tcs.Task;
    }

    private void CompleteDialog(string id, string? value)
    {
        if (id.Length == 0)
        {
            return;
        }
        TaskCompletionSource<string?>? tcs = _dialogs.TryGetValue(id, out TaskCompletionSource<string?>? found)
            ? found
            : null;
        if (tcs == null)
        {
            return;
        }
        _dialogs.Remove(id);
        tcs.TrySetResult(value);
    }

    private void ShowProgress(string text)
    {
        PostJson(new { type = "progress", text });
    }

    private void HideProgress()
    {
        PostJson(new { type = "progressHide" });
    }

    private void PostJson(object payload)
    {
        try
        {
            _web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
        }
        catch
        {
        }
    }

    private static string GetDownloadId(JsonElement root)
    {
        return root.TryGetProperty("id", out JsonElement idElement)
            ? (idElement.GetString() ?? "release")
            : "release";
    }

    private async Task DemoDialogAsync()
    {
        await Task.Delay(900);
        await ShowChoiceAsync(
            Lang("安装多帧生成", "Install Frame Generation"),
            Lang("请选择安装模式", "Choose an installation mode"),
            new List<(string, string, string)>
            {
                ("classic", Lang("经典模式", "Classic mode"), Lang("替换 nvngx_dlssg.dll，兼容性最好，适合老驱动", "Replaces nvngx_dlssg.dll — best compatibility, good for older drivers")),
                ("advanced", Lang("高级模式（推荐）", "Advanced mode (recommended)"), Lang("安装后可在下方「配置多帧生成」里调整补丁方案", "After installation you can tune the patch scheme under \"Configure\""))
            });
    }

    // ---------------- 开关业务 ----------------

    private async Task HandleActionAsync(string op, string exe)
    {
        GameInfo? game = null;
        foreach (GameInfo g in _games)
        {
            if (Norm(g.ExePath) == Norm(exe))
            {
                game = g;
                break;
            }
        }
        if (game == null)
        {
            PostStatus("找不到这个游戏，请刷新状态后重试");
            return;
        }

        if (op == "launch")
        {
            LaunchGame(game);
            return;
        }
        if (op == "openFolder")
        {
            OpenGameFolder(game);
            return;
        }
        if (op == "remove")
        {
            RemoveGame(game);
            return;
        }

        if (_busy)
        {
            PostStatus("还有操作正在进行，请稍候再试");
            return;
        }

        _busy = true;
        try
        {
            if (op == "frame")
            {
                await ToggleFrameGenAsync(game);
            }
            else if (op == "dlss5")
            {
                await ToggleDlss5Async(game);
            }
            else if (op == "restore")
            {
                await RestoreAllAsync(game);
            }
            else if (op == "sm86cfg")
            {
                await OpenSm86ConfigAsync(game);
            }
            else if (op == "repairGraphics")
            {
                await RepairGraphicsOptionsAsync(game);
            }
        }
        catch (Exception ex)
        {
            HideProgress();
            WriteLog("action " + op + " FAILED: " + ex);
            PostStatus("操作失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task RepairGraphicsOptionsAsync(GameInfo game)
    {
        GraphicsRepairKind kind = GraphicsOptionsRepairService.GetKind(game);
        if (kind == GraphicsRepairKind.None)
        {
            PostStatus("该游戏暂不支持一键修复显卡选项");
            return;
        }

        if (ProcessDetector.IsGameRunning(game.ExePath))
        {
            await ShowChoiceAsync(
                Lang("请先退出游戏", "Exit the Game First"),
                Lang("检测到游戏正在运行。请先完全退出游戏（包括启动器后台进程），再执行一键修复。",
                    "The game is running. Fully exit the game (including launcher processes) before repairing graphics options."),
                new List<(string, string, string)>
                {
                    ("ok", Lang("知道了", "OK"), "")
                });
            return;
        }

        bool is2077 = kind == GraphicsRepairKind.Cyberpunk2077;
        string title = Lang("一键修复显卡选项", "Repair Graphics Options");
        string text = is2077
            ? Lang(
                "将修复《赛博朋克2077》的 NVIDIA DLSS / 帧生成选项：\n\n" +
                "1. 备份并重置玩家设置文件 UserSettings.json（画质、按键等会恢复默认，不影响存档）；\n" +
                "2. 还原 DFGE 多帧生成补丁，并移走残留的 DLSS/FSR 覆盖文件；\n" +
                "3. 修复完成后启动游戏一次生成默认设置，直接退出后再次启动即可检查选项。\n\n" +
                "确定继续吗？",
                "This will repair NVIDIA DLSS / Frame Generation options for Cyberpunk 2077:\n\n" +
                "1. Back up and reset UserSettings.json (graphics and key bindings reset, saves untouched);\n" +
                "2. Restore the DFGE frame generation patch and quarantine leftover DLSS/FSR override files;\n" +
                "3. Launch the game once to regenerate default settings, exit, then relaunch to check the options.\n\nContinue?")
            : Lang(
                "将修复《巫师3：狂猎 重制版》的 NVIDIA DLSS / 帧生成选项：\n\n" +
                "1. 备份并重置设置文件 dx12user.settings 和 user.settings（画质、按键等会恢复默认，不影响存档）；\n" +
                "2. 还原 DFGE 多帧生成补丁，并移走残留的 DLSS/FSR 覆盖文件；\n" +
                "3. 自动切换为 DX12 主程序 bin\\x64_dx12\\witcher3.exe；启动游戏一次生成默认设置，直接退出后再次启动即可检查选项。\n\n" +
                "确定继续吗？",
                "This will repair NVIDIA DLSS / Frame Generation options for The Witcher 3 Remastered:\n\n" +
                "1. Back up and reset dx12user.settings and user.settings (graphics and key bindings reset, saves untouched);\n" +
                "2. Restore the DFGE frame generation patch and quarantine leftover DLSS/FSR override files;\n" +
                "3. Switch to the DX12 executable bin\\x64_dx12\\witcher3.exe; launch once to regenerate settings, exit, then relaunch.\n\nContinue?");

        string? confirm = await ShowChoiceAsync(title, text, new List<(string, string, string)>
        {
            ("yes", Lang("开始修复", "Start Repair"), Lang("自动备份并执行修复", "Back up and repair automatically")),
            ("no", Lang("取消", "Cancel"), Lang("保持现状", "Keep everything as is"))
        });
        if (confirm != "yes")
        {
            return;
        }

        ShowProgress(Lang("正在修复显卡选项…", "Repairing graphics options…"));
        GraphicsRepairResult result = await Task.Run(() => GraphicsOptionsRepairService.Repair(game));
        HideProgress();

        if (!string.IsNullOrWhiteSpace(result.UpdatedExePath)
            && !string.Equals(result.UpdatedExePath, game.ExePath, StringComparison.OrdinalIgnoreCase))
        {
            game.ExePath = result.UpdatedExePath!;
        }
        if (result.DfgeRestoreAttempted && result.DfgeRestored)
        {
            game.FrameGenEnabled = false;
            game.FrameGenMode = "";
        }
        SaveGames();
        PushGames();
        PostSettings();
        _ = RefreshModBadgesAsync();

        PostStatus(result.Success ? "显卡选项修复完成" : "显卡选项修复未完成");
        string summary = BuildGraphicsRepairSummary(result);
        string? next = await ShowChoiceAsync(
            Lang(result.Success ? "显卡选项修复完成" : "显卡选项修复未完成", result.Success ? "Graphics Options Repaired" : "Graphics Repair Incomplete"),
            summary,
            new List<(string, string, string)>
            {
                ("launch", Lang("立即启动游戏", "Launch Game"), Lang("启动一次生成默认设置后退出，再重新启动", "Launch once to regenerate settings, then exit and relaunch")),
                ("ok", Lang("稍后手动启动", "Later"), Lang("关闭窗口，稍后自己启动游戏", "Close this dialog and launch the game later"))
            });

        if (result.Success && next == "launch")
        {
            LaunchGame(game);
        }
    }

    private static string BuildGraphicsRepairSummary(GraphicsRepairResult result)
    {
        List<string> lines = new List<string>();
        bool en = Translator.IsEnglish;
        if (!result.Success && !string.IsNullOrWhiteSpace(result.Error))
        {
            lines.Add((en ? "Error: " : "错误：") + result.Error);
        }
        if (result.ResetFiles.Count > 0)
        {
            lines.Add(en
                ? "· Backed up and reset settings: " + string.Join(", ", result.ResetFiles)
                : "· 已备份并重置设置：" + string.Join("、", result.ResetFiles));
        }
        else
        {
            lines.Add(en
                ? "· No existing settings file found; the game will recreate defaults."
                : "· 未发现原有设置文件，游戏下次启动会自动生成默认设置。");
        }
        if (result.DfgeRestoreAttempted)
        {
            lines.Add(result.DfgeRestored
                ? (en ? "· Restored the DFGE frame generation patch." : "· 已还原 DFGE 多帧生成补丁。")
                : (en ? "· DFGE patch restore was incomplete." : "· DFGE 多帧生成补丁还原未完成。"));
        }
        if (result.QuarantinedItems.Count > 0)
        {
            lines.Add((en ? "· Quarantined leftovers: " : "· 已移走残留覆盖项：") + string.Join(", ", result.QuarantinedItems));
        }
        if (!string.IsNullOrWhiteSpace(result.UpdatedExePath))
        {
            lines.Add((en ? "· Switched to DX12 executable: " : "· 已切换为 DX12 主程序：") + result.UpdatedExePath);
        }
        foreach (string warning in result.Warnings)
        {
            lines.Add((en ? "· Note: " : "· 提示：") + warning);
        }
        if (!string.IsNullOrWhiteSpace(result.BackupDir))
        {
            lines.Add((en ? "· Backup folder: " : "· 备份位置：") + result.BackupDir);
        }
        if (result.Success)
        {
            lines.Add("");
            lines.Add(en
                ? "Next: launch the game once and reach the main menu, then exit without changing graphics settings. Launch again, enable DLSS Super Resolution first, apply/exit, then enable Frame Generation."
                : "下一步：先启动游戏一次，进入主菜单后直接退出（不要改画质设置）；再次启动游戏，进入设置先开启 DLSS 超分，应用或退出后再开启帧生成。");
        }
        return string.Join("\n", lines);
    }

    private async Task ToggleFrameGenAsync(GameInfo game)
    {
        if (game.FrameGenEnabled)
        {
            string? confirm = await ShowChoiceAsync(
                Lang("还原多帧生成", "Restore Frame Generation"),
                Lang("将删除本次安装的多帧生成补丁并恢复备份文件。确定继续吗？", "This will remove the installed frame generation patch and restore the backup files. Continue?"),
                new List<(string, string, string)>
                {
                    ("yes", Lang("确定还原", "Restore"), Lang("删除补丁文件，恢复原始文件", "Remove patch files and restore originals")),
                    ("no", Lang("取消", "Cancel"), Lang("保持现状", "Keep everything as is"))
                });
            if (confirm != "yes")
            {
                return;
            }

            ShowProgress(Lang("正在还原多帧生成…", "Restoring frame generation…"));
            bool restored = await Task.Run(() => FilePatcher.RestoreFrameGen(game));
            HideProgress();
            if (restored)
            {
                game.FrameGenEnabled = false;
                SaveGames();
                PushGames();
                PostSettings();
                PostStatus("多帧生成已还原");
            }
            else
            {
                PostStatus("还原失败：没有找到备份记录，或有补丁文件被占用。请先完全关闭游戏（包括 UnityCrashHandler64 等残留进程）后再点一次还原");
            }
            return;
        }

        // 只有原生支持多帧生成的游戏才能选择经典 / SM86；只支持 DLSS 或不支持 DLSS 的游戏只能使用 MFG 方案
        if (!game.SupportsFrameGen)
        {
            string? mfgOnly = await ShowChoiceAsync(
                Lang("安装 MFG 多帧生成", "Install MFG Frame Generation"),
                Lang("该游戏没有原生多帧生成，只能选择 MFG 方案，不能使用 SM86 方案。将按 MFGUnlocker 1.8.1 官方结构安装（version.dll + RTXMFG-Streamline 场景流，不再覆盖游戏原生 DLSS 模型文件），确定继续吗？",
                    "This game has no native Frame Generation and can only use the MFG scheme; SM86 is not available. The official MFG 1.8.1 layout will be installed (version.dll + RTXMFG-Streamline scene feed, without overwriting native DLSS model files). Continue?"),
                new List<(string, string, string)>
                {
                    ("mfg", Lang("安装 MFG 方案", "Install MFG scheme"), Lang("部署 MFG 1.8.1 官方文件（version.dll + RTXMFG-Streamline）", "Deploy official MFG 1.8.1 files (version.dll + RTXMFG-Streamline)")),
                    ("no", Lang("取消", "Cancel"), Lang("保持现状", "Keep everything as is"))
                });
            if (mfgOnly == "mfg")
            {
                await InstallMfgFrameGenAsync(game);
            }
            return;
        }

        string? mode = await ShowChoiceAsync(
            Lang("安装多帧生成", "Install Frame Generation"),
            Lang("请选择安装模式", "Choose an installation mode"),
            new List<(string, string, string)>
            {
                ("classic", Lang("经典模式", "Classic mode"), Lang("替换 nvngx_dlssg.dll，兼容性最好，适合老驱动", "Replaces nvngx_dlssg.dll — best compatibility, good for older drivers")),
                ("advanced", Lang("高级模式（推荐）", "Advanced mode (recommended)"), Lang("可选 MFG 方案或 SM86 方案", "Choose either the MFG scheme or the SM86 scheme"))
            });
        if (mode == null)
        {
            return;
        }

        if (mode == "classic")
        {
            ShowProgress(Lang("正在安装经典多帧生成…", "Installing classic frame generation…"));
            bool ok = await Task.Run(() => FilePatcher.InstallClassicFrameGen(game));
            HideProgress();
            if (ok)
            {
                game.FrameGenEnabled = true;
                SaveGames();
                PushGames();
                PostSettings();
                PostStatus("经典多帧生成安装完成");
            }
            else
            {
                PostStatus("安装失败，请检查游戏目录权限");
            }
            return;
        }

        string? method = await ShowChoiceAsync(
            Lang("选择高级多帧生成方案", "Choose an advanced frame generation scheme"),
            Lang("MFG 方案与 SM86 方案只能二选一开启", "MFG and SM86 can only be enabled one at a time"),
            new List<(string, string, string)>
            {
                ("mfg", Lang("MFG 方案", "MFG scheme"), Lang("画质与帧率比较均衡，原生多帧生成游戏只部署 MFGUnlocker DLL", "Balanced image quality and frame rate; native Frame Gen games only receive the MFGUnlocker DLL")),
                ("sm86", Lang("SM86 方案（推荐）", "SM86 scheme (recommended)"), Lang("不替换游戏原文件，附带内核优化，可自由搭配 DLSS 超分 + XeSS 补帧", "Does not replace original files, includes kernel optimizations, and can pair DLSS upscaling with XeSS frame generation"))
            });
        if (method == null)
        {
            return;
        }

        if (method == "mfg")
        {
            await InstallMfgFrameGenAsync(game);
        }
        else if (method == "sm86")
        {
            ShowProgress(Lang("正在安装 SM86 多帧生成…", "Installing SM86 frame generation…"));
            bool ok = await Task.Run(() => FilePatcher.InstallAdvancedSM86FrameGen(game));
            HideProgress();
            if (ok)
            {
                game.FrameGenEnabled = true;
                SaveGames();
                PushGames();
                PostSettings();
                PostStatus("SM86 多帧生成安装完成，可在下方「配置多帧生成」调整参数");
            }
            else
            {
                PostStatus("安装失败，请检查游戏目录权限");
            }
        }
    }

    private async Task InstallMfgFrameGenAsync(GameInfo game)
    {
        // 旧版安装识别：安装选项已不再提供 2.0.0，这里只拦住旧配置直接叠 MFG。
        if (game.Dlss5Enabled && game.GitcVersion == "2.0.0")
        {
            string? warn = await ShowChoiceAsync(
                Lang("兼容性提醒", "Compatibility warning"),
                Lang("检测到旧版 GITC DLSS5 安装。旧版与 MFG 方案同时开启会导致游戏崩溃，建议先还原 DLSS5 并重装 2.1.0。仍要继续安装 MFG 吗？",
                    "A legacy GITC DLSS5 installation was detected. Enabling MFG with it will crash the game. Restore DLSS5 and install 2.1.0. Continue installing MFG anyway?"),
                new List<(string, string, string)>
                {
                    ("go", Lang("仍要继续", "Continue anyway"), Lang("自行承担崩溃风险", "You accept the crash risk")),
                    ("no", Lang("取消安装", "Cancel"), Lang("返回列表", "Return to the list"))
                });
            if (warn != "go")
            {
                return;
            }
        }

        bool smoothMotionDisabled = false;
        try
        {
            SmoothMotionNvapi.ProbeResult smProbe = await Task.Run(() => SmoothMotionNvapi.Probe());
            if (smProbe.Available && smProbe.SmoothMotionSupported)
            {
                List<SmoothMotionNvapi.GameState> smStates = await Task.Run(() =>
                    SmoothMotionNvapi.ReadGames(new[]
                    {
                        new SmoothMotionNvapi.GameRef { Exe = game.ExePath, Name = game.Name }
                    }));
                SmoothMotionNvapi.GameState? smState = smStates.FirstOrDefault();
                if (smState != null && smState.Enabled)
                {
                    string? smChoice = await ShowChoiceAsync(
                        Lang("检测到 Smooth Motion 冲突", "Smooth Motion conflict detected"),
                        Lang(
                            "NVIDIA App 的“平滑运动 (Smooth Motion)”已对《" + game.Name + "》开启。Smooth Motion 与 MFG 多帧生成同时开启会在启动游戏时崩溃。\n\n是否关闭该游戏的 Smooth Motion 并继续安装 MFG？",
                            "NVIDIA App Smooth Motion is enabled for \"" + game.Name + "\". Running Smooth Motion together with MFG frame generation crashes the game on launch.\n\nTurn off Smooth Motion for this game and continue installing MFG?"),
                        new List<(string, string, string)>
                        {
                            ("disable", Lang("关闭并继续", "Disable and continue"), Lang("自动关闭该游戏的 Smooth Motion", "Disable Smooth Motion for this game")),
                            ("no", Lang("取消安装", "Cancel"), Lang("保留 Smooth Motion，不安装 MFG", "Keep Smooth Motion, do not install MFG"))
                        });
                    if (smChoice != "disable")
                    {
                        return;
                    }

                    ShowProgress(Lang("正在关闭 Smooth Motion…", "Disabling Smooth Motion…"));
                    SmoothMotionNvapi.ApplyResult smResult = await Task.Run(() =>
                        SmoothMotionNvapi.Apply(game.ExePath, game.Name, false, smState.ApiMask));
                    HideProgress();
                    if (!smResult.Success)
                    {
                        PostStatus("关闭 Smooth Motion 失败，请先完全退出游戏，或在 NVIDIA App 中手动关闭平滑运动后重试");
                        return;
                    }
                    smoothMotionDisabled = true;
                }
            }
        }
        catch
        {
        }

        ShowProgress(Lang("正在安装 MFG 多帧生成…", "Installing MFG frame generation…"));
        bool ok = await Task.Run(() => FilePatcher.InstallAdvancedFrameGen(game));
        HideProgress();
        if (ok)
        {
            game.FrameGenEnabled = true;
            SaveGames();
            PushGames();
            PostSettings();
            PostStatus(smoothMotionDisabled ? "已关闭 Smooth Motion 并安装 MFG 多帧生成" : "MFG 多帧生成安装完成");
        }
        else
        {
            PostStatus("安装失败，请检查游戏目录权限");
        }
    }

    private async Task ToggleDlss5Async(GameInfo game)
    {
        if (game.Dlss5Enabled)
        {
            string? confirm = await ShowChoiceAsync(
                Lang("还原 DLSS5", "Restore DLSS5"),
                Lang("将删除 GITC DLSS5 相关文件并恢复备份。确定继续吗？", "This will remove GITC DLSS5 files and restore the backups. Continue?"),
                new List<(string, string, string)>
                {
                    ("yes", Lang("确定还原", "Restore"), Lang("删除 GITC 文件并恢复原文件", "Remove GITC files and restore originals")),
                    ("no", Lang("取消", "Cancel"), Lang("保持现状", "Keep everything as is"))
                });
            if (confirm != "yes")
            {
                return;
            }

            ShowProgress(Lang("正在还原 GITC DLSS5…", "Restoring GITC DLSS5…"));
            bool restored = await Task.Run(() => FilePatcher.RestoreGITCDLSS5(game));
            HideProgress();
            if (restored)
            {
                game.Dlss5Enabled = false;
                game.GitcVersion = FilePatcher.CurrentGitcVersion;
                SaveGames();
                PushGames();
                PostSettings();
                PostStatus("DLSS5 已还原");
            }
            else
            {
                PostStatus("还原失败，可能没有找到备份记录");
            }
            return;
        }

        GpuInfo gpu = GpuDetector.DetectPrimaryGpu();
        if (!gpu.IsNvidia)
        {
            await ShowChoiceAsync(
                Lang("显卡提示", "GPU notice"),
                Lang("GITC DLSS5 仅支持 NVIDIA RTX 系列显卡。" + (gpu.IsAmd ? "\n\nAMD 显卡请打开软件目录下的 Patches\\AMD方案 文件夹，用 NeuralHub 独立工具开启。" : ""),
                    "GITC DLSS5 only supports NVIDIA RTX graphics cards." + (gpu.IsAmd ? "\n\nFor AMD GPUs, open the Patches\\AMD方案 folder in the app directory and use the standalone NeuralHub tool." : "")),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            return;
        }

        string? api = await ShowChoiceAsync(
            Lang("选择渲染 API", "Choose a rendering API"),
            Lang("不确定时选 DX12（绝大多数现代游戏）", "Choose DX12 if unsure (most modern games)"),
            new List<(string, string, string)>
            {
                ("dx12", "DX12", Lang("适用于 DX12 游戏（推荐）", "For DX12 games (recommended)")),
                ("dx9", "DX9", Lang("适用于 DX9 老游戏", "For older DX9 games")),
                ("vulkan", "Vulkan", Lang("适用于 Vulkan 游戏", "For Vulkan games"))
            });
        if (api == null)
        {
            return;
        }

        string installSubDir = "";
        bool is32bit = false;
        if (api == "dx9")
        {
            string? installMode = await ShowChoiceAsync(
                Lang("选择安装方式", "Choose an installation method"),
                Lang("起源引擎游戏（如半条命 2）需要装到 bin 子目录", "Source engine games (e.g. Half-Life 2) must be installed into the bin subfolder"),
                new List<(string, string, string)>
                {
                    ("std", Lang("通用安装", "Standard install"), Lang("安装到游戏 exe 目录", "Install into the game exe folder")),
                    ("src", Lang("起源引擎安装", "Source engine install"), Lang("安装到 bin 子目录", "Install into the bin subfolder"))
                });
            if (installMode == null)
            {
                return;
            }
            if (installMode == "src")
            {
                installSubDir = "bin";
            }

            string? bit = await ShowChoiceAsync(
                Lang("选择游戏位数", "Choose the game architecture"),
                Lang("老 DX9 游戏多为 32 位", "Older DX9 games are usually 32-bit"),
                new List<(string, string, string)>
                {
                    ("32", Lang("32 位游戏", "32-bit game"), Lang("老 DX9 游戏选这个", "Choose this for older DX9 games")),
                    ("64", Lang("64 位游戏", "64-bit game"), Lang("现代游戏选这个", "Choose this for modern games"))
                });
            if (bit == null)
            {
                return;
            }
            is32bit = bit == "32";
        }

        string? gpuChoice = await ShowChoiceAsync(
            Lang("选择显卡型号", "Choose a GPU model"),
            Lang("用于安装对应显卡的 DLSS NR 模型", "Used to install the matching DLSS NR model"),
            new List<(string, string, string)>
            {
                ("2030", Lang("RTX 20/30 系", "RTX 20/30 series"), Lang("适用于 RTX 20 系和 30 系显卡", "For RTX 20 and 30 series cards")),
                ("40", Lang("RTX 40 系", "RTX 40 series"), Lang("适用于 RTX 40 系显卡", "For RTX 40 series cards")),
                ("50", Lang("RTX 50 系", "RTX 50 series"), Lang("适用于 RTX 50 系显卡", "For RTX 50 series cards"))
            });
        if (gpuChoice == null)
        {
            return;
        }

        ShowProgress(Lang("正在安装 GITC DLSS5 基础文件…", "Installing GITC DLSS5 base files…"));
        bool installed = false;
        string error = "";
        try
        {
            installed = await Task.Run(() =>
                FilePatcher.InstallGITCDLSS5_Base(game, api, installSubDir, is32bit));
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }
        if (!installed)
        {
            HideProgress();
            PostStatus("基础文件安装失败：" + error);
            return;
        }

        ShowProgress(Lang("正在安装对应显卡的 DLSS NR 模型…", "Installing the matching DLSS NR model…"));
        bool nrOk = await Task.Run(() => FilePatcher.InstallGITCDLSS5_DLSSNR(game, gpuChoice, installSubDir));
        HideProgress();

        if (nrOk)
        {
            game.Dlss5Enabled = true;
            game.GitcVersion = FilePatcher.CurrentGitcVersion;
            SaveGames();
            PushGames();
            PostSettings();
            PostStatus($"GITC DLSS5 {FilePatcher.CurrentGitcVersion} 安装成功，进游戏按 Home 打开菜单并手动开启 NR（默认关闭）");
        }
        else
        {
            PostStatus("DLSS NR 模型安装失败");
        }
    }

    private async Task RestoreAllAsync(GameInfo game)
    {
        if (!game.FrameGenEnabled && !game.Dlss5Enabled && !game.Dx9Dlss5Enabled)
        {
            await ShowChoiceAsync(
                Lang("无需还原", "Nothing to restore"),
                Lang("这个游戏当前没有开启任何补丁。", "No patches are currently enabled for this game."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            return;
        }

        string? confirm = await ShowChoiceAsync(
            Lang("一键还原", "Restore everything"),
            Lang("将删除多帧生成与 DLSS5 的补丁文件并恢复备份，确定继续吗？", "This will remove frame generation and DLSS5 patch files and restore backups. Continue?"),
            new List<(string, string, string)>
            {
                ("yes", Lang("确定还原", "Restore"), Lang("恢复全部原始文件", "Restore all original files")),
                ("no", Lang("取消", "Cancel"), Lang("保持现状", "Keep everything as is"))
            });
        if (confirm != "yes")
        {
            return;
        }

        ShowProgress(Lang("正在还原…", "Restoring…"));
        bool frameRestoreOk = true;
        await Task.Run(() =>
        {
            if (game.FrameGenEnabled)
            {
                try { frameRestoreOk = FilePatcher.RestoreFrameGen(game); } catch { frameRestoreOk = false; }
            }
            if (game.Dlss5Enabled || game.Dx9Dlss5Enabled)
            {
                try { FilePatcher.RestoreGITCDLSS5(game); } catch { }
            }
        });
        HideProgress();

        try
        {
            string exeDir = Path.GetDirectoryName(game.ExePath) ?? game.GamePath;
            game.FrameGenEnabled = GameScanner.CheckFrameGenEnabled(game.GamePath, exeDir);
            game.Dlss5Enabled = GameScanner.CheckDLSS5Enabled(game.GamePath, exeDir);
            game.Dx9Dlss5Enabled = GameScanner.CheckDX9DLSS5Enabled(game.GamePath, exeDir);
        }
        catch
        {
        }

        SaveGames();
        PushGames();
        PostSettings();
        if (!frameRestoreOk)
        {
            PostStatus("还原未完成：没有找到备份记录，或部分补丁文件被游戏进程占用。请完全关闭游戏（包括 UnityCrashHandler64）后再点一次还原");
        }
        else
        {
            PostStatus("已还原，状态已重新检测");
        }
    }

    // ---------------- 运行中游戏检测 ----------------
    private async Task DetectRunningAsync()
    {
        List<ProcessDetector.GameProcessInfo> running;
        try
        {
            running = ProcessDetector.GetRunningGames();
        }
        catch (Exception ex)
        {
            PostStatus("检测失败：" + ex.Message);
            return;
        }

        List<ProcessDetector.GameProcessInfo> candidates = new List<ProcessDetector.GameProcessInfo>();
        foreach (ProcessDetector.GameProcessInfo p in running)
        {
            bool already = false;
            foreach (GameInfo g in _games)
            {
                if (Norm(g.ExePath) == Norm(p.ExePath))
                {
                    already = true;
                    break;
                }
            }
            if (!already)
            {
                candidates.Add(p);
            }
        }
        if (candidates.Count > 20)
        {
            candidates = candidates.GetRange(0, 20);
        }

        if (candidates.Count == 0)
        {
            await ShowChoiceAsync(
                Lang("没有检测到", "Nothing detected"),
                Lang("没有发现可添加的运行中游戏进程。已经在列表里的游戏不会重复显示。", "No running game processes were found. Games already in the list are not shown again."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            return;
        }

        List<DialogOption> opts = new List<DialogOption>();
        for (int i = 0; i < candidates.Count; i++)
        {
            ProcessDetector.GameProcessInfo p = candidates[i];
            string desc = Path.GetFileName(p.ExePath);
            if (p.WindowTitle.Length > 0)
            {
                desc = p.WindowTitle + "  ·  " + desc;
            }
            desc += "  ·  " + p.MemoryMB + " MB";
            opts.Add(new DialogOption
            {
                Value = "i" + i,
                Label = p.GameName,
                Desc = desc,
                Icon = p.IconDataUrl
            });
        }
        opts.Add(new DialogOption { Value = "cancel", Label = Lang("先不添加", "Don't add"), Desc = Lang("不会修改列表", "The list will not be changed") });

        string? pick = await ShowDialogAsync(
            Lang("检测到 " + candidates.Count + " 个运行中的程序", candidates.Count + " running programs detected"),
            Lang("选择要添加进列表的游戏（按游戏特征和内存排序）：", "Select games to add to the list (sorted by game traits and memory):"),
            opts);

        if (pick == null || pick == "cancel")
        {
            return;
        }
        int index = int.Parse(pick.Substring(1));
        GameInfo? game = GameScanner.AddGameByExe(candidates[index].ExePath);
        if (game == null)
        {
            PostStatus("添加失败，这个 exe 没能识别成游戏");
            return;
        }
        if (IsDuplicate(game))
        {
            PostStatus("这个游戏已经在列表里了");
            return;
        }

        _games.Add(game);
        SaveGames();
        PushGames();
        PostStatus("已添加：" + GameDisplayName(game));
        await ShowChoiceAsync(
            Lang("游戏正在运行", "Game is running"),
            Lang("已添加：" + game.Name + "\n\n请先在游戏设置里开启 DLSS / 帧生成，然后完全退出游戏，再安装补丁；文件被占用会导致安装失败。",
                "Added: " + game.Name + "\n\nEnable DLSS / frame generation in the game settings first, then fully exit the game before installing the patch; locked files will cause installation to fail."),
            new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
    }

    private async Task SwitchDemoPageAsync(string page)
    {
        await Task.Delay(700);
        try
        {
            string js = "(function(){var b=document.querySelector('.nav-item[data-page=\"" + page + "\"]');if(b){b.click();return;}if(window.__beta&&window.__beta.page){window.__beta.page(\"" + page + "\");}})()";
            await _web.ExecuteScriptAsync(js);
            if (_demoScrollEnd)
            {
                await Task.Delay(400);
                await _web.ExecuteScriptAsync("(function(){var ps=document.querySelectorAll('.page-pane');for(var i=0;i<ps.length;i++){if(!ps[i].classList.contains('hidden')){ps[i].scrollTop=ps[i].scrollHeight;}}})()");
            }
        }
        catch
        {
        }
    }

    // ---------------- 应用信息 / 打开路径 ----------------

    private void PostAppInfo()
    {
        PostJson(new
        {
            type = "appinfo",
            version = Application.ProductVersion,
            isBeta = DLSSFrameGenEnabler_WinUI3.App.IsBeta,
            dataPath = StableGamesPath,
            dataDir = Path.GetDirectoryName(StableGamesPath) ?? "",
            logPath = Path.Combine(AppContext.BaseDirectory, "error.log"),
            installPath = _installRoot
        });
    }

    private void PostCaptureState(bool includeWindows)
    {
        CaptureHostService.CaptureSnapshot s = CaptureHostService.GetSnapshot(includeWindows);
        if (!s.Running && _captureWindowMinimized)
        {
            // Host 自己退出（热键停止或崩溃）时，不能把主界面永久留在最小化状态。
            RestoreMainWindowAfterCapture();
        }
        List<object> windows = new List<object>();
        foreach (CaptureHostService.CaptureWindowInfo w in s.Windows)
        {
            windows.Add(new
            {
                hwnd = w.Hwnd,
                pid = w.Pid,
                process = w.ProcessName,
                title = w.Title,
                exe = w.ExePath,
                width = w.Width,
                height = w.Height,
                minimized = w.Minimized,
                icon = CaptureWindowIcon(w.ExePath)
            });
        }
        PostJson(new
        {
            type = "captureState",
            running = s.Running,
            overlayHidden = s.OverlayHidden,
            engineExists = s.EngineExists,
            engineVersion = s.EngineVersion,
            enginePath = s.EnginePath,
            licenseOk = s.LicenseOk,
            sourceOk = s.SourceOk,
            pid = s.Pid,
            windowTitle = s.WindowTitle,
            statusFresh = s.StatusFresh,
            refreshHz = Math.Round(s.RefreshHz, 1),
            captureFps = Math.Round(s.CaptureFps, 1),
            presentFps = Math.Round(s.PresentFps, 1),
            dxgiFps = Math.Round(s.DxgiFps, 1),
            presentMs = Math.Round(s.PresentMs, 2),
            waitMs = Math.Round(s.WaitMs, 2),
            interval = s.Interval,
            focus = s.Focus,
            capHint = s.CapHint,
            capFps = Math.Round(s.CapFps, 1),
            depthState = s.DepthState,
            depthWidth = s.DepthWidth,
            depthHeight = s.DepthHeight,
            lastError = s.LastError,
            config = new
            {
                frameGenMode = s.Config.FrameGenMode,
                mfgCount = s.Config.MfgCount,
                upscalerMode = s.Config.UpscalerMode,
                upscale = s.Config.Upscale,
                upscaleLevel = s.Config.UpscaleLevel,
                presentMode = s.Config.PresentMode,
                boost = s.Config.Boost,
                vsync = s.Config.VSync,
                presentDelay = s.Config.PresentDelay,
                depthSource = s.Config.DepthSource
            },
            windowsIncluded = includeWindows,
            windows
        });
    }

    private string CaptureWindowIcon(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return "";
        }
        if (_iconCache.TryGetValue(exePath, out string? cached))
        {
            return cached;
        }
        string icon = "";
        try
        {
            icon = ProcessDetector.GetExeIconDataUrl(exePath);
        }
        catch
        {
            icon = "";
        }
        _iconCache[exePath] = icon;
        return icon;
    }

    private async Task PickCaptureWindowAsync()
    {
        CaptureHostService.CaptureSnapshot s = CaptureHostService.GetSnapshot(true);
        if (s.Windows.Count == 0)
        {
            await ShowChoiceAsync(
                Lang("没有可捕获窗口", "No capturable window"),
                Lang("请先启动游戏并切到窗口化或无边框模式，再点“刷新窗口”。", "Start the game in windowed or borderless mode, then press Refresh Windows."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            return;
        }

        List<DialogOption> opts = new List<DialogOption>();
        foreach (CaptureHostService.CaptureWindowInfo w in s.Windows)
        {
            string exe = Path.GetFileName(w.ExePath);
            string desc = string.IsNullOrWhiteSpace(w.Title) ? exe : w.Title;
            if (!string.IsNullOrWhiteSpace(exe) && !desc.Contains(exe, StringComparison.OrdinalIgnoreCase))
            {
                desc += "  ·  " + exe;
            }
            if (w.Width > 0 && w.Height > 0)
            {
                desc += "  ·  " + w.Width + "×" + w.Height;
            }
            if (w.Minimized)
            {
                desc += "  ·  " + Lang("已最小化", "Minimized");
            }
            opts.Add(new DialogOption
            {
                Value = "h" + w.Hwnd,
                Label = string.IsNullOrWhiteSpace(w.ProcessName) ? (string.IsNullOrWhiteSpace(w.Title) ? exe : w.Title) : w.ProcessName,
                Desc = desc,
                Icon = CaptureWindowIcon(w.ExePath)
            });
        }
        opts.Add(new DialogOption
        {
            Value = "cancel",
            Label = Lang("取消", "Cancel"),
            Desc = Lang("不改变当前选择", "Keep the current selection")
        });

        string? pick = await ShowDialogAsync(
            Lang("选择游戏窗口", "Select a game window"),
            Lang("点击一个窗口即可选中；列表按窗口面积排序，已最小化的窗口通常无法捕获。", "Click a window to select it; the list is sorted by window area. Minimized windows usually cannot be captured."),
            opts);

        if (pick == null || pick == "cancel" || !pick.StartsWith("h", StringComparison.Ordinal))
        {
            return;
        }
        if (long.TryParse(pick.Substring(1), out long hwnd) && hwnd > 0)
        {
            CaptureHostService.CaptureWindowInfo? chosen = s.Windows.FirstOrDefault(w =>
                long.TryParse(w.Hwnd, out long h) && h == hwnd);
            PostJson(new
            {
                type = "captureWindowSelected",
                hwnd = hwnd.ToString(),
                process = chosen?.ProcessName ?? "",
                title = chosen?.Title ?? "",
                exe = chosen?.ExePath ?? "",
                width = chosen?.Width ?? 0,
                height = chosen?.Height ?? 0,
                minimized = chosen?.Minimized ?? false,
                icon = chosen == null ? "" : CaptureWindowIcon(chosen.ExePath)
            });
        }
    }

    private static CaptureHostService.CaptureConfig ReadCaptureConfig(JsonElement root)
    {
        CaptureHostService.CaptureConfig baseConfig = CaptureHostService.ReadConfig();
        return new CaptureHostService.CaptureConfig
        {
            FrameGenMode = GetJsonInt(root, "frameGenMode", baseConfig.FrameGenMode),
            MfgCount = GetJsonInt(root, "mfgCount", baseConfig.MfgCount),
            UpscalerMode = GetJsonInt(root, "upscalerMode", baseConfig.UpscalerMode),
            Upscale = GetJsonInt(root, "upscale", baseConfig.Upscale),
            UpscaleLevel = GetJsonInt(root, "upscaleLevel", baseConfig.UpscaleLevel),
            PresentMode = GetJsonInt(root, "presentMode", baseConfig.PresentMode),
            Boost = GetJsonInt(root, "boost", baseConfig.Boost),
            VSync = GetJsonBool(root, "vsync", baseConfig.VSync),
            PresentDelay = GetJsonInt(root, "presentDelay", baseConfig.PresentDelay),
            DepthSource = GetJsonInt(root, "depthSource", baseConfig.DepthSource)
        };
    }

    private static int GetJsonInt(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value)) return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)) return number;
        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int parsed)) return parsed;
        return fallback;
    }

    private static bool GetJsonBool(JsonElement root, string name, bool fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value)) return fallback;
        if (value.ValueKind == JsonValueKind.True) return true;
        if (value.ValueKind == JsonValueKind.False) return false;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)) return number != 0;
        if (value.ValueKind == JsonValueKind.String)
        {
            string text = value.GetString() ?? "";
            return text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1";
        }
        return fallback;
    }

    private static long GetJsonLong(JsonElement root, string name, long fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value)) return fallback;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number)) return number;
        if (value.ValueKind == JsonValueKind.String
            && long.TryParse(value.GetString(), out long parsed)) return parsed;
        return fallback;
    }

    private async Task StartCaptureAsync(JsonElement root)
    {
        long hwndValue = GetJsonLong(root, "hwnd", 0);
        if (hwndValue <= 0)
        {
            PostStatus("请先选择一个游戏窗口。");
            PostCaptureState(true);
            return;
        }
        CaptureHostService.CaptureConfig config = ReadCaptureConfig(root);
        ShowProgress("正在启动外置捕获…");
        try
        {
            CaptureHostService.CaptureActionResult result = await Task.Run(
                () => CaptureHostService.Start(new IntPtr(hwndValue), config));
            PostStatus(result.Message);
            if (result.Ok)
            {
                // 原启动器在 CREATE 之后会立刻最小化自己，等覆盖层起来再强制把游戏切回前台。
                // WebUI 之前一直留在前台，游戏被当成后台窗口降频，WGC 只能拿到十几帧。
                _captureWindowMinimized = true;
                WindowState = FormWindowState.Minimized;
                _captureLifecycleTimer.Start();
                _ = ForceGameForegroundAfterDelay(new IntPtr(hwndValue));
            }
        }
        catch (Exception ex)
        {
            PostStatus("启动外置捕获失败：" + ex.Message);
        }
        finally
        {
            HideProgress();
            PostCaptureState(true);
        }
    }

    private async Task ForceGameForegroundAfterDelay(IntPtr gameHwnd)
    {
        try
        {
            await Task.Delay(1800);
            if (!_captureWindowMinimized
                || WindowState != FormWindowState.Minimized
                || !CaptureHostService.IsRunning)
            {
                return;
            }
            if (!IsWindow(gameHwnd))
            {
                return;
            }
            if (IsIconic(gameHwnd))
            {
                ShowWindow(gameHwnd, SW_RESTORE);
            }
            ForceGameForeground(gameHwnd);
        }
        catch
        {
        }
    }

    private void CaptureLifecycleTimer_Tick(object? sender, EventArgs e)
    {
        // WebUI 最小化后页面里的 setInterval 会因 document.hidden 停止，
        // 不能再依赖前端轮询来发现 Host 已经退出，这里用 WinForms 计时器兜底。
        if (_captureWindowMinimized && !CaptureHostService.IsRunning)
        {
            RestoreMainWindowAfterCapture();
        }
    }

    private void RestoreMainWindowAfterCapture()
    {
        if (!_captureWindowMinimized)
        {
            return;
        }
        _captureWindowMinimized = false;
        _captureLifecycleTimer.Stop();
        if (WindowState == FormWindowState.Minimized)
        {
            WindowState = FormWindowState.Normal;
        }
        Show();
        Activate();
    }

    private static void ForceGameForeground(IntPtr gameHwnd)
    {
        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = foreground == IntPtr.Zero
            ? 0
            : GetWindowThreadProcessId(foreground, out _);
        uint currentThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0
            && foregroundThread != currentThread
            && AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            // 和原启动器 launcher.cpp 的 ForceForeground 同一套做法：
            // 先用 Alt 键解除前台锁，再 BringWindowToTop + SetForegroundWindow。
            keybd_event((byte)0x12, (byte)0, 0, UIntPtr.Zero);
            keybd_event((byte)0x12, (byte)0, 0x0002, UIntPtr.Zero);
            BringWindowToTop(gameHwnd);
            SetForegroundWindow(gameHwnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    private async Task StopCaptureAsync()
    {
        ShowProgress("正在停止外置捕获…");
        try
        {
            CaptureHostService.CaptureActionResult result = await Task.Run(CaptureHostService.Stop);
            PostStatus(result.Message);
        }
        catch (Exception ex)
        {
            PostStatus("停止外置捕获失败：" + ex.Message);
        }
        finally
        {
            HideProgress();
            PostCaptureState(true);
            RestoreMainWindowAfterCapture();
        }
    }

    private async Task ApplyCaptureConfigAsync(JsonElement root)
    {
        CaptureHostService.CaptureConfig config = ReadCaptureConfig(root);
        bool wasRunning = CaptureHostService.IsRunning;
        IntPtr target = CaptureHostService.TargetWindow;
        try
        {
            CaptureHostService.CaptureActionResult result = await Task.Run(
                () => CaptureHostService.ApplyConfig(config));
            PostStatus(result.Message);

            // 帧生成模式和倍率不是热切换项。运行中保存设置时直接重启捕获，
            // 否则用户会看到“换了模式但帧率完全没变”，误以为所有模式都会压低原始帧。
            if (wasRunning && target != IntPtr.Zero)
            {
                ShowProgress("正在按新设置重启外置捕获…");
                await Task.Run(CaptureHostService.Stop);
                await Task.Delay(350);
                CaptureHostService.CaptureActionResult restart = await Task.Run(
                    () => CaptureHostService.Start(target, config));
                PostStatus(restart.Message);
                if (restart.Ok)
                {
                    _captureWindowMinimized = true;
                    WindowState = FormWindowState.Minimized;
                    _captureLifecycleTimer.Start();
                    _ = ForceGameForegroundAfterDelay(target);
                }
            }
        }
        catch (Exception ex)
        {
            PostStatus("保存捕获设置失败：" + ex.Message);
        }
        finally
        {
            HideProgress();
            PostCaptureState(false);
        }
    }

    private void CaptureMenu()
    {
        CaptureHostService.CaptureActionResult result = CaptureHostService.SendMenu();
        PostStatus(result.Message);
        PostCaptureState(false);
    }

    private void CaptureFocus()
    {
        CaptureHostService.CaptureActionResult result = CaptureHostService.ToggleFocus();
        PostStatus(result.Message);
        PostCaptureState(false);
    }

    private async Task ToggleCaptureOverlayAsync()
    {
        if (!CaptureHostService.IsRunning)
        {
            PostStatus("捕获未运行，无法切换覆盖层。");
            PostCaptureState(false);
            return;
        }

        try
        {
            CaptureHostService.CaptureActionResult result =
                await Task.Run(CaptureHostService.ToggleOverlay);
            PostStatus(result.Message);
        }
        catch (Exception ex)
        {
            PostStatus("切换覆盖层失败：" + ex.Message);
        }
        finally
        {
            PostCaptureState(false);
        }
    }

    private void OpenCaptureLog()
    {
        try
        {
            if (!File.Exists(CaptureHostService.LogFile))
            {
                PostStatus("捕获日志还没有生成，先启动一次捕获。");
                return;
            }
            Process.Start(new ProcessStartInfo(CaptureHostService.LogFile) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus("打开捕获日志失败：" + ex.Message);
        }
    }

    private void OpenPath(string target)
    {
        try
        {
            string path;
            if (target == "log")
            {
                path = Path.Combine(AppContext.BaseDirectory, "error.log");
                if (!File.Exists(path))
                {
                    PostStatus("日志文件还不存在，先运行一次再来看");
                    return;
                }
            }
            else if (target == "install")
            {
                path = _installRoot;
            }
            else if (target == "capture")
            {
                path = CaptureHostService.CaptureRoot;
            }
            else if (target == "captureLog")
            {
                OpenCaptureLog();
                return;
            }
            else
            {
                path = Path.GetDirectoryName(StableGamesPath) ?? "";
            }
            if (!Directory.Exists(path) && !File.Exists(path))
            {
                PostStatus("路径不存在：" + path);
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus("打开失败：" + ex.Message);
        }
    }

    // ---------------- 游戏右键菜单操作 ----------------

    private void LaunchGame(GameInfo game)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(game.ExePath) || !File.Exists(game.ExePath))
            {
                PostStatus(Lang("找不到游戏可执行文件，请检查游戏路径", "Game executable not found. Please check the game path."));
                return;
            }

            string workDir = Path.GetDirectoryName(game.ExePath) ?? game.GamePath;
            Process.Start(new ProcessStartInfo
            {
                FileName = game.ExePath,
                WorkingDirectory = workDir,
                UseShellExecute = true
            });
            PostStatus(Lang("正在启动：" + game.Name, "Launching: " + game.Name));
        }
        catch (Exception ex)
        {
            WriteLog("LaunchGame FAILED: " + ex);
            PostStatus(Lang("启动游戏失败：" + ex.Message, "Failed to launch game: " + ex.Message));
        }
    }

    private void OpenGameFolder(GameInfo game)
    {
        try
        {
            string dir = "";
            if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
            {
                dir = Path.GetDirectoryName(game.ExePath) ?? "";
            }
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                dir = game.GamePath ?? "";
            }
            if (!string.IsNullOrWhiteSpace(dir) && !Path.IsPathRooted(dir))
            {
                dir = Path.GetFullPath(dir);
            }
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                PostStatus(Lang("游戏目录不存在", "Game folder not found"));
                return;
            }

            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            WriteLog("OpenGameFolder FAILED: " + ex);
            PostStatus(Lang("打开目录失败：" + ex.Message, "Failed to open folder: " + ex.Message));
        }
    }

    // ---------------- 设置 ----------------

    private static string Lang(string zh, string en)
    {
        return Translator.IsEnglish ? en : zh;
    }

    private static string BackupDir
    {
        get { return Path.Combine(AppContext.BaseDirectory, "backup"); }
    }

    private object BackupInfo()
    {
        long size = 0;
        List<string> dirs = new List<string>();
        try
        {
            DirectoryInfo di = new DirectoryInfo(BackupDir);
            if (di.Exists)
            {
                foreach (FileInfo f in di.GetFiles("*", SearchOption.AllDirectories))
                {
                    size += f.Length;
                }
                foreach (DirectoryInfo d in di.GetDirectories())
                {
                    dirs.Add(d.Name);
                }
            }
        }
        catch
        {
        }
        return new { sizeMb = size / (1024 * 1024), dirs };
    }

    private string ReadWallpaperDataUrl()
    {
        try
        {
            string path = _settings.CustomWallpaperPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return "";
            }
            if (new FileInfo(path).Length > 8L * 1024 * 1024)
            {
                return "";
            }
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string mime = ext == ".png" ? "image/png"
                : ext == ".webp" ? "image/webp"
                : ext == ".bmp" ? "image/bmp"
                : "image/jpeg";
            return "data:" + mime + ";base64," + Convert.ToBase64String(File.ReadAllBytes(path));
        }
        catch
        {
            return "";
        }
    }

    private void PostSettings()
    {
        GpuInfo[] gpus;
        try
        {
            gpus = GpuDetector.GetAllGpus();
        }
        catch
        {
            gpus = Array.Empty<GpuInfo>();
        }

        List<object> gpuItems = new List<object>();
        foreach (GpuInfo gpu in gpus)
        {
            gpuItems.Add(new { name = gpu.Name, series = gpu.Series, integrated = gpu.IsIntegrated });
        }

        object backup = BackupInfo();
        PostJson(new
        {
            type = "settings",
            dark = _settings.DarkMode,
            anim = _settings.EnableAnimation,
            backdrop = _settings.BackdropType,
            language = _settings.Language,
            fontSize = _settings.FontSize,
            english = Translator.IsEnglish,
            startupDialog = _settings.ShowStartupDialog,
            rememberGames = _settings.RememberGames,
            autoUpdate = _settings.AutoCheckUpdate,
            gpuSelected = _settings.SelectedGpuName,
            gpus = gpuItems,
            wallpaper = ReadWallpaperDataUrl(),
            installPath = _installRoot,
            downloadProxy = _settings.DownloadProxy,
            backup
        });
    }

    private void ApplyNativeWindowTransitions()
    {
        try
        {
            int disabled = _settings.EnableAnimation ? 0 : 1;
            _ = DwmSetWindowAttribute(Handle, 3, ref disabled, sizeof(int));
        }
        catch
        {
        }
    }

    private void ApplyWindowTheme()
    {        bool dark = _settings.DarkMode;
        try
        {
            int useDark = dark ? 1 : 0;
            _ = DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
        }
        catch
        {
        }
        BackColor = dark ? Color.FromArgb(0x13, 0x18, 0x14) : Color.FromArgb(0xF3, 0xF8, 0xF2);
        _web.DefaultBackgroundColor = _settings.BackdropType == 5 ? Color.Transparent : BackColor;
    }

    private async Task ShowStartupNoticeAsync()
    {
        await Task.Delay(700);
        List<DialogOption> options = new List<DialogOption>
        {
            new DialogOption
            {
                Value = "ok",
                Label = Lang("了解并不再弹出", "Understood, don't show again"),
                Desc = ""
            }
        };
        string? result = await ShowDialogAsync(
            Lang("温馨提示", "Friendly Reminder"),
            Lang("本软件目前只在小黑盒免费分享，请勿倒卖。\n本软件已免费开源，也可以前往 GitHub 上下载本软件。\n如果您是在其他渠道购买本软件，请您立刻向渠道方申请退款！",
                "This software is shared for free on Xiaoheihe only, do not resell.\nIt is open source and free — you can also download it from GitHub.\nIf you purchased it from another channel, please request a refund immediately!"),
            options);
        if (result == "ok")
        {
            _settings.ShowStartupDialog = false;
            _settings.Save();
            PostSettings();
        }
    }

    private async Task ShowStartupDialogsAsync()
    {
        if (_settings.ShowStartupDialog)
        {
            await ShowStartupNoticeAsync();
        }
        else
        {
            await Task.Delay(700);
        }

        if (DLSSFrameGenEnabler_WinUI3.App.IsBeta && _settings.ShowBetaFeedback)
        {
            await ShowBetaFeedbackAsync();
        }
    }

    private async Task RunStartupSequenceAsync(bool showStartupDialogs)
    {
        try
        {
            if (showStartupDialogs)
            {
                await ShowStartupDialogsAsync();
                // WebUI 只有一个模态弹窗容器；等温馨提示/测试指引完全关闭后再显示更新提示，
                // 避免后弹出的启动提示把“发现新版本”弹窗顶掉。
                await Task.Delay(200);
            }

            if (_settings.AutoCheckUpdate)
            {
                WriteStartupLog("启动提示结束，开始自动检查更新");
                await CheckUpdateAsync();
            }
        }
        catch (Exception ex)
        {
            WriteLog("RunStartupSequenceAsync FAILED: " + ex.Message);
        }
    }

    private async Task ShowBetaFeedbackAsync()
    {
        List<DialogOption> options = new List<DialogOption>
        {
            new DialogOption
            {
                Value = "ok",
                Label = Lang("我知道了", "I Understand"),
                Desc = Lang("下次启动仍会显示", "Will appear again next launch")
            },
            new DialogOption
            {
                Value = "off",
                Label = Lang("不再显示此提示", "Don't show this again"),
                Desc = Lang("以后启动不再弹出", "Stop showing this at startup")
            }
        };

        string? result = await ShowDialogAsync(
            Lang("测试版 - 反馈指引", "Beta Version - Feedback Guide"),
            Lang(
                "🔬 测试版本\n" +
                "当你在使用软件过程中遇到问题时，请在设置页打开运行日志（error.log），然后把日志和问题描述一起发给开发者，能更快定位问题。\n\n" +
                "操作步骤：\n" +
                "1. 打开设置页\n" +
                "2. 找到「数据与日志」\n" +
                "3. 点击「打开日志」\n" +
                "4. 把 error.log 和问题描述一起发开发者\n\n" +
                "可以通过 GitHub Issues、哔哩哔哩或小黑盒联系开发者。",
                "🔬 BETA VERSION\n" +
                "If you run into a problem, open the runtime log (error.log) from Settings and send it to the developer together with a description of the issue so it can be diagnosed faster.\n\n" +
                "Steps:\n" +
                "1. Open Settings\n" +
                "2. Find \"Data & Logs\"\n" +
                "3. Click \"Open log\"\n" +
                "4. Send error.log and the problem description to the developer\n\n" +
                "You can reach the developer through GitHub Issues, Bilibili, or Xiaoheihe."),
            options);

        if (result == "off")
        {
            _settings.ShowBetaFeedback = false;
            _settings.Save();
            PostSettings();
        }
    }

    private async Task CheckUpdateAsync(bool manual = false)
    {
        try
        {
            using HttpClient client = DownloadTransport.CreateHttpClient(_settings.DownloadProxy, TimeSpan.FromSeconds(8));
            string json = await client.GetStringAsync(_settings.UpdateCheckUrl);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("version", out JsonElement versionElement))
            {
                if (manual)
                {
                    await ShowChoiceAsync(
                        Lang("检查更新", "Check for Updates"),
                        Lang("更新服务器没有返回版本信息，请稍后重试。", "The update server returned no version information. Try again later."),
                        new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                }
                return;
            }
            string remote = versionElement.GetString() ?? "";
            if (remote.Length == 0 || CompareVersion(remote, Application.ProductVersion) <= 0)
            {
                if (manual)
                {
                    await ShowChoiceAsync(
                        Lang("检查更新", "Check for Updates"),
                        Lang("当前已是最新版本：V" + Application.ProductVersion, "You're up to date: V" + Application.ProductVersion),
                        new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                }
                return;
            }
            if (remote == _settings.SkipUpdateVersion)
            {
                if (manual)
                {
                    await ShowChoiceAsync(
                        Lang("检查更新", "Check for Updates"),
                        Lang("此版本已设置为不再提示。", "You chose not to be reminded about this version."),
                        new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                }
                return;
            }

            string githubUrl = GetGithubUrl(doc.RootElement);
            string? choice = await ShowDialogAsync(
                Lang("发现新版本：" + remote, "New version available: " + remote),
                Lang("最新版本：" + remote + "\n当前版本：" + Application.ProductVersion +
                     "\n可以下载 GitHub 发行包，或打开项目仓库自行下载。",
                    "Latest version: " + remote + "\nCurrent version: " + Application.ProductVersion +
                    "\nDownload the GitHub release, or open the repository to download it yourself."),
                new List<DialogOption>
                {
                    new DialogOption
                    {
                        Value = "download",
                        Label = Lang("直接下载（GitHub）", "Direct download (GitHub)"),
                        Desc = Lang("从 GitHub Releases 下载最新发行包", "Download the latest release asset from GitHub")
                    },
                    new DialogOption
                    {
                        Value = "browser",
                        Label = Lang("GitHub（浏览器打开）", "GitHub (open in browser)"),
                        Desc = Lang("跳转到项目仓库自行下载", "Open the project repository to download it yourself")
                    },
                    new DialogOption
                    {
                        Value = "skip",
                        Label = Lang("不再提示", "Don't remind again"),
                        Desc = Lang("以后不再提示此版本", "Skip this version from now on")
                    }
                });

            switch (choice)
            {
                case "download":
                    await DownloadFromGitHubAsync(githubUrl, remote);
                    break;
                case "browser":
                    OpenUrl(githubUrl);
                    break;
                case "skip":
                    _settings.SkipUpdateVersion = remote;
                    _settings.Save();
                    break;
                default:
                    break;
            }
        }
        catch
        {
            if (manual)
            {
                await ShowChoiceAsync(
                    Lang("检查更新失败", "Update check failed"),
                    Lang("无法连接更新服务器，请检查网络后重试。", "Could not reach the update server. Check your network and try again."),
                    new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            }
        }
    }

    private string GetGithubUrl(JsonElement root)
    {
        string githubUrl = _settings.GithubUrl;
        if (root.TryGetProperty("downloadLinks", out JsonElement links) &&
            links.ValueKind == JsonValueKind.Object &&
            links.TryGetProperty("github", out JsonElement nestedGithub))
        {
            string nested = nestedGithub.GetString() ?? "";
            if (nested.Length > 0)
            {
                githubUrl = nested;
            }
        }
        if (root.TryGetProperty("github", out JsonElement flatGithub))
        {
            string flat = flatGithub.GetString() ?? "";
            if (flat.Length > 0)
            {
                githubUrl = flat;
            }
        }
        if (root.TryGetProperty("downloadUrlGithub", out JsonElement downloadGithub))
        {
            string download = downloadGithub.GetString() ?? "";
            if (download.Length > 0)
            {
                githubUrl = download;
            }
        }
        return githubUrl;
    }

    private const string GithubReleasesApi = "https://api.github.com/repos/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5/releases";

    private string GetGithubReleasesApi(string githubUrl)
    {
        try
        {
            Uri uri = new Uri(githubUrl);
            if (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = uri.AbsolutePath.Trim('/').Split('/');
                if (parts.Length >= 2 && parts[0].Length > 0 && parts[1].Length > 0)
                {
                    return "https://api.github.com/repos/" + parts[0] + "/" + parts[1] + "/releases";
                }
            }
        }
        catch
        {
        }
        return GithubReleasesApi;
    }

    private async Task DownloadFromGitHubAsync(string githubUrl, string? expectedVersion = null)
    {
        try
        {
            if (_downloadJob != null && !_downloadJob.Completed)
            {
                PostJson(new { type = "navigate", page = "download" });
                PostStatus(Lang("已有下载任务正在进行，请先回到下载页面处理。",
                    "A download is already in progress. Please handle it on the Downloads page."));
                return;
            }
            PostStatus(Lang("正在从 GitHub 获取下载信息…", "Getting release information from GitHub…"));
            string apiBase = GetGithubReleasesApi(githubUrl);
            using HttpClient client = DownloadTransport.CreateHttpClient(_settings.DownloadProxy, TimeSpan.FromSeconds(30));

            string releasesJson = await client.GetStringAsync(apiBase + "?per_page=20");
            using JsonDocument doc = JsonDocument.Parse(releasesJson);
            JsonElement release = default;
            bool found = false;
            bool matchedExpected = expectedVersion == null;
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                bool prerelease = item.TryGetProperty("prerelease", out JsonElement pre) && pre.GetBoolean();
                if (prerelease != DLSSFrameGenEnabler_WinUI3.App.IsBeta)
                {
                    continue;
                }
                if (expectedVersion != null)
                {
                    string tag = item.TryGetProperty("tag_name", out JsonElement tagElement)
                        ? (tagElement.GetString() ?? "")
                        : "";
                    if (CompareVersion(tag, expectedVersion) == 0)
                    {
                        release = item.Clone();
                        found = true;
                        matchedExpected = true;
                        break;
                    }
                }
                else
                {
                    release = item.Clone();
                    found = true;
                    break;
                }
            }

            if (expectedVersion != null && !matchedExpected)
            {
                string message = Lang(
                    "GitHub 上暂时没有找到 " + expectedVersion + " 对应的发行包，无法直接下载该版本。\n\n" +
                    "请改用“GitHub（浏览器打开）”前往项目 Releases 页面确认，或稍后再试。",
                    "No release asset matching " + expectedVersion + " was found on GitHub, so this version cannot be downloaded directly.\n\n" +
                    "Use \"GitHub (open in browser)\" to check the project's Releases page, or try again later.");
                await ShowChoiceAsync(
                    Lang("暂时无法直接下载", "Direct download unavailable"),
                    message,
                    new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                return;
            }

            if (!found)
            {
                using HttpClient latestClient = DownloadTransport.CreateHttpClient(_settings.DownloadProxy, TimeSpan.FromSeconds(30));
                using JsonDocument latestDoc = JsonDocument.Parse(
                    await latestClient.GetStringAsync(apiBase + "/latest"));
                release = latestDoc.RootElement.Clone();
            }

            if (!release.TryGetProperty("assets", out JsonElement assets) ||
                assets.ValueKind != JsonValueKind.Array ||
                assets.GetArrayLength() == 0)
            {
                await ShowChoiceAsync(
                    Lang("下载失败", "Download failed"),
                    Lang("最新版本中没有找到可下载的文件。\n\n提示：中国大陆用户建议使用加速器后再使用直接下载功能。",
                        "No downloadable files were found in the latest release.\n\nTip: Users in mainland China may need a VPN/accelerator for direct GitHub downloads."),
                    new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                return;
            }

            JsonElement asset = assets[0];
            bool hasZip = false;
            long bestZipSize = long.MaxValue;
            JsonElement bestZip = default;
            foreach (JsonElement candidate in assets.EnumerateArray())
            {
                if (!candidate.TryGetProperty("name", out JsonElement candidateName))
                {
                    continue;
                }
                string name = candidateName.GetString() ?? "";
                if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                long candidateSize = candidate.TryGetProperty("size", out JsonElement candidateSizeElement)
                    ? candidateSizeElement.GetInt64()
                    : 0L;
                if (IsIncrementalAssetName(name))
                {
                    bestZip = candidate;
                    hasZip = true;
                    break;
                }
                if (!hasZip || (candidateSize > 0 && candidateSize < bestZipSize))
                {
                    bestZip = candidate;
                    bestZipSize = candidateSize > 0 ? candidateSize : long.MaxValue;
                    hasZip = true;
                }
            }
            if (hasZip)
            {
                asset = bestZip;
            }

            string sha256 = "";
            if (asset.TryGetProperty("digest", out JsonElement digestElement))
            {
                string digest = digestElement.GetString() ?? "";
                const string sha256Prefix = "sha256:";
                if (digest.StartsWith(sha256Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    sha256 = digest.Substring(sha256Prefix.Length).Trim();
                }
            }

            string downloadUrl = asset.TryGetProperty("browser_download_url", out JsonElement urlElement)
                ? (urlElement.GetString() ?? "")
                : "";
            string fileName = asset.TryGetProperty("name", out JsonElement nameElement)
                ? (nameElement.GetString() ?? "update.zip")
                : "update.zip";
            long fileSize = asset.TryGetProperty("size", out JsonElement sizeElement)
                ? sizeElement.GetInt64()
                : 0L;
            if (downloadUrl.Length == 0)
            {
                await ShowChoiceAsync(
                    Lang("下载失败", "Download failed"),
                    Lang("GitHub 没有返回可用的下载地址。", "GitHub did not return a usable download URL."),
                    new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                return;
            }

            string releaseVersion = release.TryGetProperty("tag_name", out JsonElement releaseTag)
                ? (releaseTag.GetString() ?? "")
                : "";
            if (releaseVersion.Length == 0)
            {
                releaseVersion = expectedVersion ?? "";
            }
            string releaseNotes = release.TryGetProperty("body", out JsonElement releaseBody)
                ? CleanReleaseNotes(releaseBody.GetString() ?? "")
                : "";

            string sizeLine = fileSize > 0
                ? Lang("文件大小：" + (fileSize / 1024.0 / 1024.0).ToString("0.0") + " MB",
                       "File size: " + (fileSize / 1024.0 / 1024.0).ToString("0.0") + " MB")
                : "";
            string notesText = releaseNotes.Length > 0
                ? releaseNotes
                : Lang("GitHub 暂未提供此版本的更新说明。", "GitHub did not provide release notes for this version.");
            string dialogText = Lang(
                "版本：" + releaseVersion +
                (sizeLine.Length > 0 ? "\n" + sizeLine : "") +
                "\n\n下载完成后会询问是否立即安装。\n\n更新说明：\n" + notesText,
                "Version: " + releaseVersion +
                (sizeLine.Length > 0 ? "\n" + sizeLine : "") +
                "\n\nYou will be asked whether to install immediately after the download.\n\nUpdate notes:\n" + notesText);
            string? downloadChoice = await ShowDialogAsync(
                Lang("发现新版本：" + releaseVersion, "New version available: " + releaseVersion),
                dialogText,
                new List<DialogOption>
                {
                    new DialogOption
                    {
                        Value = "download",
                        Label = Lang("下载并安装", "Download & install"),
                        Desc = Lang("下载到更新缓存，完成后询问是否安装",
                            "Download to the update cache and ask whether to install")
                    },
                    new DialogOption
                    {
                        Value = "cancel",
                        Label = Lang("取消", "Cancel"),
                        Desc = Lang("返回，不下载", "Go back without downloading")
                    }
                });
            if (downloadChoice != "download")
            {
                return;
            }

            if (_downloadJob != null && !_downloadJob.Completed)
            {
                PostJson(new { type = "navigate", page = "download" });
                PostStatus(Lang("已有下载任务正在进行，请先回到下载页面处理。",
                    "A download is already in progress. Please handle it on the Downloads page."));
                return;
            }

            string cacheDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DLSSFrameGenEnabler",
                "Updates",
                SafePathSegment(releaseVersion.Length > 0 ? releaseVersion : "latest"));
            Directory.CreateDirectory(cacheDir);
            string safeFileName = Path.GetFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeFileName))
            {
                safeFileName = "update.zip";
            }
            string targetPath = Path.Combine(cacheDir, safeFileName);
            string partialPath = targetPath + ".part";
            try
            {
                if (File.Exists(partialPath))
                {
                    File.Delete(partialPath);
                }
                string oldMetaPath = partialPath + ".meta";
                if (File.Exists(oldMetaPath))
                {
                    File.Delete(oldMetaPath);
                }
                string oldMetaTmpPath = oldMetaPath + ".tmp";
                if (File.Exists(oldMetaTmpPath))
                {
                    File.Delete(oldMetaTmpPath);
                }
            }
            catch (Exception ex)
            {
                WriteLog("Download cleanup FAILED: " + ex.Message);
                await ShowChoiceAsync(
                    Lang("下载失败", "Download failed"),
                    Lang("无法清理旧的临时下载文件，请关闭占用该文件的程序后重试。",
                        "Could not remove the old temporary download file. Close the program using it and try again."),
                    new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
                return;
            }

            DownloadJob job = new DownloadJob
            {
                FileName = fileName,
                DownloadUrl = downloadUrl,
                TargetPath = targetPath,
                PartialPath = partialPath,
                ReleaseVersion = releaseVersion,
                Sha256 = sha256,
                TotalBytes = fileSize,
                DownloadedBytes = 0,
                StartedAt = DateTime.UtcNow
            };
            _downloadJob = job;
            PostDownloadState(job, "downloading", true);
            job.Task = RunDownloadAsync(job);
        }
        catch (Exception ex)
        {
            WriteLog("DownloadFromGitHub FAILED: " + ex.Message);
            await ShowChoiceAsync(
                Lang("下载失败", "Download failed"),
                Lang("下载失败，可能是网络问题或 GitHub 访问限制导致。\n\n提示：中国大陆用户建议使用加速器后再使用直接下载功能。",
                    "Download failed. This may be due to network issues or GitHub access limits.\n\nTip: Users in mainland China may need a VPN/accelerator for direct GitHub downloads."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
        }
    }

    private async Task RunDownloadAsync(DownloadJob job)
    {
        try
        {
            await DownloadLoopAsync(job);

            if (job.Cancelled)
            {
                FinalizeCancelledDownload(job);
                return;
            }
            if (job.Paused)
            {
                PostDownloadState(job, "paused");
                return;
            }
            if (job.TotalBytes > 0 && job.DownloadedBytes < job.TotalBytes)
            {
                throw new IOException("Download ended before all bytes were received.");
            }
            if (!string.IsNullOrEmpty(job.Sha256))
            {
                PostStatus(Lang("正在校验下载文件 SHA-256…", "Verifying downloaded file SHA-256…"));
                string actualHash = await ComputeSha256Async(job.PartialPath, CancellationToken.None);
                if (!actualHash.Equals(job.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException(
                        "SHA-256 mismatch. Expected " + job.Sha256 + ", got " + actualHash);
                }
            }

            if (File.Exists(job.TargetPath))
            {
                File.Delete(job.TargetPath);
            }
            File.Move(job.PartialPath, job.TargetPath);
            DeleteDownloadTempFile(job.PartialPath + ".meta");
            DeleteDownloadTempFile(job.PartialPath + ".meta.tmp");
            job.Completed = true;
            if (job.TotalBytes <= 0)
            {
                job.TotalBytes = job.DownloadedBytes;
            }
            job.DownloadedBytes = job.TotalBytes;
            PostDownloadState(job, "completed");
            PostStatus(Lang("下载完成：" + job.FileName, "Download complete: " + job.FileName));
            await PromptInstallDownloadedAsync(job);
        }
        catch (OperationCanceledException) when (job.Cancelled)
        {
            FinalizeCancelledDownload(job);
        }
        catch (OperationCanceledException) when (job.Paused)
        {
            PostDownloadState(job, "paused");
        }
        catch (Exception ex)
        {
            if (job.Cancelled)
            {
                FinalizeCancelledDownload(job);
                return;
            }
            CleanupPartial(job);
            if (ReferenceEquals(_downloadJob, job))
            {
                _downloadJob = null;
            }
            WriteLog("Download job FAILED: " + ex.Message);
            string failMessage = ex is InvalidDataException
                ? Lang("下载的文件未通过 SHA-256 校验，请重试。",
                    "The downloaded file failed SHA-256 verification. Please try again.")
                : Lang("下载失败，可能是网络问题或 GitHub 访问限制导致。",
                    "Download failed. This may be due to network issues or GitHub access limits.");
            PostDownloadState(job, "failed", false, failMessage);
            PostStatus(Lang("下载失败：" + job.FileName, "Download failed: " + job.FileName));
        }
    }

    private async Task InstallDownloadedUpdateAsync(string id)
    {
        DownloadJob? job = _downloadJob;
        if (job == null || job.Id != id || !job.Completed)
        {
            PostStatus(Lang("没有可安装的更新包，请重新下载。",
                "No downloaded update package is available. Please download again."));
            return;
        }
        await PromptInstallDownloadedAsync(job);
    }

    private async Task PromptInstallDownloadedAsync(DownloadJob job)
    {
        if (job.Kind != "release" || !job.Completed || !File.Exists(job.TargetPath))
        {
            PostStatus(Lang("安装包不存在，请重新下载。", "The update package is missing. Please download again."));
            return;
        }
        if (!UpdateInstallService.IsSupportedPackage(job.TargetPath, out string reason))
        {
            PostStatus(Lang("下载完成，但压缩包无法自动安装：" + reason,
                "Download complete, but the package cannot be installed automatically: " + reason));
            return;
        }

        string version = string.IsNullOrWhiteSpace(job.ReleaseVersion) ? "新版本" : job.ReleaseVersion;
        string? choice = await ShowDialogAsync(
            Lang("安装更新", "Install update"),
            Lang(
                "增量包下载完成。\n\n版本：" + version +
                "\n安装位置：" + _installRoot +
                "\n\n点击“立即安装”后软件会退出，独立安装界面会把增量包解压并覆盖到软件目录。",
                "The incremental package has been downloaded.\n\nVersion: " + version +
                "\nInstall location: " + _installRoot +
                "\n\nAfter you click \"Install now\", the app will exit and the installer will extract the package over the app directory."),
            new List<DialogOption>
            {
                new DialogOption
                {
                    Value = "install",
                    Label = Lang("立即安装", "Install now"),
                    Desc = Lang("退出软件并覆盖更新", "Exit the app and apply the update")
                },
                new DialogOption
                {
                    Value = "later",
                    Label = Lang("稍后", "Later"),
                    Desc = Lang("保留安装包，稍后可在下载页安装", "Keep the package and install later from Downloads")
                }
            });

        if (choice != "install")
        {
            return;
        }

        try
        {
            PostStatus(Lang("正在启动安装程序…", "Starting the installer…"));
            string appExe = Environment.ProcessPath ?? Application.ExecutablePath;
            await Task.Run(() => UpdateInstallService.LaunchInstaller(
                job.TargetPath,
                _installRoot,
                appExe,
                job.ReleaseVersion));
            Close();
        }
        catch (Exception ex)
        {
            WriteLog("Launch update installer FAILED: " + ex);
            await ShowChoiceAsync(
                Lang("无法启动安装程序", "Could not start the installer"),
                Lang("安装程序启动失败：\n" + ex.Message + "\n\n请关闭占用安装包的程序后重试，或使用 GitHub 页面手动下载。",
                    "Failed to start the installer:\n" + ex.Message + "\n\nClose any program using the package and try again, or download manually from GitHub."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
        }
    }

    private async Task DownloadLoopAsync(DownloadJob job)
    {
        if (job.Paused || job.Cancelled)
        {
            throw new OperationCanceledException();
        }

        using CancellationTokenSource cts = new CancellationTokenSource();
        job.ReadCts = cts;
        try
        {
            DownloadRequest request = new DownloadRequest
            {
                Url = job.DownloadUrl,
                PartialPath = job.PartialPath,
                TotalBytes = job.TotalBytes,
                Sha256 = job.Sha256,
                Proxy = _settings.DownloadProxy,
                Log = message => WriteLog("Download: " + message),
                Progress = (downloaded, total) =>
                {
                    if (total > 0)
                    {
                        job.TotalBytes = total;
                    }
                    job.DownloadedBytes = downloaded;
                    PostDownloadState(job, "downloading");
                }
            };
            await DownloadTransport.DownloadReleaseAsync(request, cts.Token);
            if (job.TotalBytes > 0)
            {
                job.DownloadedBytes = job.TotalBytes;
            }
            PostDownloadState(job, "downloading");
        }
        finally
        {
            if (ReferenceEquals(job.ReadCts, cts))
            {
                job.ReadCts = null;
            }
        }
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken token)
    {
        using FileStream fileStream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1024 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using SHA256 sha = SHA256.Create();
        byte[] buffer = new byte[1024 * 1024];
        while (true)
        {
            int read = await fileStream.ReadAsync(buffer.AsMemory(0, buffer.Length), token);
            if (read <= 0)
            {
                break;
            }
            sha.TransformBlock(buffer, 0, read, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash ?? Array.Empty<byte>()).ToLowerInvariant();
    }

    private static void DeleteDownloadTempFile(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private void PauseDownload()
    {
        DownloadJob? job = _downloadJob;
        if (job == null || job.Completed || job.Cancelled || job.Paused)
        {
            return;
        }
        job.Paused = true;
        try
        {
            job.ReadCts?.Cancel();
        }
        catch
        {
        }
        PostDownloadState(job, "paused");
    }

    private async void ResumeDownload()
    {
        DownloadJob? job = _downloadJob;
        if (job == null || job.Completed || job.Cancelled || !job.Paused)
        {
            return;
        }
        if (job.Task != null && !job.Task.IsCompleted)
        {
            try
            {
                await job.Task;
            }
            catch
            {
            }
        }
        if (!ReferenceEquals(_downloadJob, job) || job.Cancelled || job.Completed)
        {
            return;
        }
        job.Paused = false;
        PostDownloadState(job, "downloading");
        job.Task = RunDownloadAsync(job);
    }

    private async Task CancelDownloadAsync(string id)
    {
        if (id.StartsWith("hsf-launchpad:", StringComparison.OrdinalIgnoreCase))
        {
            CancelHsfLaunchPadDownload(id);
            return;
        }

        DownloadJob? job = _downloadJob;
        if (job == null)
        {
            return;
        }
        job.Cancelled = true;
        job.Paused = false;
        try
        {
            job.ReadCts?.Cancel();
        }
        catch
        {
        }
        if (job.Task != null && !job.Task.IsCompleted)
        {
            try
            {
                await job.Task;
            }
            catch
            {
            }
        }
        if (ReferenceEquals(_downloadJob, job))
        {
            FinalizeCancelledDownload(job);
        }
    }

    private void FinalizeCancelledDownload(DownloadJob job)
    {
        CleanupPartial(job);
        if (ReferenceEquals(_downloadJob, job))
        {
            _downloadJob = null;
        }
        PostDownloadState(job, "cancelled");
    }

    private static void CleanupPartial(DownloadJob job)
    {
        DeleteDownloadTempFile(job.PartialPath);
        DeleteDownloadTempFile(job.PartialPath + ".meta");
        DeleteDownloadTempFile(job.PartialPath + ".meta.tmp");
    }

    private void OpenDownloadFolder(string id)
    {
        if (id.StartsWith("hsf-launchpad:", StringComparison.OrdinalIgnoreCase))
        {
            if (!_hsfLaunchPadJobs.TryGetValue(id, out LaunchPadDownloadJob? hsfJob))
            {
                return;
            }
            try
            {
                string gameFolder = Path.GetDirectoryName(hsfJob.GameExe) ?? "";
                if (gameFolder.Length > 0 && Directory.Exists(gameFolder))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + gameFolder + "\"")
                    {
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                PostStatus(Lang("打开下载位置失败：" + ex.Message, "Failed to open download folder: " + ex.Message));
            }
            return;
        }

        DownloadJob? job = _downloadJob;
        if (job == null)
        {
            return;
        }
        try
        {
            if (job.Completed && File.Exists(job.TargetPath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + job.TargetPath + "\"")
                {
                    UseShellExecute = true
                });
                return;
            }
            string folder = Path.GetDirectoryName(job.TargetPath) ?? "";
            if (folder.Length > 0 && Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"")
                {
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开下载位置失败：" + ex.Message, "Failed to open download folder: " + ex.Message));
        }
    }

    private void ClearDownloadRecord(string id)
    {
        if (id.StartsWith("hsf-launchpad:", StringComparison.OrdinalIgnoreCase))
        {
            _hsfLaunchPadJobs.Remove(id);
            PostJson(new { type = "downloadClear", id });
            return;
        }

        DownloadJob? job = _downloadJob;
        if (job != null && job.Id == id && !job.Completed)
        {
            return;
        }
        if (job != null && job.Id == id)
        {
            _downloadJob = null;
        }
        PostJson(new { type = "downloadClear", id });
    }

    private void PostDownloadState(DownloadJob job, string status, bool navigate = false, string? error = null)
    {
        double percent = job.TotalBytes > 0
            ? Math.Min(100.0, job.DownloadedBytes * 100.0 / job.TotalBytes)
            : 0.0;
        double speed = 0.0;
        if (status == "downloading" && job.DownloadedBytes > 0)
        {
            double elapsed = (DateTime.UtcNow - job.StartedAt).TotalSeconds;
            if (elapsed > 1)
            {
                speed = job.DownloadedBytes / elapsed;
            }
        }
        PostJson(new
        {
            type = "downloadState",
            id = job.Id,
            kind = job.Kind,
            status,
            navigate,
            fileName = job.FileName,
            targetPath = job.TargetPath,
            releaseVersion = job.ReleaseVersion,
            canInstall = job.Kind == "release" && job.Completed && File.Exists(job.TargetPath),
            totalBytes = job.TotalBytes,
            downloadedBytes = job.DownloadedBytes,
            percent,
            speed,
            error
        });
    }

    private static string SafePathSegment(string value)
    {
        string result = (value ?? "").Trim();
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            result = result.Replace(invalid, '_');
        }
        return result.Length == 0 ? "latest" : result;
    }

    private static bool IsIncrementalAssetName(string name)
    {
        string lower = name.ToLowerInvariant();
        return lower.Contains("增量") ||
               lower.Contains("incremental") ||
               lower.Contains("update") ||
               lower.Contains("patch") ||
               lower.Contains("hotfix") ||
               lower.Contains("diff");
    }

    private static int CompareVersion(string a, string b)
    {
        int[] pa = ParseVersionParts(a);
        int[] pb = ParseVersionParts(b);
        int len = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < len; i++)
        {
            int va = i < pa.Length ? pa[i] : 0;
            int vb = i < pb.Length ? pb[i] : 0;
            if (va != vb)
            {
                return va > vb ? 1 : -1;
            }
        }
        return 0;
    }

    private static string CleanReleaseNotes(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "";
        }
        string text = body;
        // WebUI 弹窗按纯文本显示，先去掉 GitHub Release 里的图片和 HTML 标签，保留文字条目。
        text = Regex.Replace(text, @"<img[^>]*>", "", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"!\[[^\]]*\]\([^)]*\)", "");
        text = Regex.Replace(text, @"\[([^\]]+)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"<[^>]+>", "");
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        text = text.Trim();
        const int maxLength = 12000;
        if (text.Length > maxLength)
        {
            text = text.Substring(0, maxLength).TrimEnd() + "\n…";
        }
        return text;
    }

    private static int[] ParseVersionParts(string text)
    {
        List<int> parts = new List<int>();
        string current = "";
        foreach (char c in text)
        {
            if (char.IsDigit(c))
            {
                current += c;
            }
            else if (current.Length > 0)
            {
                parts.Add(int.Parse(current));
                current = "";
            }
        }
        if (current.Length > 0)
        {
            parts.Add(int.Parse(current));
        }
        return parts.ToArray();
    }

    private void SetSetting(JsonElement root)
    {
        string key = root.TryGetProperty("key", out JsonElement k) ? (k.GetString() ?? "") : "";
        JsonElement v = root.TryGetProperty("value", out JsonElement valueElement) ? valueElement : default;
        switch (key)
        {
            case "dark":
                if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
                {
                    _settings.DarkMode = v.GetBoolean();
                }
                break;
            case "anim":
                if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
                {
                    _settings.EnableAnimation = v.GetBoolean();
                    ApplyNativeWindowTransitions();
                }
                break;
            case "backdrop":
                if (v.ValueKind == JsonValueKind.Number)
                {
                    _settings.BackdropType = v.GetInt32();
                }
                break;
            case "language":
                if (v.ValueKind == JsonValueKind.Number)
                {
                    _settings.Language = v.GetInt32();
                    Translator.CurrentLanguage = (AppLanguage)_settings.Language;
                    CaptureHostService.SyncMenuLanguage();
                    Text = Translator.IsEnglish
                        ? "Frame Gen + DLSS5 Enabler"
                        : "多帧生成+DLSS5开启工具";
                    PushGames();
                }
                break;
            case "fontSize":
                if (v.ValueKind == JsonValueKind.Number)
                {
                    int fontSize = v.GetInt32();
                    _settings.FontSize = fontSize < 0 ? 0 : (fontSize > 2 ? 2 : fontSize);
                }
                break;
            case "hsfLanguage":
                if (v.ValueKind == JsonValueKind.Number)
                {
                    int hsfLanguage = v.GetInt32();
                    _settings.HsfMenuLanguage = hsfLanguage < 0 ? 0 : (hsfLanguage > 2 ? 2 : hsfLanguage);
                }
                break;
            case "startupDialog":
                if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
                {
                    _settings.ShowStartupDialog = v.GetBoolean();
                }
                break;
            case "rememberGames":
                if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
                {
                    _settings.RememberGames = v.GetBoolean();
                    if (!_settings.RememberGames)
                    {
                        _games.Clear();
                        SaveGames();
                        PushGames();
                    }
                    else
                    {
                        SaveGames();
                    }
                }
                break;
            case "autoUpdate":
                if (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
                {
                    _settings.AutoCheckUpdate = v.GetBoolean();
                }
                break;
            case "gpu":
                _settings.SelectedGpuName = v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : "";
                break;
            case "downloadProxy":
                string rawProxy = v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : "";
                if (!DownloadTransport.TryNormalizeProxy(rawProxy, out string normalizedProxy))
                {
                    PostStatus(Lang("代理地址格式无效，示例：http://127.0.0.1:7890",
                        "Invalid proxy address. Example: http://127.0.0.1:7890"));
                    PostSettings();
                    return;
                }
                _settings.DownloadProxy = normalizedProxy;
                break;
        }
        _settings.Save();
        ApplyWindowTheme();
        PostSettings();
        if (key == "language")
        {
            PushGames();
        }
        if (key == "language" || key == "hsfLanguage")
        {
            _ = RefreshHsfAsync();
        }
    }

    private void PickWallpaper()
    {
        try
        {
            using OpenFileDialog dialog = new OpenFileDialog
            {
                Title = Lang("选择壁纸图片", "Select wallpaper image"),
                Filter = "图片 / Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DLSSFrameGenEnabler");
            Directory.CreateDirectory(dir);
            string dest = Path.Combine(dir, "wallpaper" + Path.GetExtension(dialog.FileName).ToLowerInvariant());
            File.Copy(dialog.FileName, dest, true);
            _settings.CustomWallpaperPath = dest;
            _settings.BackdropType = 4;
            _settings.Save();
            ApplyWindowTheme();
            PostSettings();
        }
        catch (Exception ex)
        {
            PostStatus(Lang("设置壁纸失败：" + ex.Message, "Failed to set wallpaper: " + ex.Message));
        }
    }

    private void ResetWallpaper()
    {
        _settings.CustomWallpaperPath = "";
        _settings.BackdropType = 0;
        _settings.Save();
        ApplyWindowTheme();
        PostSettings();
    }

    private void OpenUrl(JsonElement root)
    {
        string url = root.TryGetProperty("url", out JsonElement u) ? (u.GetString() ?? "") : "";
        OpenUrl(url);
    }

    private void OpenUrl(string url)
    {
        if (url.Length == 0)
        {
            return;
        }
        try
        {
            Uri uri = new Uri(url);
            if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            {
                Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            WriteLog("OpenUrl FAILED: " + ex.Message);
        }
    }

    private void OpenBackup()
    {
        try
        {
            Directory.CreateDirectory(BackupDir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + BackupDir + "\"")
            {
                UseShellExecute = true
            });
            PostSettings();
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开备份目录失败：" + ex.Message, "Failed to open backup folder: " + ex.Message));
        }
    }

    private void DeleteBackups(JsonElement root)
    {
        string baseDir = Path.GetFullPath(BackupDir);
        int deleted = 0;
        try
        {
            if (root.TryGetProperty("dirs", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in arr.EnumerateArray())
                {
                    string name = item.GetString() ?? "";
                    if (name.Length == 0)
                    {
                        continue;
                    }
                    string full = Path.GetFullPath(Path.Combine(baseDir, name));
                    if (!full.StartsWith(baseDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (Directory.Exists(full))
                    {
                        Directory.Delete(full, true);
                        deleted++;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            WriteLog("DeleteBackups FAILED: " + ex.Message);
        }
        PostSettings();
        PostStatus(Lang($"已删除 {deleted} 个备份", $"Deleted {deleted} backup(s)"));
    }

    // ---------------- SM86 配置 ----------------

    private GameInfo? FindGame(string exe)
    {
        foreach (GameInfo g in _games)
        {
            if (Norm(g.ExePath) == Norm(exe))
            {
                return g;
            }
        }
        return null;
    }

    private async Task OpenSm86ConfigAsync(GameInfo game)
    {
        string exeDir = Path.GetDirectoryName(game.ExePath) ?? "";
        string iniPath = SM86IniConfig.GetPath(exeDir);
        if (!File.Exists(iniPath))
        {
            await ShowChoiceAsync(
                Lang("找不到配置文件", "Configuration file not found"),
                Lang("游戏目录里没有 dlssg_sm86.ini，请先重新安装 SM86 方案。", "dlssg_sm86.ini is missing from the game folder. Reinstall the SM86 scheme first."),
                new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
            return;
        }

        Dictionary<string, string> cfg = SM86IniConfig.Read(iniPath);
        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["General.Enabled"] = Sm86Int(cfg, "General.Enabled", 1) != 0 ? "1" : "0",
            ["FrameGeneration.Engine"] = Sm86Str(cfg, "FrameGeneration.Engine", "DLSS"),
            ["FrameGeneration.MaxGeneratedFrames"] = Sm86Int(cfg, "FrameGeneration.MaxGeneratedFrames", 3).ToString(),
            ["DLSSG.Optimized"] = Math.Clamp(Sm86Int(cfg, "DLSSG.Optimized", 1), 0, 3).ToString(),
            ["DLSSG.Mode"] = Sm86Str(cfg, "DLSSG.Mode", "Quality"),
            ["DLSSG.Preset"] = Sm86Str(cfg, "DLSSG.Preset", "A"),
            ["SuperResolution.Mode"] = Sm86Str(cfg, "SuperResolution.Mode", "Off"),
            ["RayReconstruction.Mode"] = Sm86Str(cfg, "RayReconstruction.Mode", "Off"),
            ["Debug.DebugHud"] = Sm86Int(cfg, "Debug.DebugHud", 0) != 0 ? "1" : "0",
            ["Logging.Level"] = Math.Clamp(Sm86Int(cfg, "Logging.Level", 1), 0, 3).ToString(),
            ["Logging.FrameTiming"] = Sm86Int(cfg, "Logging.FrameTiming", 0) != 0 ? "1" : "0",
            ["XeSSFG.Mode"] = Sm86Str(cfg, "XeSSFG.Mode", "Quality"),
            ["XeSSFG.FlowResolution"] = Sm86Str(cfg, "XeSSFG.FlowResolution", "Middle"),
            ["XeSSFG.UseHudless"] = Sm86Str(cfg, "XeSSFG.UseHudless", "Auto")
        };

        PostJson(new
        {
            type = "sm86data",
            exe = game.ExePath,
            name = game.Name,
            proxy = FilePatcher.DetectSm86Proxy(exeDir),
            values
        });
    }

    private void SaveSm86(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement e) ? (e.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus("找不到这个游戏");
            return;
        }
        string exeDir = Path.GetDirectoryName(game.ExePath) ?? "";
        string iniPath = SM86IniConfig.GetPath(exeDir);
        if (!File.Exists(iniPath))
        {
            PostStatus("找不到 dlssg_sm86.ini，请先重新安装 SM86 方案");
            return;
        }

        _busy = true;
        try
        {
            string proxy = root.TryGetProperty("proxy", out JsonElement p) ? (p.GetString() ?? "") : "";
            if (!string.IsNullOrEmpty(proxy) &&
                !proxy.Equals(FilePatcher.DetectSm86Proxy(exeDir), StringComparison.OrdinalIgnoreCase))
            {
                string error = "";
                if (!FilePatcher.SwitchSm86Proxy(exeDir, proxy, out error))
                {
                    PostStatus("切换代理 DLL 失败：" + error);
                    return;
                }
            }

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("values", out JsonElement vals) && vals.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in vals.EnumerateObject())
                {
                    values[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                        ? (prop.Value.GetString() ?? "")
                        : prop.Value.ToString();
                }
            }

            File.Copy(iniPath, iniPath + ".bak", overwrite: true);
            SM86IniConfig.Apply(iniPath, values);
            PostStatus("SM86 配置已保存，请完全退出游戏后重新启动");
        }
        catch (Exception ex)
        {
            PostStatus("保存失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private void ResetSm86(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement e) ? (e.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus("找不到这个游戏");
            return;
        }
        string exeDir = Path.GetDirectoryName(game.ExePath) ?? "";
        string iniPath = SM86IniConfig.GetPath(exeDir);
        string patchDir = Path.Combine(AppContext.BaseDirectory, "Patches", "SM86多帧生成");
        bool ok = SM86IniConfig.RestoreDefault(iniPath, patchDir);
        PostStatus(ok ? "已恢复出厂 dlssg_sm86.ini，请完全退出游戏后重新启动" : "未找到出厂 ini 文件，请重新安装 SM86 方案");
    }

    private static int Sm86Int(Dictionary<string, string> cfg, string key, int fallback)
    {
        if (cfg.TryGetValue(key, out string value) && int.TryParse(value, out int num))
        {
            return num;
        }
        return fallback;
    }

    private static string Sm86Str(Dictionary<string, string> cfg, string key, string fallback)
    {
        if (cfg.TryGetValue(key, out string value) && value.Length > 0)
        {
            return value;
        }
        return fallback;
    }

    private async Task DemoSm86Async()
    {
        await Task.Delay(900);
        Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["General.Enabled"] = "1",
            ["FrameGeneration.Engine"] = "DLSS",
            ["FrameGeneration.MaxGeneratedFrames"] = "3",
            ["DLSSG.Optimized"] = "1",
            ["DLSSG.Preset"] = "A",
            ["SuperResolution.Mode"] = "Off",
            ["Logging.Level"] = "1",
            ["Logging.FrameTiming"] = "0",
            ["XeSSFG.FlowResolution"] = "Middle",
            ["XeSSFG.UseHudless"] = "Auto"
        };
        PostJson(new
        {
            type = "sm86data",
            exe = "",
            name = Lang("影之刃零 · PBZ", "Phantom Blade Zero · PBZ"),
            proxy = "version.dll",
            values
        });
    }

    private async Task DemoDetectAsync()
    {
        await Task.Delay(900);
        try
        {
            List<ProcessDetector.GameProcessInfo> real = ProcessDetector.GetRunningGames();
            WriteLog("detect demo: real candidates=" + real.Count);
            for (int i = 0; i < real.Count && i < 5; i++)
            {
                WriteLog("  " + real[i].ProcessName + " | " + real[i].ExePath + " | icon=" + (real[i].IconDataUrl.Length > 0));
            }
        }
        catch (Exception ex)
        {
            WriteLog("detect demo err: " + ex.Message);
        }
        string icon = ProcessDetector.GetExeIconDataUrl(Application.ExecutablePath);
        WriteLog("demo detect icon base64 len=" + icon.Length);
        List<DialogOption> opts = new List<DialogOption>
        {
            new DialogOption { Value = "i0", Label = Lang("影之刃零", "Phantom Blade Zero"), Desc = "Phantom Blade Zero  ·  PBZ-Win64-Shipping.exe  ·  4821 MB", Icon = icon },
            new DialogOption { Value = "i1", Label = Lang("鸣潮", "Wuthering Waves"), Desc = "Wuthering Waves  ·  Client-Win64-Shipping.exe  ·  3106 MB", Icon = icon },
            new DialogOption { Value = "i2", Label = Lang("明末：渊虚之羽", "Wuchang: Fallen Feathers"), Desc = "Wuchang: Fallen Feathers  ·  Wuchang-Win64-Shipping.exe  ·  2744 MB", Icon = icon },
            new DialogOption { Value = "cancel", Label = Lang("先不添加", "Don't add"), Desc = Lang("不会修改列表", "The list will not be changed") }
        };
        await ShowDialogAsync(
            Lang("检测到 3 个运行中的程序", "3 running programs detected"),
            Lang("选择要添加进列表的游戏（按游戏特征和内存排序）：", "Select games to add to the list (sorted by game traits and memory):"),
            opts);
    }

    // ---------------- 扫描 / 刷新 / 添加 ----------------

    private async Task RunScanAsync()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        PostStatus("正在扫描 Steam / Epic / GOG / Ubisoft 游戏库…");
        _games.RemoveAll(g => IsObsoleteGameEntry(g));

        List<GameInfo> scanned;
        try
        {
            scanned = await Task.Run(() =>
            {
                // 与正式版 AutoScanBtn_Click 完全一致的扫描顺序与去重
                List<GameInfo> first = GameScanner.ScanSteamGames();
                List<GameInfo> second = GameScanner.ScanEpicGames();
                List<GameInfo> second2 = GameScanner.ScanGOGGames();
                List<GameInfo> all = new List<GameInfo>();
                all.AddRange(first);
                all.AddRange(second);
                all.AddRange(second2);
                all.AddRange(GameScanner.ScanUbisoftGames());

                List<GameInfo> unique = new List<GameInfo>();
                HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (GameInfo g in all)
                {
                    string gp = g.GamePath.TrimEnd('\\', '/').ToLowerInvariant();
                    string ep = string.IsNullOrEmpty(g.ExePath) ? "" : g.ExePath.TrimEnd('\\', '/').ToLowerInvariant();
                    if (!hashSet.Contains(gp) && (string.IsNullOrEmpty(ep) || !hashSet.Contains(ep)))
                    {
                        hashSet.Add(gp);
                        if (!string.IsNullOrEmpty(ep))
                        {
                            hashSet.Add(ep);
                        }
                        unique.Add(g);
                    }
                }

                // 影之刃零特殊处理：手动添加（与正式版一致）
                string[] pbzPaths =
                {
                    @"D:\SteamLibrary\steamapps\common\PBZ",
                    @"C:\Program Files (x86)\Steam\steamapps\common\PBZ"
                };
                foreach (string pbzPath in pbzPaths)
                {
                    string pbzExe = Path.Combine(pbzPath, "platform", "steam", "PBZ.exe");
                    if (File.Exists(pbzExe))
                    {
                        string gp = pbzPath.TrimEnd('\\', '/').ToLowerInvariant();
                        string ep = pbzExe.TrimEnd('\\', '/').ToLowerInvariant();
                        if (!hashSet.Contains(gp) && !hashSet.Contains(ep))
                        {
                            hashSet.Add(gp);
                            hashSet.Add(ep);
                            GameInfo game = new GameInfo();
                            game.Name = Lang("影之刃零", "Phantom Blade Zero");
                            game.GamePath = pbzPath;
                            game.ExePath = pbzExe;
                            game.SupportsFrameGen = true;
                            game.SupportsDlss = true;
                            game.NativeSupportChecked = true;
                            unique.Add(game);
                        }
                        break;
                    }
                }

                return unique;
            });
        }
        catch (Exception ex)
        {
            _busy = false;
            PostStatus("扫描失败：" + ex.Message);
            return;
        }

        WriteLog($"scan completed: {scanned.Count} games found before dedupe");

        int added = 0;
        foreach (GameInfo game in scanned)
        {
            if (string.IsNullOrWhiteSpace(game.GamePath))
            {
                continue;
            }
            if (IsDuplicate(game))
            {
                continue;
            }
            _games.Add(game);
            added++;
        }

        SaveGames();
        _busy = false;
        PushGames();
        _ = RefreshModBadgesAsync();
        PostStatus($"扫描完成：新增 {added} 个，列表共 {_games.Count} 个游戏");
    }

    private async Task RefreshStatusAsync()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        PostStatus("正在刷新补丁状态…");

        await Task.Run(() =>
        {
            foreach (GameInfo game in _games)
            {
                try
                {
                    string exeDir = Path.GetDirectoryName(game.ExePath) ?? game.GamePath;
                    game.FrameGenEnabled = GameScanner.CheckFrameGenEnabled(game.GamePath, exeDir);
                    game.Dlss5Enabled = GameScanner.CheckDLSS5Enabled(game.GamePath, exeDir);
                    game.Dx9Dlss5Enabled = GameScanner.CheckDX9DLSS5Enabled(game.GamePath, exeDir);
                }
                catch
                {
                }
            }
        });

        SaveGames();
        _busy = false;
        PushGames();
        _ = RefreshModBadgesAsync();
        PostStatus($"状态已刷新（共 {_games.Count} 个游戏）");
    }

    private void AddFolder()
    {
        using FolderBrowserDialog dlg = new FolderBrowserDialog();
        dlg.Description = Lang("选择游戏文件夹，会自动识别里面的游戏 exe", "Select a game folder; the game exe inside will be detected automatically");
        dlg.UseDescriptionForTitle = true;
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        GameInfo? game = GameScanner.AddGameByDirectory(dlg.SelectedPath);
        if (game == null)
        {
            PostStatus("没能在这个文件夹里识别出游戏 exe");
            return;
        }
        if (IsDuplicate(game))
        {
            PostStatus("这个游戏已经在列表里了");
            return;
        }

        _games.Add(game);
        SaveGames();
        PushGames();
        PostStatus("已添加：" + GameDisplayName(game));
    }

    private void AddExe()
    {
        using OpenFileDialog dlg = new OpenFileDialog();
        dlg.Title = Lang("选择游戏 exe", "Select game exe");
        dlg.Filter = Lang("游戏程序 (*.exe)|*.exe", "Game executables (*.exe)|*.exe");
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        GameInfo? game = GameScanner.AddGameByExe(dlg.FileName);
        if (game == null)
        {
            PostStatus("没能识别这个 exe");
            return;
        }
        if (IsDuplicate(game))
        {
            PostStatus("这个游戏已经在列表里了");
            return;
        }

        _games.Add(game);
        SaveGames();
        PushGames();
        PostStatus("已添加：" + GameDisplayName(game));
    }

    private async Task ExportLogsAsync()
    {
        ShowProgress(Lang("正在打包日志…", "Packaging logs…"));
        string? zipPath = null;
        string? error = null;
        try
        {
            zipPath = BuildLogZip();
        }
        catch (Exception ex)
        {
            error = ex.Message;
            WriteLog("ExportLogs FAILED: " + ex);
        }
        HideProgress();

        if (zipPath != null)
        {
            string? choice = await ShowChoiceAsync(
                Lang("导出日志", "Export Logs"),
                Lang("日志已导出到桌面：\n" + zipPath, "Logs exported to Desktop:\n" + zipPath),
                new List<(string, string, string)>
                {
                    ("open", Lang("打开桌面", "Open Desktop"), ""),
                    ("ok", Lang("知道了", "Got it"), "")
                });
            if (choice == "open")
            {
                try { Process.Start("explorer.exe", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); }
                catch { }
            }
            return;
        }

        await ShowChoiceAsync(
            Lang("导出失败", "Export Failed"),
            Lang("日志导出失败：" + (error ?? "未知错误"), "Failed to export logs: " + (error ?? "Unknown error")),
            new List<(string, string, string)> { ("ok", Lang("知道了", "Got it"), "") });
    }

    private string BuildLogZip()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(desktop))
        {
            throw new IOException("Desktop folder not found");
        }
        Directory.CreateDirectory(desktop);

        string tempDir = Path.Combine(Path.GetTempPath(), "DFGE_Logs_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DLSSFrameGenEnabler");
            CopyLogForExport(Path.Combine(AppContext.BaseDirectory, "error.log"), Path.Combine(tempDir, "error.log"));
            CopyLogForExport(Path.Combine(AppContext.BaseDirectory, "startup.log"), Path.Combine(tempDir, "startup.log"));
            CopyLogForExport(Path.Combine(appData, "save_debug.log"), Path.Combine(tempDir, "save_debug.log"));
            CopyLogForExport(Path.Combine(appData, "settings.json"), Path.Combine(tempDir, "settings.json"));

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("导出时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("软件版本: " + Application.ProductVersion);
            sb.AppendLine("软件目录: " + AppContext.BaseDirectory);
            sb.AppendLine("操作系统: " + RuntimeInformation.OSDescription);
            sb.AppendLine("64 位系统: " + Environment.Is64BitOperatingSystem);
            sb.AppendLine(".NET: " + RuntimeInformation.FrameworkDescription);
            sb.AppendLine("处理器数: " + Environment.ProcessorCount);
            sb.AppendLine("深色模式: " + _settings.DarkMode);
            sb.AppendLine("动画效果: " + _settings.EnableAnimation);
            sb.AppendLine("窗口材质: " + _settings.BackdropType);
            sb.AppendLine("语言: " + _settings.Language);
            sb.AppendLine("字体大小: " + _settings.FontSize);
            sb.AppendLine("记住游戏列表: " + _settings.RememberGames);
            sb.AppendLine("启动弹窗: " + _settings.ShowStartupDialog);
            sb.AppendLine("选定显卡: " + (_settings.SelectedGpuName ?? ""));
            File.WriteAllText(Path.Combine(tempDir, "system_info.txt"), sb.ToString(), new UTF8Encoding(false));

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string zipPath = Path.Combine(desktop, "DLSS软件日志_" + stamp + ".zip");
            ZipFile.CreateFromDirectory(tempDir, zipPath, CompressionLevel.Optimal, false);
            return zipPath;
        }
        finally
        {
            try { Directory.Delete(tempDir, true); }
            catch { }
        }
    }

    private static void CopyLogForExport(string source, string destination)
    {
        if (!File.Exists(source))
        {
            return;
        }
        if (new FileInfo(source).Length > 5 * 1024 * 1024)
        {
            string[] lines = File.ReadAllLines(source);
            string[] tail = lines.Skip(Math.Max(0, lines.Length - 1000)).ToArray();
            File.WriteAllLines(destination, tail, new UTF8Encoding(false));
            return;
        }
        File.Copy(source, destination, true);
    }

    private void ApplyConfigName(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement x) ? (x.GetString() ?? "") : "";
        string name = root.TryGetProperty("name", out JsonElement n) ? (n.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        if (game.FrameGenMode != "高级模式")
        {
            PostStatus(Lang("配置名修改仅对高级模式开放", "Config name modify is only available for Advanced Mode"));
            return;
        }
        string[] allowed = new[]
        {
            "dinput8", "winmm", "d3d9", "d3d10", "d3d11", "d3d12",
            "dxgi", "dsound", "wininet", "winhttp", "binkw64", "bink2w64",
            "xinput1_1", "xinput1_2", "xinput1_3", "xinput1_4", "xinput9_1_0", "xinputuap"
        };
        if (!allowed.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            PostStatus(Lang("配置名不合法", "Invalid config name"));
            return;
        }
        try
        {
            string exeDir = Path.GetDirectoryName(game.ExePath) ?? "";
            string versionDll = Path.Combine(exeDir, "version.dll");
            string newDll = Path.Combine(exeDir, name + ".dll");
            if (!File.Exists(versionDll))
            {
                PostStatus(Lang("未找到 version.dll，请先确认高级模式已正确安装", "version.dll not found. Confirm Advanced Mode is installed"));
                return;
            }
            if (name.Equals("version", StringComparison.OrdinalIgnoreCase) || File.Exists(newDll))
            {
                PostStatus(Lang("目标配置文件已存在，请勿更改配置名", "The target config file already exists"));
                return;
            }
            File.Move(versionDll, newDll);
            FilePatcher.RecordConfigNameRename(game, versionDll, newDll);
            PostStatus(Lang("已修改为 " + name + ".dll，请自行测试能否进入游戏", "Renamed to " + name + ".dll. Test whether the game launches"));
        }
        catch (Exception ex)
        {
            WriteLog("ConfigName FAILED: " + ex);
            PostStatus(Lang("配置名修改失败：" + ex.Message, "Failed to modify config name: " + ex.Message));
        }
    }

    private void SendTroubleshootFiles(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement x) ? (x.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        if (!game.FrameGenEnabled)
        {
            PostStatus(Lang("请先开启多帧生成后再使用排错修复", "Enable frame generation before using troubleshoot repair"));
            return;
        }
        try
        {
            List<(string fileName, bool existsInGame)> files = FilePatcher.GetTroubleshootFiles(game);
            if (files.Count == 0)
            {
                PostStatus(Lang("没有找到可用的排错文件", "No troubleshoot files found"));
                return;
            }
            List<object> items = new List<object>();
            foreach ((string fileName, bool existsInGame) in files)
            {
                items.Add(new { name = fileName, exists = existsInGame });
            }
            PostJson(new { type = "troubleshootFiles", exe = game.ExePath, items });
        }
        catch (Exception ex)
        {
            WriteLog("TroubleshootFiles FAILED: " + ex);
            PostStatus(Lang("读取排错文件失败：" + ex.Message, "Failed to read troubleshoot files: " + ex.Message));
        }
    }

    private void RunTroubleshoot(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement x) ? (x.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        if (!game.FrameGenEnabled)
        {
            PostStatus(Lang("请先开启多帧生成后再使用排错修复", "Enable frame generation before using troubleshoot repair"));
            return;
        }
        try
        {
            List<string> selected = new List<string>();
            if (root.TryGetProperty("files", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in arr.EnumerateArray())
                {
                    string file = item.GetString() ?? "";
                    if (!string.IsNullOrWhiteSpace(file) && Path.GetFileName(file) == file)
                    {
                        selected.Add(file);
                    }
                }
            }
            selected = selected.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (selected.Count == 0)
            {
                PostStatus(Lang("没有选择任何排错文件", "No troubleshoot files selected"));
                return;
            }
            int replaced = FilePatcher.TroubleshootSelected(game, selected);
            if (replaced > 0) PostSettings();
            PostStatus(replaced > 0
                ? Lang($"排错修复完成，已替换 {replaced} 个文件", $"Troubleshoot completed, replaced {replaced} file(s)")
                : Lang("排错修复完成，但没有文件被替换", "Troubleshoot completed, but no files were replaced"));
        }
        catch (Exception ex)
        {
            WriteLog("TroubleshootRun FAILED: " + ex);
            PostStatus(Lang("排错修复失败：" + ex.Message, "Troubleshoot repair failed: " + ex.Message));
        }
    }

    private void SaveRemark(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement x) ? (x.GetString() ?? "") : "";
        GameInfo? game = FindGame(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        string remark = root.TryGetProperty("remark", out JsonElement r) ? (r.GetString() ?? "") : "";
        string tags = root.TryGetProperty("tags", out JsonElement t) ? (t.GetString() ?? "") : "";
        game.Remark = remark.Trim();
        game.Tags = tags.Trim();
        SaveGames();
        PushGames();
        PostStatus(Lang("备注/标签已保存", "Remark/tags saved"));
    }

    private void ClearGames()
    {
        _games.Clear();
        SaveGames();
        PushGames();
        PostStatus("列表已清空");
    }

    private void RemoveGame(GameInfo game)
    {
        string name = GameDisplayName(game);
        _games.Remove(game);
        _iconCache.Remove(game.ExePath);
        SaveGames();
        PushGames();
        PostStatus(Lang("已从列表移除：" + name, "Removed from list: " + name));
    }

    // ---------------- Smooth Motion ----------------

    private bool _smoothBusy;

    private static string FormatDriverVersion(uint version)
    {
        if (version == 0)
        {
            return "未知";
        }
        return (version / 100).ToString() + "." + (version % 100).ToString("00");
    }

    private static int JsonInt(JsonElement root, string key, int fallback)
    {
        if (root.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.Number)
        {
            try
            {
                return value.GetInt32();
            }
            catch
            {
            }
        }
        return fallback;
    }

    private async Task RefreshSmoothMotionAsync()
    {
        if (_smoothBusy)
        {
            PostStatus(Lang("Smooth Motion 正在处理，请稍候", "Smooth Motion is busy, please wait"));
            return;
        }
        _smoothBusy = true;
        try
        {
            PostJson(new { type = "smoothLoading" });
            GpuInfo gpu = GpuDetector.DetectPrimaryGpu();
            SmoothMotionNvapi.ProbeResult probe = await Task.Run(() => SmoothMotionNvapi.Probe());

            List<SmoothMotionNvapi.GameState> states = new List<SmoothMotionNvapi.GameState>();
            if (probe.Available)
            {
                List<SmoothMotionNvapi.GameRef> refs = new List<SmoothMotionNvapi.GameRef>();
                foreach (GameInfo game in _games)
                {
                    refs.Add(new SmoothMotionNvapi.GameRef(game.ExePath, game.Name));
                }
                try
                {
                    states = await Task.Run(() => SmoothMotionNvapi.ReadGames(refs));
                }
                catch (Exception ex)
                {
                    probe.Error = ex.Message;
                }
            }

            SmoothMotionModService.ModPackageInfo package = SmoothMotionModService.GetPackageInfo();
            List<object> gameItems = new List<object>();
            int modCount = 0;
            for (int i = 0; i < _games.Count; i++)
            {
                GameInfo game = _games[i];
                SmoothMotionNvapi.GameState? state = i < states.Count ? states[i] : null;
                SmoothMotionModService.ModGameStatus modStatus = SmoothMotionModService.GetStatus(game.ExePath, gpu.Series);
                if (modStatus.Installed)
                {
                    modCount++;
                }
                gameItems.Add(new
                {
                    exe = game.ExePath,
                    name = GameDisplayName(game),
                    profile = state != null ? state.ProfileName : "",
                    profileFound = state != null && state.ProfileFound,
                    enabled = state != null && state.Enabled,
                    apiMask = state != null ? state.ApiMask : 7,
                    error = state != null ? state.Error : (probe.Error ?? ""),
                    modInstalled = modStatus.Installed,
                    modConflict = modStatus.Conflict,
                    modWrongEngine = modStatus.WrongEngine,
                    modEngine = modStatus.Engine,
                    modExpectedEngine = modStatus.ExpectedEngine,
                    modMessage = modStatus.Message,
                    modDll = modStatus.DllPath
                });
            }

            PostJson(new
            {
                type = "smoothState",
                gpu = new
                {
                    name = gpu.Name,
                    series = gpu.Series,
                    isNvidia = gpu.IsNvidia,
                    official = gpu.Series is "RTX40" or "RTX50",
                    needsMod = gpu.Series is "RTX20" or "RTX30"
                },
                driver = new
                {
                    version = FormatDriverVersion(probe.DriverVersion),
                    branch = probe.Branch,
                    available = probe.Available,
                    supported = probe.SmoothMotionSupported,
                    baseEnabled = probe.BaseEnabled,
                    error = probe.Error
                },
                games = gameItems,
                mod = new
                {
                    ready = package.Ready,
                    anyReady = package.AnyReady,
                    rtx20Ready = package.Rtx20Ready,
                    rtx30Ready = package.Rtx30Ready,
                    rtx20Size = package.Rtx20Size,
                    rtx30Size = package.Rtx30Size,
                    rtx20Sha256 = package.Rtx20Sha256,
                    rtx30Sha256 = package.Rtx30Sha256,
                    rtx20Path = package.Rtx20Path,
                    rtx30Path = package.Rtx30Path,
                    supported = gpu.Series is "RTX20" or "RTX30",
                    engine = SmoothMotionModService.EngineForGpu(gpu.Series),
                    error = package.Error,
                    installedCount = modCount
                }
            });
            _ = RefreshModBadgesAsync();
        }
        catch (Exception ex)
        {
            PostJson(new { type = "smoothError", message = ex.Message });
        }
        finally
        {
            _smoothBusy = false;
        }
    }

    private static bool IsProcessElevated()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 用管理员权限启动同一 EXE 的一次性写入模式。
    /// 返回 null 表示用户在 UAC 里点了“否”；返回结果对象表示管理员进程已经执行完。
    /// </summary>
    private async Task<SmoothMotionNvapi.ApplyResult?> RunElevatedSmoothApplyAsync(
        GameInfo game,
        bool enabled,
        int apiMask)
    {
        string resultPath = Path.Combine(
            Path.GetTempPath(),
            "dfge-smooth-" + Guid.NewGuid().ToString("N") + ".json");

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = Application.ExecutablePath,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments =
                SmoothMotionElevated.ApplySwitch +
                " --exe \"" + game.ExePath.Replace("\"", "\\\"") + "\"" +
                " --name \"" + (game.Name ?? "").Replace("\"", "\\\"") + "\"" +
                " --enabled " + (enabled ? "1" : "0") +
                " --apis " + apiMask +
                " --result \"" + resultPath.Replace("\"", "\\\"") + "\""
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process == null)
            {
                return new SmoothMotionNvapi.ApplyResult
                {
                    Success = false,
                    Enabled = enabled,
                    ApiMask = apiMask,
                    Error = "无法启动管理员权限进程"
                };
            }

            await process.WaitForExitAsync();
            if (!File.Exists(resultPath))
            {
                return new SmoothMotionNvapi.ApplyResult
                {
                    Success = false,
                    Enabled = enabled,
                    ApiMask = apiMask,
                    Error = "管理员权限进程没有返回结果"
                };
            }

            string json = await File.ReadAllTextAsync(resultPath);
            SmoothMotionNvapi.ApplyResult? result = JsonSerializer.Deserialize<SmoothMotionNvapi.ApplyResult>(
                json,
                new JsonSerializerOptions { IncludeFields = true });
            return result ?? new SmoothMotionNvapi.ApplyResult
            {
                Success = false,
                Enabled = enabled,
                ApiMask = apiMask,
                Error = "管理员权限进程返回了空结果"
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED：用户在 UAC 提示里点了“否”。
            return null;
        }
        catch (Exception ex)
        {
            return new SmoothMotionNvapi.ApplyResult
            {
                Success = false,
                Enabled = enabled,
                ApiMask = apiMask,
                Error = ex.Message
            };
        }
        finally
        {
            try
            {
                if (File.Exists(resultPath))
                {
                    File.Delete(resultPath);
                }
            }
            catch
            {
            }
        }
    }

    private async Task<SmoothMotionNvapi.ApplyResult?> RunElevatedSmoothResetAsync(GameInfo game)
    {
        string resultPath = Path.Combine(
            Path.GetTempPath(),
            "dfge-smooth-" + Guid.NewGuid().ToString("N") + ".json");

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = Application.ExecutablePath,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments =
                SmoothMotionElevated.ResetSwitch +
                " --exe \"" + game.ExePath.Replace("\"", "\\\"") + "\"" +
                " --name \"" + (game.Name ?? "").Replace("\"", "\\\"") + "\"" +
                " --result \"" + resultPath.Replace("\"", "\\\"") + "\""
        };

        try
        {
            using Process? process = Process.Start(startInfo);
            if (process == null)
            {
                return new SmoothMotionNvapi.ApplyResult
                {
                    Success = false,
                    Error = "无法启动管理员权限进程"
                };
            }

            await process.WaitForExitAsync();
            if (!File.Exists(resultPath))
            {
                return new SmoothMotionNvapi.ApplyResult
                {
                    Success = false,
                    Error = "管理员权限进程没有返回结果"
                };
            }

            string json = await File.ReadAllTextAsync(resultPath);
            SmoothMotionNvapi.ApplyResult? result = JsonSerializer.Deserialize<SmoothMotionNvapi.ApplyResult>(
                json,
                new JsonSerializerOptions { IncludeFields = true });
            return result ?? new SmoothMotionNvapi.ApplyResult
            {
                Success = false,
                Error = "管理员权限进程返回了空结果"
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return null;
        }
        catch (Exception ex)
        {
            return new SmoothMotionNvapi.ApplyResult
            {
                Success = false,
                Error = ex.Message
            };
        }
        finally
        {
            try
            {
                if (File.Exists(resultPath))
                {
                    File.Delete(resultPath);
                }
            }
            catch
            {
            }
        }
    }

    private async Task ApplySmoothMotionAsync(JsonElement root)
    {
        if (_smoothBusy)
        {
            PostStatus(Lang("Smooth Motion 正在处理，请稍候", "Smooth Motion is busy, please wait"));
            return;
        }

        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        bool enabled = root.TryGetProperty("enabled", out JsonElement enabledElement) &&
            (enabledElement.ValueKind == JsonValueKind.True || enabledElement.ValueKind == JsonValueKind.False) &&
            enabledElement.GetBoolean();
        int apiMask = JsonInt(root, "apis", 7);
        if (apiMask <= 0)
        {
            apiMask = 7;
        }

        GameInfo? game = null;
        foreach (GameInfo item in _games)
        {
            if (Norm(item.ExePath) == Norm(exe))
            {
                game = item;
                break;
            }
        }
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }
        if (enabled && game.FrameGenEnabled && game.FrameGenMode == "高级模式")
        {
            PostJson(new
            {
                type = "smoothError",
                message = Lang(
                    "该游戏已开启 MFG 多帧生成。NVIDIA Smooth Motion 与 MFG 同时运行会冲突并导致游戏启动崩溃，请先还原多帧生成，或在安装 MFG 时选择关闭 Smooth Motion。",
                    "MFG frame generation is active for this game. NVIDIA Smooth Motion conflicts with it and crashes the game on launch. Restore MFG first, or choose to disable Smooth Motion when installing MFG."),
                exe = game.ExePath
            });
            PostStatus("该游戏已开启 MFG 多帧生成，不能同时开启 Smooth Motion");
            return;
        }

        _smoothBusy = true;
        SmoothMotionNvapi.ApplyResult result;
        try
        {
            // Enabled APIs 是驱动里的受保护设置，普通权限写会返回 -137。
            // 默认值 7（全开）本来就不写这一项；只有单 API 选择才需要临时提权。
            if (enabled && apiMask != 7 && !IsProcessElevated())
            {
                SmoothMotionNvapi.ApplyResult? elevatedResult =
                    await RunElevatedSmoothApplyAsync(game, enabled, apiMask);
                if (elevatedResult == null)
                {
                    PostJson(new
                    {
                        type = "smoothError",
                        message = Lang(
                            "写入 APIs 需要管理员权限，已取消。请重新选择并在 UAC 提示里点击“是”。",
                            "Administrator permission is required to write Enabled APIs. Select again and choose Yes in the UAC prompt."),
                        exe = game.ExePath
                    });
                    PostStatus(Lang(
                        "Smooth Motion 未写入：需要管理员权限",
                        "Smooth Motion not written: administrator permission required"));
                    return;
                }
                result = elevatedResult;
            }
            else
            {
                result = await Task.Run(() => SmoothMotionNvapi.Apply(game.ExePath, game.Name, enabled, apiMask));
            }
        }
        catch (Exception ex)
        {
            result = new SmoothMotionNvapi.ApplyResult { Error = ex.Message };
        }
        finally
        {
            _smoothBusy = false;
        }

        if (result.Success)
        {
            string message = enabled
                ? Lang("Smooth Motion 已开启：" + result.ProfileName, "Smooth Motion enabled: " + result.ProfileName)
                : Lang("Smooth Motion 已关闭：" + result.ProfileName, "Smooth Motion disabled: " + result.ProfileName);
            if (!string.IsNullOrWhiteSpace(result.Warning))
            {
                message += " · " + result.Warning;
            }
            PostStatus(message);
            await RefreshSmoothMotionAsync();
        }
        else
        {
            string error = result.Error ?? "";
            if (error.Contains("-175"))
            {
                error += Lang("。请右键以管理员身份运行本软件后重试。", ". Right-click the app and run as administrator, then retry.");
            }
            else if (error.Contains("-137"))
            {
                error += Lang("。写入 Enabled APIs 需要管理员权限。", ". Administrator permission is required to write Enabled APIs.");
            }
            PostJson(new { type = "smoothError", message = error, exe = game.ExePath });
            PostStatus(Lang("Smooth Motion 写入失败：" + error, "Smooth Motion write failed: " + error));
        }
    }

    private async Task ResetSmoothMotionAsync(JsonElement root)
    {
        if (_smoothBusy)
        {
            PostStatus(Lang("Smooth Motion 正在处理，请稍候", "Smooth Motion is busy, please wait"));
            return;
        }

        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = null;
        foreach (GameInfo item in _games)
        {
            if (Norm(item.ExePath) == Norm(exe))
            {
                game = item;
                break;
            }
        }
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        _smoothBusy = true;
        SmoothMotionNvapi.ApplyResult result;
        try
        {
            result = await Task.Run(() => SmoothMotionNvapi.Reset(game.ExePath, game.Name));

            // 删除 Enabled APIs 同样可能因为受保护设置返回 -137；普通权限先试一次，
            // 只有确实被权限挡住时才再启动一次管理员进程，避免每次恢复默认都弹 UAC。
            if (!IsProcessElevated() &&
                !string.IsNullOrWhiteSpace(result.Warning) &&
                (result.Warning.Contains("-137") || result.Warning.Contains("管理员权限")))
            {
                SmoothMotionNvapi.ApplyResult? elevatedResult =
                    await RunElevatedSmoothResetAsync(game);
                if (elevatedResult == null)
                {
                    PostJson(new
                    {
                        type = "smoothError",
                        message = Lang(
                            "恢复 Enabled APIs 需要管理员权限，已取消。请重新操作并在 UAC 提示里点击“是”。",
                            "Administrator permission is required to reset Enabled APIs. Try again and choose Yes in the UAC prompt."),
                        exe = game.ExePath
                    });
                    PostStatus(Lang(
                        "Smooth Motion 未完全恢复：需要管理员权限",
                        "Smooth Motion not fully reset: administrator permission required"));
                    return;
                }

                result = elevatedResult;
            }
        }
        catch (Exception ex)
        {
            result = new SmoothMotionNvapi.ApplyResult { Error = ex.Message };
        }
        finally
        {
            _smoothBusy = false;
        }

        if (result.Success)
        {
            PostStatus(Lang(
                string.IsNullOrWhiteSpace(result.Warning) ? "已恢复 Smooth Motion 默认" : result.Warning,
                string.IsNullOrWhiteSpace(result.Warning) ? "Smooth Motion restored to default" : result.Warning));
            await RefreshSmoothMotionAsync();
        }
        else
        {
            PostJson(new { type = "smoothError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("恢复默认失败：" + result.Error, "Restore failed: " + result.Error));
        }
    }

    private async Task DeploySmoothMotionModAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = null;
        foreach (GameInfo item in _games)
        {
            if (Norm(item.ExePath) == Norm(exe))
            {
                game = item;
                break;
            }
        }
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        GpuInfo gpu = GpuDetector.DetectPrimaryGpu();
        string message = SmoothMotionModService.Deploy(game.ExePath, gpu.Series);
        PostStatus(message);
        await RefreshSmoothMotionAsync();
    }

    private async Task RestoreSmoothMotionModAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = null;
        foreach (GameInfo item in _games)
        {
            if (Norm(item.ExePath) == Norm(exe))
            {
                game = item;
                break;
            }
        }
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        string message = SmoothMotionModService.Restore(game.ExePath);
        PostStatus(message);
        await RefreshSmoothMotionAsync();
    }

    private void OpenSmoothMotionLog()
    {
        string path = @"C:\NvPresent";
        if (!Directory.Exists(path))
        {
            PostStatus(Lang(
                "日志目录还不存在。先在游戏里开启 Smooth Motion 并运行一次，驱动才会创建 C:\\NvPresent。",
                "The log folder does not exist yet. Enable Smooth Motion and run the game once; the driver will create C:\\NvPresent."));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开日志目录失败：" + ex.Message, "Failed to open log folder: " + ex.Message));
        }
    }

    private void OpenSmoothMotionModFolder()
    {
        string path = SmoothMotionModService.PatchRoot;
        if (!Directory.Exists(path))
        {
            PostStatus(Lang(
                "内置补丁目录不存在：" + path + "。请重新安装完整软件包。",
                "Built-in patch folder does not exist: " + path + ". Please reinstall the complete package."));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开补丁目录失败：" + ex.Message, "Failed to open patch folder: " + ex.Message));
        }
    }

    private void OpenSmoothMotionModLog()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string rtxmfg = Path.Combine(localAppData, "RTXMFG");
        string path = Directory.Exists(rtxmfg) ? rtxmfg : @"C:\NvPresent";
        if (!Directory.Exists(path))
        {
            PostStatus(Lang(
                "还没有 Mod 日志目录。先部署 RTX30 补丁并运行一次游戏；RTX30 会在 %LOCALAPPDATA%\\RTXMFG 创建日志，官方驱动日志在 C:\\NvPresent。",
                "No Mod log folder yet. Deploy the RTX30 patch and run the game once; RTX30 creates logs in %LOCALAPPDATA%\\RTXMFG, official driver logs are in C:\\NvPresent."));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开 Mod 日志目录失败：" + ex.Message, "Failed to open Mod log folder: " + ex.Message));
        }
    }

    // ---------------- HSF ----------------

    private async Task RefreshHsfAsync()
    {
        if (_hsfBusy)
        {
            // 正在刷新/安装时再次请求刷新：记下来，等当前任务结束后自动补一次，避免页面停在旧状态。
            _hsfRefreshPending = true;
            return;
        }
        _hsfBusy = true;
        try
        {
            HsfService.PackageInfo package = HsfService.GetPackageInfo();
            GpuInfo gpu = GpuDetector.DetectPrimaryGpu();
            List<object> gameItems = new List<object>();
            int installedCount = 0;

            foreach (GameInfo game in _games)
            {
                HsfService.GameStatus state = HsfService.GetStatus(game.ExePath, game);
                if (state.Installed) installedCount++;
                gameItems.Add(new
                {
                    exe = game.ExePath,
                    name = GameDisplayName(game),
                    installed = state.Installed,
                    partial = state.Partial,
                    conflict = state.Conflict,
                    canInstall = state.CanInstall,
                    arch = state.Arch,
                    api = state.Api,
                    installDir = state.InstallDir,
                    installMode = state.InstallMode,
                    sourceEngine = state.IsSourceEngine,
                    reshadePresent = state.ReShadePresent,
                    reshadeReady = state.ReShadeReady,
                    reshadeProxy = state.ReShadeProxy,
                    reshadeVersion = state.ReShadeVersion,
                    reshadeKind = state.ReShadeKind,
                    message = state.Message,
                    version = state.HsfVersion,
                    installedLanguage = state.InstalledLanguage,
                    desiredLanguage = state.DesiredLanguage,
                    languageMismatch = state.LanguageMismatch,
                    launchPadInstalled = state.LaunchPadInstalled,
                    lumeniteDetected = state.LumeniteDetected,
                    flowSource = state.FlowSourceName,
                    mfgUnlockerInstalled = state.MfgUnlockerInstalled,
                    reflex2Installed = state.Reflex2Installed,
                    canInstallLaunchPad = state.CanInstallLaunchPad,
                    canInstallMfg = state.CanInstallMfgUnlocker
                });
            }

            PostJson(new
            {
                type = "hsfState",
                menuLanguage = HsfService.GetMenuLanguageMode(),
                desiredLanguage = HsfService.DesiredMenuLanguage,
                effectiveEnglish = HsfService.UseEnglishMenu(),
                package = new
                {
                    ready = package.Ready,
                    version = package.Version,
                    error = package.Error,
                    addon64Ready = package.Addon64Ready,
                    addon32Ready = package.Addon32Ready,
                    addon64Size = package.Addon64Size,
                    addon32Size = package.Addon32Size,
                    addon64Sha256 = package.Addon64Sha256,
                    addon32Sha256 = package.Addon32Sha256,
                    originalAddon64Ready = package.OriginalAddon64Ready,
                    originalAddon32Ready = package.OriginalAddon32Ready,
                    originalAddon64Size = package.OriginalAddon64Size,
                    originalAddon32Size = package.OriginalAddon32Size,
                    originalAddon64Sha256 = package.OriginalAddon64Sha256,
                    originalAddon32Sha256 = package.OriginalAddon32Sha256,
                    reshade64Ready = package.ReShade64Ready,
                    reshade32Ready = package.ReShade32Ready,
                    mfgUnlockerReady = package.MfgUnlockerReady,
                    mfgUnlockerSize = package.MfgUnlockerSize,
                    mfgUnlockerVersion = package.MfgUnlockerVersion,
                    reflex2Ready = package.Reflex2Ready,
                    launchPadSourceUrl = HsfService.LaunchPadSourceUrl,
                    installedCount = installedCount
                },
                gpu = new
                {
                    name = gpu.Name,
                    series = gpu.Series,
                    isNvidia = gpu.IsNvidia,
                    official = gpu.Series is "RTX50",
                    needsUnlocker = gpu.Series is "RTX20" or "RTX30" or "RTX40",
                    supported = gpu.IsNvidia && (gpu.Series is "RTX20" or "RTX30" or "RTX40" or "RTX50")
                },
                games = gameItems
            });
            _ = RefreshModBadgesAsync();
        }
        catch (Exception ex)
        {
            PostJson(new { type = "hsfError", message = ex.Message });
        }
        finally
        {
            _hsfBusy = false;
            if (_hsfRefreshPending)
            {
                _hsfRefreshPending = false;
                _ = RefreshHsfAsync();
            }
        }
    }

    private async Task InstallHsfAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        PostStatus(Lang("正在安装 HSF…", "Installing HSF…"));
        HsfService.InstallResult result = await Task.Run(() => HsfService.Install(game));
        if (result.Success)
        {
            PostStatus(result.Message);
        }
        else
        {
            PostJson(new { type = "hsfError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("HSF 安装失败：" + result.Error, "HSF install failed: " + result.Error));
        }
        await RefreshHsfAsync();
    }

    /// <summary>
    /// 从游戏卡片直接切换 HSF 菜单语言。目标语言会同步为全局 HSF 菜单语言，
    /// 然后按该语言还原并重装这一份游戏。
    /// </summary>
    private async Task SwitchHsfLanguageAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        string lang = root.TryGetProperty("lang", out JsonElement langElement) ? (langElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        if (lang != "en-US" && lang != "zh-CN")
        {
            HsfService.GameStatus before = HsfService.GetStatus(game.ExePath, game);
            lang = before.InstalledLanguage == "en-US" ? "zh-CN" : "en-US";
        }

        _settings.HsfMenuLanguage = lang == "en-US" ? 2 : 1;
        _settings.Save();
        PostSettings();

        PostStatus(Lang("正在切换 HSF 菜单语言…", "Switching HSF menu language…"));
        HsfService.InstallResult result = await Task.Run(() => HsfService.Install(game));
        if (result.Success)
        {
            PostStatus(result.Message);
        }
        else
        {
            PostJson(new { type = "hsfError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("HSF 菜单语言切换失败：" + result.Error, "HSF menu language switch failed: " + result.Error));
        }
        await RefreshHsfAsync();
    }

    private void SetHsfInstallMode(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        string mode = root.TryGetProperty("mode", out JsonElement modeElement) ? (modeElement.GetString() ?? "auto") : "auto";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        HsfService.GameStatus status = HsfService.GetStatus(game.ExePath, game);
        if (status.Installed || status.Partial)
        {
            PostStatus(Lang("请先还原 HSF，再修改安装目录。", "Restore HSF before changing the install directory."));
            return;
        }

        if (mode == "bin")
        {
            string exeDir = Path.GetDirectoryName(game.ExePath) ?? "";
            bool hasBin = Directory.Exists(Path.Combine(game.GamePath ?? "", "bin"))
                || Directory.Exists(Path.Combine(exeDir, "bin"));
            if (!hasBin)
            {
                PostStatus(Lang("这个游戏没有 bin 目录，无法强制安装到 bin。", "This game has no bin folder; cannot force installation into bin."));
                return;
            }
        }

        game.HsfInstallMode = mode;
        SaveGames();
        PostStatus(mode == "bin"
            ? Lang("HSF 安装目录已改为 bin。", "HSF install directory set to bin.")
            : mode == "root"
                ? Lang("HSF 安装目录已改为游戏根目录。", "HSF install directory set to game root.")
                : Lang("HSF 安装目录已恢复自动识别。", "HSF install directory set back to automatic."));
        _ = RefreshHsfAsync();
    }

    private async Task InstallHsfLaunchPadAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        HsfService.GameStatus hsStatus = HsfService.GetStatus(game.ExePath, game);
        if (!hsStatus.Installed)
        {
            PostJson(new { type = "hsfError", message = "请先安装 HSF，再安装 LaunchPad 光流源。", exe = game.ExePath });
            PostStatus(Lang("请先安装 HSF，再安装 LaunchPad 光流源。", "Install HSF before installing the LaunchPad optical-flow source."));
            return;
        }
        if (hsStatus.LaunchPadInstalled)
        {
            PostStatus(Lang("LaunchPad 光流源已经安装。", "LaunchPad optical-flow source is already installed."));
            await RefreshHsfAsync();
            return;
        }

        string jobId = "hsf-launchpad:" + Norm(game.ExePath);
        if (_hsfLaunchPadJobs.ContainsKey(jobId))
        {
            PostJson(new { type = "navigate", page = "download" });
            PostStatus(Lang("LaunchPad 正在下载，请到下载页面查看进度。",
                "LaunchPad is already downloading. Check the Downloads page for progress."));
            return;
        }

        string? method = await ShowChoiceAsync(
            Lang("安装 LaunchPad 光流源", "Install LaunchPad optical-flow source"),
            Lang("请选择安装方式：在线下载会从 iMMERSE 官方 GitHub 获取文件；导入本地文件支持已下载的 iMMERSE ZIP 压缩包或 MartysMods_LAUNCHPAD.fx（选 .fx 时需保留同级的 MartysMods 与 Textures 文件夹），并用 SHA-256 校验全部必需文件，确认是官方版本后自动安装。",
                "Choose how to install: Download fetches the files from the official iMMERSE GitHub; Import local file accepts a downloaded iMMERSE ZIP archive or MartysMods_LAUNCHPAD.fx (with its sibling MartysMods and Textures folders), verifies every required file with SHA-256, then installs automatically."),
            new List<(string, string, string)>
            {
                ("download",
                    Lang("在线下载", "Download online"),
                    Lang("从 iMMERSE 官方 GitHub 下载（现有方式）", "Fetch from the official iMMERSE GitHub (existing method)")),
                ("import",
                    Lang("导入本地文件", "Import local file"),
                    Lang("选择本地 ZIP 压缩包或 LaunchPad 文件，校验通过后自动安装", "Choose a local ZIP archive or LaunchPad file; install automatically after validation"))
            });
        if (method == null)
        {
            await RefreshHsfAsync();
            return;
        }

        if (method.Equals("import", StringComparison.OrdinalIgnoreCase))
        {
            string? localFile = PickHsfLaunchPadFile();
            if (string.IsNullOrWhiteSpace(localFile))
            {
                await RefreshHsfAsync();
                return;
            }

            PostStatus(Lang("正在校验本地 LaunchPad 文件并安装…", "Validating the local LaunchPad file and installing…"));
            HsfService.InstallResult importResult = await Task.Run(() => HsfService.InstallLaunchPadFromFile(game, localFile));
            if (importResult.Success)
            {
                PostStatus(importResult.Message);
            }
            else
            {
                PostJson(new { type = "hsfError", message = importResult.Error, exe = game.ExePath });
                PostStatus(importResult.Error);
            }
            await RefreshHsfAsync();
            return;
        }

        if (_hsfLaunchPadJobs.ContainsKey(jobId))
        {
            PostJson(new { type = "navigate", page = "download" });
            PostStatus(Lang("LaunchPad 正在下载，请到下载页面查看进度。",
                "LaunchPad is already downloading. Check the Downloads page for progress."));
            return;
        }

        LaunchPadDownloadJob job = new LaunchPadDownloadJob
        {
            Id = jobId,
            GameExe = game.ExePath,
            GameName = GameDisplayName(game),
            FileName = "iMMERSE LaunchPad · " + GameDisplayName(game),
            TargetPath = Path.GetDirectoryName(game.ExePath) ?? ""
        };
        _hsfLaunchPadJobs[jobId] = job;

        PostStatus(Lang("正在从 iMMERSE 官方 GitHub 下载 LaunchPad…", "Downloading LaunchPad from the official iMMERSE GitHub…"));
        PostLaunchPadDownloadState(job, "downloading", true);

        DateTime lastReport = DateTime.MinValue;
        IProgress<HsfService.LaunchPadProgress> progress = new Progress<HsfService.LaunchPadProgress>(p =>
        {
            if (job.Completed || job.Cancelled)
            {
                return;
            }
            job.DownloadedBytes = p.DownloadedBytes;
            job.TotalBytes = p.TotalBytes;
            DateTime now = DateTime.UtcNow;
            if ((now - lastReport).TotalMilliseconds < 300 && job.DownloadedBytes > 0)
            {
                return;
            }
            lastReport = now;
            PostLaunchPadDownloadState(job, "downloading");
        });

        HsfService.InstallResult result;
        try
        {
            result = await HsfService.InstallLaunchPadAsync(game, progress, job.Cts.Token);
        }
        catch (Exception ex)
        {
            result = new HsfService.InstallResult { Success = false, Error = ex.Message };
        }

        if (job.Cancelled)
        {
            PostLaunchPadDownloadState(job, "cancelled");
            _hsfLaunchPadJobs.Remove(jobId);
            PostStatus(Lang("已取消 LaunchPad 下载。", "LaunchPad download cancelled."));
            await RefreshHsfAsync();
            return;
        }

        if (result.Success)
        {
            job.Completed = true;
            if (job.TotalBytes <= 0)
            {
                job.TotalBytes = job.DownloadedBytes;
            }
            job.DownloadedBytes = job.TotalBytes;
            PostLaunchPadDownloadState(job, "completed");
            PostStatus(result.Message);
        }
        else
        {
            PostLaunchPadDownloadState(job, "failed", false, result.Error);
            PostJson(new { type = "hsfError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("LaunchPad 安装失败：" + result.Error, "LaunchPad install failed: " + result.Error));
        }
        _hsfLaunchPadJobs.Remove(jobId);
        await RefreshHsfAsync();
    }

    private string? PickHsfLaunchPadFile()
    {
        try
        {
            string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            using OpenFileDialog dialog = new OpenFileDialog
            {
                Title = Lang("选择 iMMERSE LaunchPad 文件", "Select iMMERSE LaunchPad file"),
                Filter = Lang(
                    "iMMERSE LaunchPad 文件|*.zip;*.fx|iMMERSE 压缩包|*.zip|LaunchPad 效果文件|*.fx|所有文件|*.*",
                    "iMMERSE LaunchPad files|*.zip;*.fx|iMMERSE archives|*.zip|LaunchPad effect files|*.fx|All files|*.*"),
                CheckFileExists = true,
                Multiselect = false,
                InitialDirectory = Directory.Exists(downloads) ? downloads : ""
            };
            return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
        }
        catch
        {
            return null;
        }
    }

    private void PostLaunchPadDownloadState(
        LaunchPadDownloadJob job,
        string status,
        bool navigate = false,
        string? error = null)
    {
        double percent = job.TotalBytes > 0
            ? Math.Min(100.0, job.DownloadedBytes * 100.0 / job.TotalBytes)
            : 0.0;
        double speed = 0.0;
        if (status == "downloading" && job.DownloadedBytes > 0)
        {
            double elapsed = (DateTime.UtcNow - job.StartedAt).TotalSeconds;
            if (elapsed > 1)
            {
                speed = job.DownloadedBytes / elapsed;
            }
        }
        PostJson(new
        {
            type = "downloadState",
            id = job.Id,
            kind = "hsfLaunchPad",
            status,
            navigate,
            fileName = job.FileName,
            targetPath = job.TargetPath,
            releaseVersion = "",
            totalBytes = job.TotalBytes,
            downloadedBytes = job.DownloadedBytes,
            percent,
            speed,
            error
        });
    }

    private void CancelHsfLaunchPadDownload(string id)
    {
        if (!_hsfLaunchPadJobs.TryGetValue(id, out LaunchPadDownloadJob? job) || job.Cancelled || job.Completed)
        {
            return;
        }
        job.Cancelled = true;
        try
        {
            job.Cts.Cancel();
        }
        catch
        {
        }
    }

    private async Task InstallHsfMfgAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        PostStatus(Lang("正在把 MFG-Unlocker 放入 HSF helper 的 mods 目录…", "Installing MFG-Unlocker into the HSF helper mods folder…"));
        HsfService.InstallResult result = await Task.Run(() => HsfService.InstallMfgUnlocker(game));
        if (result.Success)
        {
            PostStatus(result.Message);
        }
        else
        {
            PostJson(new { type = "hsfError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("MFG-Unlocker 安装失败：" + result.Error, "MFG-Unlocker install failed: " + result.Error));
        }
        await RefreshHsfAsync();
    }

    private async Task RestoreHsfAsync(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏，请刷新列表后重试", "Game not found, refresh the list and try again"));
            return;
        }

        HsfService.InstallResult result = await Task.Run(() => HsfService.Restore(game));
        if (result.Success)
        {
            PostStatus(result.Message);
        }
        else
        {
            PostJson(new { type = "hsfError", message = result.Error, exe = game.ExePath });
            PostStatus(Lang("HSF 还原失败：" + result.Error, "HSF restore failed: " + result.Error));
        }
        await RefreshHsfAsync();
    }

    private GameInfo? FindGameByExe(string exe)
    {
        foreach (GameInfo item in _games)
        {
            if (Norm(item.ExePath) == Norm(exe))
            {
                return item;
            }
        }
        return null;
    }

    private void OpenHsfPatchFolder()
    {
        string path = HsfService.PatchRoot;
        if (!Directory.Exists(path))
        {
            PostStatus(Lang(
                "内置 HSF 补丁目录不存在：" + path + "。请重新安装完整软件包。",
                "Built-in HSF folder does not exist: " + path + ". Please reinstall the complete package."));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开 HSF 补丁目录失败：" + ex.Message, "Failed to open the HSF patch folder: " + ex.Message));
        }
    }

    private void OpenHsfGameFolder(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        string dir = Path.GetDirectoryName(game.ExePath) ?? "";
        if (!Directory.Exists(dir))
        {
            PostStatus(Lang("游戏目录不存在", "Game folder not found"));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开游戏目录失败：" + ex.Message, "Failed to open the game folder: " + ex.Message));
        }
    }

    private void OpenHsfLog(JsonElement root)
    {
        string exe = root.TryGetProperty("exe", out JsonElement exeElement) ? (exeElement.GetString() ?? "") : "";
        GameInfo? game = FindGameByExe(exe);
        if (game == null)
        {
            PostStatus(Lang("找不到这个游戏", "Game not found"));
            return;
        }
        string dir = Path.GetDirectoryName(game.ExePath) ?? "";
        string logPath = Path.Combine(dir, "ReShade.log");
        if (!File.Exists(logPath))
        {
            PostStatus(Lang(
                "ReShade 还没有生成日志。先进游戏按 Home 打开 ReShade 菜单，确认 Add-ons 里 HSF 已启用，再回来看。",
                "ReShade has not created a log yet. Launch the game, press Home, confirm HSF is enabled in Add-ons, then check again."));
        }
        try
        {
            if (File.Exists(logPath))
            {
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + logPath + "\"") { UseShellExecute = true });
            }
            else if (Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            PostStatus(Lang("打开 HSF 日志失败：" + ex.Message, "Failed to open the HSF log: " + ex.Message));
        }
    }

    // ---------------- 推送到前端 ----------------

    private static string GameDisplayName(GameInfo game)
    {
        if (!Translator.IsEnglish)
        {
            return game.Name;
        }
        string? fromDb = GameNameDatabase.GetGameName(game.ExePath, true);
        if (!string.IsNullOrWhiteSpace(fromDb))
        {
            return fromDb;
        }
        string root = Path.GetDirectoryName(game.ExePath) ?? "";
        return GameNameDatabase.EnglishFallback(game.Name, game.ExePath, root);
    }

    private static string ModBadgeKey(string? exePath)
    {
        return (exePath ?? "").Trim().TrimEnd('\\', '/').ToLowerInvariant();
    }

    /// <summary>
    /// 主页封面上的已安装帧生成 Mod 标记：只识别 HSF 与 Smooth Motion
    /// （Smooth Motion 包含官方驱动 profile 已开启，以及 RTX 20/30 内置补丁已部署）。
    /// NVAPI 与文件哈希都放到后台线程，避免卡住 WebView 消息循环。
    /// </summary>
    private async Task RefreshModBadgesAsync()
    {
        int seq = Interlocked.Increment(ref _modBadgeRefreshSeq);
        List<GameInfo> snapshot = _games.ToList();
        Dictionary<string, GameModBadges> result = await Task.Run(() =>
        {
            var map = new Dictionary<string, GameModBadges>(StringComparer.OrdinalIgnoreCase);
            GpuInfo gpu = GpuDetector.DetectPrimaryGpu();
            List<SmoothMotionNvapi.GameState> states = new List<SmoothMotionNvapi.GameState>();
            try
            {
                SmoothMotionNvapi.ProbeResult probe = SmoothMotionNvapi.Probe();
                if (probe.Available)
                {
                    List<SmoothMotionNvapi.GameRef> refs = snapshot
                        .Select(g => new SmoothMotionNvapi.GameRef(g.ExePath, g.Name))
                        .ToList();
                    states = SmoothMotionNvapi.ReadGames(refs) ?? states;
                }
            }
            catch
            {
            }

            for (int i = 0; i < snapshot.Count; i++)
            {
                GameInfo game = snapshot[i];
                bool hsf = false;
                try
                {
                    if (!string.IsNullOrWhiteSpace(game.ExePath) && File.Exists(game.ExePath))
                    {
                        hsf = HsfService.GetStatus(game.ExePath, game).Installed;
                    }
                }
                catch
                {
                }

                bool smoothMotion = false;
                try
                {
                    smoothMotion = SmoothMotionModService.GetStatus(game.ExePath, gpu.Series).Installed;
                }
                catch
                {
                }
                if (!smoothMotion && i < states.Count && states[i] != null)
                {
                    smoothMotion = states[i].Enabled;
                }

                map[ModBadgeKey(game.ExePath)] = new GameModBadges
                {
                    Hsf = hsf,
                    SmoothMotion = smoothMotion
                };
            }
            return map;
        });

        if (seq != _modBadgeRefreshSeq || IsDisposed) return;
        lock (_modBadgeLock)
        {
            _modBadges = result;
        }
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action(PushGames)); } catch { }
        }
        else
        {
            PushGames();
        }
    }

    private void PushGames()
    {
        List<object> items = new List<object>();
        foreach (GameInfo game in _games)
        {
            bool frameGen = game.FrameGenEnabled;
            bool dlss5 = game.Dlss5Enabled;
            bool dx9 = game.Dx9Dlss5Enabled;

            string status;
            string kind;
            if (frameGen && dlss5)
            {
                status = Lang("已开启（多帧 + DLSS5）", "Enabled (Frame Gen + DLSS5)");
                kind = "on";
            }
            else if (frameGen)
            {
                status = Lang("已开启（多帧生成）", "Enabled (Frame Gen)");
                kind = "on";
            }
            else if (dlss5)
            {
                status = Lang("已开启（DLSS5）", "Enabled (DLSS5)");
                kind = "on";
            }
            else if (dx9)
            {
                status = Lang("已开启（DX9 DLSS5）", "Enabled (DX9 DLSS5)");
                kind = "on";
            }
            else
            {
                status = Lang("未开启", "Not Enabled");
                kind = "off";
            }

            string exeDirForSm86 = Path.GetDirectoryName(game.ExePath) ?? "";
            bool sm86 = exeDirForSm86.Length > 0 && File.Exists(SM86IniConfig.GetPath(exeDirForSm86));
            bool modHsf = false;
            bool modSmoothMotion = false;
            lock (_modBadgeLock)
            {
                if (_modBadges.TryGetValue(ModBadgeKey(game.ExePath), out GameModBadges? badge))
                {
                    modHsf = badge.Hsf;
                    modSmoothMotion = badge.SmoothMotion;
                }
            }

            List<string> tagsList = new List<string>();
            if (!string.IsNullOrWhiteSpace(game.Remark))
            {
                tagsList.Add("\uD83D\uDCDD " + game.Remark);
            }
            if (!string.IsNullOrWhiteSpace(game.Tags))
            {
                tagsList.Add("\uD83C\uDFF7\uFE0F " + game.Tags);
            }

            items.Add(new
            {
                name = GameDisplayName(game),
                exe = game.ExePath,
                gamePath = game.GamePath,
                status,
                kind,
                icon = GetIcon(game.ExePath),
                poster = GamePoster.GetPoster(game),
                tags = string.Join("  |  ", tagsList),
                sm86,
                modHsf,
                modSmoothMotion,
                supportsFrameGen = game.SupportsFrameGen,
                supportsDlss = game.SupportsDlss,
                graphicsRepair = GraphicsOptionsRepairService.GetRepairKindValue(game),
                frameOn = frameGen,
                dlssOn = dlss5,
                frameMode = game.FrameGenMode ?? "",
                remark = game.Remark ?? "",
                tagList = game.Tags ?? "",
                gitc = game.GitcVersion,
                gpu = game.GpuSeries
            });
        }

        PostJson(new { type = "games", total = items.Count, items });
    }

    private static readonly Dictionary<string, string> StatusEn = new Dictionary<string, string>
    {
        ["还有操作正在进行，请稍候再试"] = "Another operation is in progress, please wait.",
        ["找不到这个游戏，请刷新状态后重试"] = "Game not found, refresh the status and try again.",
        ["这个游戏不支持多帧生成：目录里没有检测到 DLSS / 帧生成特征"] = "This game does not support frame generation: no DLSS / frame-gen signature found.",
        ["多帧生成已还原"] = "Frame generation restored.",
        ["还原失败，可能没有找到备份记录"] = "Restore failed, no backup record found.",
        ["经典多帧生成安装完成"] = "Classic frame generation installed.",
        ["安装失败，请检查游戏目录权限"] = "Installation failed, check folder permissions.",
        ["MFG 多帧生成安装完成"] = "MFG frame generation installed.",
        ["已关闭 Smooth Motion 并安装 MFG 多帧生成"] = "Smooth Motion disabled and MFG frame generation installed.",
        ["关闭 Smooth Motion 失败，请先完全退出游戏，或在 NVIDIA App 中手动关闭平滑运动后重试"] = "Could not disable Smooth Motion. Exit the game completely, or turn off Smooth Motion manually in NVIDIA App and try again.",
        ["该游戏已开启 MFG 多帧生成，不能同时开启 Smooth Motion"] = "MFG frame generation is active for this game; Smooth Motion cannot be enabled at the same time.",
        ["还原失败：没有找到备份记录，或有补丁文件被占用。请先完全关闭游戏（包括 UnityCrashHandler64 等残留进程）后再点一次还原"] = "Restore failed: no backup record was found, or a patch file is locked. Close the game completely (including leftover UnityCrashHandler64 processes) and try restoring again.",
        ["还原未完成：没有找到备份记录，或部分补丁文件被游戏进程占用。请完全关闭游戏（包括 UnityCrashHandler64）后再点一次还原"] = "Restore incomplete: no backup record was found, or some patch files are locked by the game process. Close the game completely (including UnityCrashHandler64) and restore again.",
        ["SM86 多帧生成安装完成，可在下方「配置多帧生成」调整参数"] = "SM86 frame generation installed. Use \"Configure\" below to tune it.",
        ["DLSS5 已还原"] = "DLSS5 restored.",
        ["DLSS NR 模型安装失败"] = "Failed to install the DLSS NR model.",
        ["已还原，状态已重新检测"] = "Restored, status re-checked.",
        ["添加失败，这个 exe 没能识别成游戏"] = "Failed to add: this exe was not recognized as a game.",
        ["这个游戏已经在列表里了"] = "This game is already in the list.",
        ["日志文件还不存在，先运行一次再来看"] = "Log file does not exist yet, run the app once first.",
        ["找不到这个游戏"] = "Game not found.",
        ["找不到 dlssg_sm86.ini，请先重新安装 SM86 方案"] = "dlssg_sm86.ini not found, reinstall the SM86 scheme first.",
        ["SM86 配置已保存，请完全退出游戏后重新启动"] = "SM86 configuration saved. Fully exit the game and relaunch.",
        ["已恢复出厂 dlssg_sm86.ini，请完全退出游戏后重新启动"] = "Factory dlssg_sm86.ini restored. Fully exit the game and relaunch.",
        ["未找到出厂 ini 文件，请重新安装 SM86 方案"] = "Factory ini not found, reinstall the SM86 scheme.",
        ["正在扫描 Steam / Epic / GOG / Ubisoft 游戏库…"] = "Scanning Steam / Epic / GOG / Ubisoft libraries…",
        ["正在刷新补丁状态…"] = "Refreshing patch status…",
        ["没能在这个文件夹里识别出游戏 exe"] = "No game exe was recognized in this folder.",
        ["没能识别这个 exe"] = "This exe was not recognized.",
        ["列表已清空"] = "List cleared.",
        ["显卡选项修复完成"] = "Graphics options repaired.",
        ["显卡选项修复未完成"] = "Graphics options repair was incomplete.",
        ["该游戏暂不支持一键修复显卡选项"] = "One-click graphics repair is not available for this game yet."
    };

    private void PostStatus(string text)
    {
        PostJson(new { type = "status", text = Translator.IsEnglish ? TranslateStatus(text) : text });
    }

    private static string TranslateStatus(string text)
    {
        if (StatusEn.TryGetValue(text, out string? exact))
        {
            return exact;
        }
        if (text.StartsWith("已添加："))
        {
            return "Added: " + text.Substring(4);
        }
        if (text.StartsWith("操作失败："))
        {
            return "Operation failed: " + text.Substring(5);
        }
        if (text.StartsWith("扫描失败："))
        {
            return "Scan failed: " + text.Substring(5);
        }
        if (text.StartsWith("检测失败："))
        {
            return "Detection failed: " + text.Substring(5);
        }
        if (text.StartsWith("基础文件安装失败："))
        {
            return "Failed to install base files: " + text.Substring(9);
        }
        if (text.StartsWith("切换代理 DLL 失败："))
        {
            return "Failed to switch proxy DLL: " + text.Substring(12);
        }
        if (text.StartsWith("保存失败："))
        {
            return "Save failed: " + text.Substring(5);
        }
        if (text.StartsWith("打开失败："))
        {
            return "Failed to open: " + text.Substring(5);
        }
        if (text.StartsWith("路径不存在："))
        {
            return "Path not found: " + text.Substring(6);
        }
        if (text.StartsWith("扫描完成："))
        {
            Match scan = Regex.Match(text, @"扫描完成：新增 (\d+) 个，列表共 (\d+) 个游戏");
            if (scan.Success)
            {
                return "Scan complete: " + scan.Groups[1].Value + " new, " + scan.Groups[2].Value + " games in total.";
            }
            return "Scan complete.";
        }
        if (text.StartsWith("状态已刷新"))
        {
            Match refresh = Regex.Match(text, @"状态已刷新（共 (\d+) 个游戏）");
            if (refresh.Success)
            {
                return "Status refreshed (" + refresh.Groups[1].Value + " games).";
            }
            return "Status refreshed.";
        }
        if (text.StartsWith("GITC DLSS5 ") && text.Contains("安装成功"))
        {
            return "GITC DLSS5 installed. Press Home in game and enable NR manually (off by default).";
        }
        return text;
    }

    private string GetIcon(string exe)
    {
        if (string.IsNullOrWhiteSpace(exe))
        {
            return "";
        }
        if (_iconCache.TryGetValue(exe, out string? cached))
        {
            return cached;
        }

        string data = IconExtractor.GetDataUrl(exe);
        _iconCache[exe] = data;
        return data;
    }

    // ---------------- 窗口 ----------------

    private async Task ScanThenSnapAsync()
    {
        await RunScanAsync();
        await SnapAsync();
    }

    private async Task SnapAsync()
    {
        try
        {
            await Task.Delay(8000);
            string path = Path.Combine(AppContext.BaseDirectory, "预览_主界面.png");
            using (FileStream fs = File.Create(path))
            {
                await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            }
            WriteLog("snapshot saved: " + path);
        }
        catch (Exception ex)
        {
            WriteLog("Snapshot FAILED: " + ex.Message);
        }
        Close();
    }

    private void BeginDragMove()
    {
        if (_windowMaximized || _windowAnimating || WindowState == FormWindowState.Maximized)
        {
            return;
        }
        WriteLog("drag start");
        _ = ReleaseCapture();
        _ = SendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
    }

    private void ToggleMaximize()
    {
        if (_windowAnimating)
        {
            return;
        }

        if (!_settings.EnableAnimation)
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
                _windowMaximized = false;
                return;
            }
            if (_windowMaximized)
            {
                Bounds = _windowRestoreBounds;
                _windowMaximized = false;
            }
            else
            {
                _windowRestoreBounds = Bounds;
                Bounds = Screen.FromControl(this).WorkingArea;
                _windowMaximized = true;
            }
            return;
        }

        if (WindowState == FormWindowState.Maximized)
        {
            _windowMaximized = true;
            _windowRestoreBounds = RestoreBounds;
        }

        if (_windowMaximized)
        {
            AnimateWindowTo(_windowRestoreBounds, false);
        }
        else
        {
            _windowRestoreBounds = Bounds;
            AnimateWindowTo(Screen.FromControl(this).WorkingArea, true);
        }
    }

    private void AnimateWindowTo(Rectangle target, bool toMaximized)
    {
        if (WindowState != FormWindowState.Normal)
        {
            WindowState = FormWindowState.Normal;
        }

        if (Bounds == target)
        {
            _windowMaximized = toMaximized;
            return;
        }

        _windowAnimFrom = Bounds;
        _windowAnimTo = target;
        _windowAnimToMax = toMaximized;
        _windowAnimStart = DateTime.UtcNow;
        _windowAnimating = true;
        _windowAnimTimer.Start();
    }

    private void WindowAnimTimer_Tick(object? sender, EventArgs e)
    {
        double progress = Math.Min(1.0, (DateTime.UtcNow - _windowAnimStart).TotalMilliseconds / 190.0);
        double eased = 1 - Math.Pow(1 - progress, 3);
        Bounds = new Rectangle(
            (int)Math.Round(_windowAnimFrom.X + (_windowAnimTo.X - _windowAnimFrom.X) * eased),
            (int)Math.Round(_windowAnimFrom.Y + (_windowAnimTo.Y - _windowAnimFrom.Y) * eased),
            (int)Math.Round(_windowAnimFrom.Width + (_windowAnimTo.Width - _windowAnimFrom.Width) * eased),
            (int)Math.Round(_windowAnimFrom.Height + (_windowAnimTo.Height - _windowAnimFrom.Height) * eased));

        if (progress >= 1.0)
        {
            _windowAnimTimer.Stop();
            Bounds = _windowAnimTo;
            _windowMaximized = _windowAnimToMax;
            _windowAnimating = false;
        }
    }


    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        try
        {
            DownloadJob? job = _downloadJob;
            if (job != null)
            {
                job.Cancelled = true;
                job.ReadCts?.Cancel();
            }
        }
        catch
        {
        }
        try { _windowAnimTimer.Stop(); _windowAnimTimer.Dispose(); } catch { }
        try
        {
            if (CaptureHostService.IsRunning)
            {
                CaptureHostService.Stop();
            }
        }
        catch
        {
        }
        try
        {
            _web.Dispose();
        }
        catch
        {
        }
        base.OnFormClosed(e);
    }

    internal static void WriteStartupLog(string message)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "startup.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}\n",
                new UTF8Encoding(false));
        }
        catch
        {
        }
    }

    private static void WriteLog(string message)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "error.log"),
                $"[{DateTime.Now:yyyy/MM/dd HH:mm:ss}] {message}\n");
        }
        catch
        {
        }
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}



