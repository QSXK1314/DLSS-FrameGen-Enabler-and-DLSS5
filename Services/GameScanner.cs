using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DLSSFrameGenEnabler_WinUI3.Models;

namespace DLSSFrameGenEnabler_WinUI3.Services
{
    public class GameScanner
    {
        // 限制深度的文件搜索（避免遍历整个大目录导致性能问题）
        private static string[] GetFilesWithDepthLimit(string rootPath, string searchPattern, int maxDepth = 3)
        {
            var result = new List<string>();
            try
            {
                // 第一层
                result.AddRange(Directory.GetFiles(rootPath, searchPattern, SearchOption.TopDirectoryOnly));
                if (maxDepth <= 1) return result.ToArray();
                
                // 递归子目录（限制深度）
                SearchFilesRecursive(rootPath, searchPattern, 1, maxDepth, result);
            }
            catch { }
            return result.ToArray();
        }
        
        private static void SearchFilesRecursive(string dir, string pattern, int currentDepth, int maxDepth, List<string> result)
        {
            if (currentDepth >= maxDepth) return;
            try
            {
                foreach (var subDir in Directory.GetDirectories(dir))
                {
                    try
                    {
                        result.AddRange(Directory.GetFiles(subDir, pattern, SearchOption.TopDirectoryOnly));
                        if (currentDepth + 1 < maxDepth)
                        {
                            SearchFilesRecursive(subDir, pattern, currentDepth + 1, maxDepth, result);
                        }
                    }
                    catch { } // 跳过无权限的目录
                }
            }
            catch { }
        }
        
        // 限制深度的目录搜索
        private static string[] GetDirectoriesWithDepthLimit(string rootPath, string searchPattern, int maxDepth = 3)
        {
            var result = new List<string>();
            try
            {
                SearchDirectoriesRecursive(rootPath, searchPattern, 0, maxDepth, result);
            }
            catch { }
            return result.ToArray();
        }
        
        private static void SearchDirectoriesRecursive(string dir, string pattern, int currentDepth, int maxDepth, List<string> result)
        {
            if (currentDepth >= maxDepth) return;
            try
            {
                foreach (var subDir in Directory.GetDirectories(dir))
                {
                    try
                    {
                        var dirName = Path.GetFileName(subDir);
                        // "*" 匹配所有目录
                        if (pattern == "*" || dirName.Equals(pattern, StringComparison.OrdinalIgnoreCase))
                        {
                            result.Add(subDir);
                        }
                        SearchDirectoriesRecursive(subDir, pattern, currentDepth + 1, maxDepth, result);
                    }
                    catch { }
                }
            }
            catch { }
        }

        // 判断一个exe是否可能是真正的游戏主程序（排除卸载程序、工具等）
        private static bool IsLikelyGameExe(string filePath)
        {
            try
            {
                var fileName = Path.GetFileName(filePath).ToLowerInvariant();
                string[] excludeKeywords = new[]
                {
                    // 卸载程序（包括各种变体）
                    "unins000", "unins001", "unins002", "uninstall", "unins.exe", "unins",
                    "uninst", "uninstaller", "remove.exe", "remover",
                    // 安装/更新程序
                    "setup.exe", "install.exe", "update.exe", "updater", "installer",
                    // 启动器（但不排除游戏名中包含launcher的情况）
                    "launcher.exe", "launcher_", "_launcher",
                    // 崩溃报告/转储
                    "crashreport", "crash_report", "crashhandler", "crash_handler", "crash report",
                    "createdump", "crashdump", "dump.exe", "_dump",
                    // 引擎编辑器
                    "editor.exe", "unrealeditor", "ue4editor", "ue5editor",
                    // 服务器/专用服务器
                    "server.exe", "dedicated", "listen server",
                    // 工具类
                    "tool.exe", "tools.exe", "utility", "utilities", "benchmark",
                    "source1import", "source2import", "import.exe", "exporter",
                    "steamworksexample", "steamworks_example", "example.exe",
                    // Source 2引擎工具
                    "vrad3", "resourcecompiler", "resourcecopy", "resourceinfo",
                    "dmxconvert", "cs_mdl_import", "cs2_build", "csgocfg", "vconsole2",
                    "vpk.exe", "vtex.exe", "vmt.exe", "vbsp.exe", "vvis.exe",
                    "vrad.exe", "vmpi", "vfont", "import_map", "legacy",
                    // 运行库安装
                    "vcredist", "dxwebsetup", "dotnetfx", "xnafx", "commonredist",
                    "ndp48", "dotnet", "runtime",
                    // 反作弊（通常不是主程序）
                    "easyanticheat_setup", "battleye_setup", "anticheat_setup",
                    // 其他
                    "configtool", "configurationtool", "settingstool", "optionstool",
                    "modmanager", "mod manager", "modloader", "mod_loader",
                    "saveeditor", "save_editor", "savegame",
                    "readme", "license", "eula", "documentation",
                    "debug.exe", "test.exe", "preview.exe", "alpha.exe", "beta.exe",
                    "steam_api", "steamclient", "steamworks",
                    "report.exe", "feedback.exe", "support.exe", "help.exe",
                    "patch.exe", "patcher.exe", "repair.exe", "verify.exe",
                    "diagnostic", "check.exe", "compiler", "converter",
                    "importer", "viewer", "manager.exe",
                    "monitor.exe", "overlay.exe", "injector.exe", "loader.exe",
                    "plugin", "plugins", "translator", "autotranslator",
                    "ext.protocol", "executor.exe", "protocol.exe"
                };
                // PBZ（影之刃零）目录中夹带的 8-Zip 控制台工具，绝不是游戏主程序
                if (fileName == "8za_v2.exe" || fileName == "8za.exe")
                {
                    return false;
                }
                foreach (var keyword in excludeKeywords)
                {
                    if (fileName.Contains(keyword)) return false;
                }
                // 注意：不要排除以数字开头的exe！
                // 因为有些游戏的exe文件名以数字开头，比如007FirstLight.exe
                return true;
            }
            catch { return true; }
        }

        // 扫描Steam库：只识别真正已安装的游戏。
        // 参考 STARs BOX（Orbit）的做法：读取 steamapps\appmanifest_*.acf，
        // 只保留 StateFlags 含 4（Fully Installed）的条目，并跳过 Steam 公共组件。
        public static List<GameInfo> ScanSteamGames()
        {
            var games = new List<GameInfo>();
            var alwaysSkip = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "228980", // Steamworks Common Redistributables
                "480"     // Spacewar
            };
            try
            {
                // 获取所有Steam库路径（从 libraryfolders.vdf / config\libraryfolders.vdf 读取）
                var steamLibraryPaths = GetSteamLibraryPaths();

                foreach (var steamPath in steamLibraryPaths.Where(Directory.Exists))
                {
                    var steamAppsPath = Path.Combine(steamPath, "steamapps");
                    if (!Directory.Exists(steamAppsPath)) continue;

                    foreach (var manifestPath in Directory.GetFiles(steamAppsPath, "appmanifest_*.acf"))
                    {
                        try
                        {
                            string manifestText = File.ReadAllText(manifestPath);
                            string appId = Regex.Match(Path.GetFileName(manifestPath), @"appmanifest_(\d+)\.acf", RegexOptions.IgnoreCase).Groups[1].Value;
                            if (alwaysSkip.Contains(appId)) continue;

                            // StateFlags 的 bit 4 表示 Fully Installed；Steam 卸载后残留的 common 目录不会再被加入列表。
                            string stateFlagsText = GetVdfValue(manifestText, "StateFlags");
                            if (!int.TryParse(stateFlagsText, out int stateFlags) || (stateFlags & 4) != 4)
                            {
                                continue;
                            }

                            string installDirName = GetVdfValue(manifestText, "installdir");
                            if (string.IsNullOrWhiteSpace(installDirName)) continue;
                            string gameDir = Path.Combine(steamAppsPath, "common", installDirName);
                            if (!Directory.Exists(gameDir)) continue;

                            string manifestName = GetVdfValue(manifestText, "name");
                            string? overrideName = manifestName;
                            // 个别测试/工具清单的 name 是 appid_xxx 占位名，不要拿它覆盖真正的游戏名。
                            if (string.IsNullOrWhiteSpace(overrideName) ||
                                Regex.IsMatch(overrideName, @"^appid_\d+$", RegexOptions.IgnoreCase))
                            {
                                overrideName = null;
                            }
                            else if (Translator.IsEnglish && GameNameDatabase.HasChinese(overrideName))
                            {
                                overrideName = null;
                            }

                            var game = AnalyzeGameDirectory(gameDir, overrideName, looseExeCheck: true);
                            if (game != null) games.Add(game);
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return games;
        }

        private static string GetVdfValue(string text, string key)
        {
            try
            {
                var match = Regex.Match(text, "\"" + Regex.Escape(key) + "\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase);
                if (!match.Success) return "";
                return Regex.Unescape(match.Groups[1].Value);
            }
            catch { return ""; }
        }

        private static IEnumerable<string> ReadSteamLibraryPathsFromVdf(string vdfPath)
        {
            if (!File.Exists(vdfPath)) yield break;
            string[] lines;
            try { lines = File.ReadAllLines(vdfPath); }
            catch { yield break; }
            foreach (string line in lines)
            {
                var match = Regex.Match(line, "\"path\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase);
                if (!match.Success) continue;
                string path = "";
                try { path = Regex.Unescape(match.Groups[1].Value); } catch { path = match.Groups[1].Value; }
                if (!string.IsNullOrWhiteSpace(path)) yield return path;
            }
        }

        // 从Steam配置文件读取所有Steam库路径
        private static List<string> GetSteamLibraryPaths()
        {
            var paths = new List<string>();
            try
            {
                string? steamInstallPath = null;

                // 注册表优先：HKCU\Software\Valve\Steam 的 SteamPath 最贴近当前用户实际安装位置。
                try
                {
                    using var userKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                    var userPath = userKey?.GetValue("SteamPath") as string;
                    if (!string.IsNullOrWhiteSpace(userPath) && Directory.Exists(userPath))
                    {
                        steamInstallPath = userPath;
                    }
                }
                catch { }

                if (steamInstallPath == null)
                {
                    try
                    {
                        using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
                        if (key != null)
                        {
                            var installPath = key.GetValue("InstallPath") as string;
                            if (!string.IsNullOrEmpty(installPath) && Directory.Exists(installPath))
                            {
                                steamInstallPath = installPath;
                            }
                        }
                    }
                    catch { }
                }

                if (steamInstallPath == null)
                {
                    var possibleSteamPaths = new List<string>
                    {
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"),
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"),
                        @"C:\Program Files (x86)\Steam",
                        @"C:\Program Files\Steam",
                        @"C:\Steam",
                        @"D:\Steam",
                        @"E:\Steam",
                        @"F:\Steam",
                        @"G:\Steam"
                    };
                    foreach (var p in possibleSteamPaths.Where(Directory.Exists))
                    {
                        steamInstallPath = p;
                        break;
                    }
                }

                if (steamInstallPath == null) return paths;

                // Steam安装目录本身就是一个库
                paths.Add(steamInstallPath);

                // 旧版 libraryfolders.vdf 在 steamapps 下，新版还会写到 config 下。
                var vdfPaths = new[]
                {
                    Path.Combine(steamInstallPath, "steamapps", "libraryfolders.vdf"),
                    Path.Combine(steamInstallPath, "config", "libraryfolders.vdf")
                };
                foreach (var vdfPath in vdfPaths)
                {
                    foreach (var path in ReadSteamLibraryPathsFromVdf(vdfPath))
                    {
                        try
                        {
                            string normalized = Path.GetFullPath(path);
                            if (Directory.Exists(normalized) &&
                                !paths.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                            {
                                paths.Add(normalized);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return paths;
        }

        // 扫描Epic库
        public static List<GameInfo> ScanEpicGames()
        {
            var games = new List<GameInfo>();
            try
            {
                var epicManifests = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Epic", "EpicGamesLauncher", "Data", "Manifests");
                if (!Directory.Exists(epicManifests)) return games;

                foreach (var manifest in Directory.GetFiles(epicManifests, "*.item"))
                {
                    try
                    {
                        var json = File.ReadAllText(manifest);
                        var installLocation = GetJsonValue(json, "InstallLocation");
                        var displayName = GetJsonValue(json, "DisplayName");
                        if (!string.IsNullOrEmpty(installLocation) && Directory.Exists(installLocation))
                        {
                            // Epic 的 DisplayName 跟随客户端语言：英文界面下不能拿中文名当显示名
                            string? overrideName = displayName;
                            if (Translator.IsEnglish && GameNameDatabase.HasChinese(overrideName))
                            {
                                overrideName = null;
                            }
                            var game = AnalyzeGameDirectory(installLocation, overrideName, looseExeCheck: true);
                            if (game != null) games.Add(game);
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return games;
        }

        // 扫描GOG库
        public static List<GameInfo> ScanGOGGames()
        {
            var games = new List<GameInfo>();
            try
            {
                // GOG Galaxy的游戏数据库
                var gogDbPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "GOG.com", "Galaxy", "storage", "galaxy-2.0.db");

                // 如果没有GOG Galaxy数据库，尝试常见的GOG安装路径
                if (!File.Exists(gogDbPath))
                {
                    var gogPaths = new[]
                    {
                        @"C:\Program Files (x86)\GOG Galaxy\Games",
                        @"C:\Program Files\GOG Galaxy\Games",
                        @"D:\GOG Games",
                        @"E:\GOG Games",
                        @"F:\GOG Games"
                    };

                    foreach (var gogPath in gogPaths.Where(Directory.Exists))
                    {
                        foreach (var gameDir in Directory.GetDirectories(gogPath))
                        {
                            var game = AnalyzeGameDirectory(gameDir, looseExeCheck: true);
                            if (game != null) games.Add(game);
                        }
                    }
                    return games;
                }
            }
            catch { }
            return games;
        }

        // 扫描育碧库
        public static List<GameInfo> ScanUbisoftGames()
        {
            var games = new List<GameInfo>();
            try
            {
                // 育碧Connect的配置文件
                var ubisoftConfigPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Ubisoft Game Launcher", "settings.yml");

                // 常见的育碧游戏安装路径
                var ubisoftPaths = new[]
                {
                    @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games",
                    @"C:\Program Files\Ubisoft\Ubisoft Game Launcher\games",
                    @"D:\Ubisoft Games",
                    @"E:\Ubisoft Games",
                    @"F:\Ubisoft Games"
                };

                foreach (var ubiPath in ubisoftPaths.Where(Directory.Exists))
                {
                    foreach (var gameDir in Directory.GetDirectories(ubiPath))
                    {
                        var game = AnalyzeGameDirectory(gameDir, looseExeCheck: true);
                        if (game != null) games.Add(game);
                    }
                }
            }
            catch { }
            return games;
        }

        // 手动添加游戏（目录模式）
        // 手动添加游戏（目录模式）
        // 注意：手动添加目录时，用户已经明确选择了目录，所以跳过hasRealGameExe检查
        // 直接查找游戏真正的exe，避免因为网络驱动器访问问题导致识别失败
        public static GameInfo? AddGameByDirectory(string gamePath)
        {
            return AnalyzeGameDirectory(gamePath, skipExeCheck: true);
        }

        // 手动添加游戏（exe模式，支持DX9）
        public static GameInfo? AddGameByExe(string exePath, bool isDx9Manual = false)
        {
            if (!File.Exists(exePath)) return null;
            var exeDir = Path.GetDirectoryName(exePath)!;
            var gameRoot = FindGameRoot(exeDir);
            var gameName = Path.GetFileNameWithoutExtension(exePath);
            
            // 【游戏名称识别】从数据库中查找真正的游戏名称
            string? dbGameName = GameNameDatabase.GetGameName(exePath, Translator.IsEnglish);
            if (!string.IsNullOrEmpty(dbGameName)) {
                gameName = dbGameName;
            } else {
                // 数据库中没有，尝试从exe文件版本信息中获取产品名称
                string? productName = GameNameDatabase.GetProductNameFromExe(exePath);
                if (!string.IsNullOrEmpty(productName)) {
                    gameName = productName;
                }
            }
            if (Translator.IsEnglish) {
                gameName = GameNameDatabase.EnglishFallback(gameName, exePath, gameRoot);
            }
            
            // 检测渲染 API 与引擎。优先读 PE 导入表和 Source 目录结构，不再用位数猜。
            RendererInfo renderer = RendererDetector.Detect(exePath, gameRoot);
            bool supportsDX9 = isDx9Manual || renderer.IsDX9;
            bool supportsDX11 = isDx9Manual ? false : renderer.SupportsDX11;
            HashSet<string> addedPatchFiles = FilePatcher.GetAddedPatchFiles(gameRoot, exeDir);
            bool nativeFrameGen = !isDx9Manual && supportsDX11 && CheckNativeFrameGenSupport(gameRoot, exeDir, addedPatchFiles);
            bool nativeDlss = !isDx9Manual && supportsDX11 && CheckNativeDlssSupport(gameRoot, exeDir, addedPatchFiles);
            bool isCyberpunk2077 = gameName.Contains("Cyberpunk", StringComparison.OrdinalIgnoreCase)
                || gameName.Contains("赛博朋克", StringComparison.OrdinalIgnoreCase)
                || Path.GetFileName(exePath ?? "").Equals("Cyberpunk2077.exe", StringComparison.OrdinalIgnoreCase);
            if (isCyberpunk2077)
            {
                // 2077 自带 NVIDIA DLSS 帧生成（Update 2.5 起在 RTX 50 上原生支持多帧生成），
                // 不能因为旧补丁留下的 nvngx 文件或检测遗漏而被当成“只支持 DLSS”。
                nativeFrameGen = true;
                nativeDlss = true;
            }
            
            var game = new GameInfo
            {
                Name = gameName,
                GamePath = gameRoot,
                ExePath = exePath,
                IsDX9 = supportsDX9,
                SupportsDX11 = supportsDX11,
                RenderApi = isDx9Manual ? "DX9（手动指定）" : renderer.Api,
                IsSourceEngine = renderer.IsSourceEngine,
                IsREEngine = CheckREEngine(gameRoot),
                Is2077 = gameName.Contains("Cyberpunk", StringComparison.OrdinalIgnoreCase),
                IsYanYun = gameName.Contains("燕云", StringComparison.OrdinalIgnoreCase) || gameName.Contains("yysls", StringComparison.OrdinalIgnoreCase),
                SupportsFrameGen = nativeFrameGen,
                SupportsDlss = nativeDlss,
                NativeSupportChecked = true
            };
            
            // 燕云十六声特殊处理：已知支持多帧生成和DLSS5
            if (game.IsYanYun)
            {
                game.SupportsFrameGen = true;
                game.SupportsDlss = true;
                game.IsDX9 = false;
                game.SupportsDX11 = true;
            }

            // 影之刃零特殊处理：UE5游戏，原生支持DLSS 4.5和多帧生成，即使目录里没有独立dlssg文件也强制识别
            if (IsForcedNativeSupportGame(gameName, gameRoot, exeDir))
            {
                game.SupportsFrameGen = true;
                game.SupportsDlss = true;
                game.IsDX9 = false;
                game.SupportsDX11 = true;
            }

            // 自动检测游戏是否已开启补丁
            if (!game.SupportsDX11)
            {
                // 纯DX9游戏
                game.SupportsFrameGen = false;
                game.SupportsDlss = false;
                game.Dx9Dlss5Enabled = CheckDX9DLSS5Enabled(gameRoot, exeDir);
            }
            else
            {
                // 支持DX11/12的游戏
                game.FrameGenEnabled = CheckFrameGenEnabled(gameRoot, exeDir);
                game.Dlss5Enabled = CheckDLSS5Enabled(gameRoot, exeDir);
                // 同时也检测是否开启了DX9 DLSS5
                game.Dx9Dlss5Enabled = CheckDX9DLSS5Enabled(gameRoot, exeDir);
            }

            return game;
        }

        // 分析游戏目录
        // skipExeCheck: 是否跳过hasRealGameExe检查（手动添加目录时为true，避免网络驱动器访问问题）
        private static GameInfo? AnalyzeGameDirectory(string gamePath, string? overrideName = null, bool skipExeCheck = false, bool looseExeCheck = false)
        {
            var gameName = overrideName ?? Path.GetFileName(gamePath);

            // 排除明显不是游戏的目录（Steam共享组件等）
            string[] nonGameDirs = new[]
            {
                "Steamworks Shared", "steamworks shared",
                "Steam Controller Configs", "steam controller configs",
                "Common Redist", "common redist",
                "DirectX", "directx",
                "_CommonRedist", "_commonredist"
            };
            if (nonGameDirs.Any(d => gameName.Equals(d, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            // 排除已卸载游戏的残留目录：检查是否有真正的游戏主程序
            try
            {
                // 已卸载游戏的核心特征：游戏主程序exe不在了
                bool hasRealGameExe = false;
                
                // 如果是手动添加目录（skipExeCheck=true），直接跳过hasRealGameExe检查
                if (skipExeCheck)
                {
                    hasRealGameExe = true;
                }
                
                // 宽松模式（自动扫描时使用）：只要目录下有任何exe（不被排除关键词排除的），就认为是游戏目录
                // 这样可以避免因为exe在深层子目录或者文件名特殊而漏掉游戏
                if (looseExeCheck && !hasRealGameExe)
                {
                    try
                    {
                        // 递归搜索整个游戏目录（深度8层），只要找到任何一个可能的游戏exe就认为是游戏目录
                        var allExes = GetFilesWithDepthLimit(gamePath, "*.exe", 8);
                        foreach (var f in allExes)
                        {
                            try
                            {
                                // 宽松模式：只要不包含最明显的非游戏关键词就认为是游戏exe
                                // 只排除卸载程序、安装程序等最明显的非游戏程序
                                var fileName = Path.GetFileName(f).ToLowerInvariant();
                                string[] strictExclude = new[]
                                {
                                    "unins000", "unins001", "unins002", "uninstall", "unins.exe", "unins",
                                    "uninst", "uninstaller", "remove.exe", "remover",
                                    "setup.exe", "install.exe", "update.exe", "updater", "installer",
                                    "crashreport", "crash_report", "crashhandler", "crash_handler",
                                    "createdump", "crashdump", "dump.exe", "_dump",
                                    "editor.exe", "unrealeditor", "ue4editor", "ue5editor",
                                    "server.exe", "dedicated",
                                    "vcredist", "dxwebsetup", "dotnetfx", "commonredist",
                                    "easyanticheat_setup", "battleye_setup", "anticheat_setup",
                                    "steam_api", "steamclient", "steamworks",
                                    "diagnostic", "check.exe", "compiler", "converter"
                                };
                                bool isExcluded = false;
                                foreach (var keyword in strictExclude)
                                {
                                    if (fileName.Contains(keyword))
                                    {
                                        isExcluded = true;
                                        break;
                                    }
                                }
                                if (!isExcluded)
                                {
                                    hasRealGameExe = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
                
                // 注意：不再使用"只要Retail目录存在就认为有游戏exe"的特殊处理
                // 因为游戏卸载后Retail目录可能还残留着，导致误识别
                // 后面的binDirs检查已经包含了Retail目录，并且会真正检查exe文件
                
                // 检查根目录（加上try-catch，避免因为权限问题导致整个检查失败）
                if (!hasRealGameExe)
                {
                    try
                    {
                        foreach (var f in Directory.GetFiles(gamePath, "*.exe"))
                        {
                            try
                            {
                                if (IsLikelyGameExe(f))
                                {
                                    hasRealGameExe = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
                
                // 检查常见bin目录
                if (!hasRealGameExe)
                {
                    string[] binDirs = { "bin", "Binaries", "Bin64", "Bin32", "win64", "Win64", "x64", "game\\bin\\win64", "Retail", "retail" };
                    foreach (var binDir in binDirs)
                    {
                        var fullPath = Path.Combine(gamePath, binDir);
                        if (Directory.Exists(fullPath))
                        {
                            try
                            {
                                SearchOption searchOption = (binDir.Equals("Retail", StringComparison.OrdinalIgnoreCase) || binDir.Equals("retail", StringComparison.OrdinalIgnoreCase)) 
                                    ? SearchOption.AllDirectories 
                                    : SearchOption.TopDirectoryOnly;
                                
                                foreach (var f in Directory.GetFiles(fullPath, "*.exe", searchOption))
                                {
                                    try
                                    {
                                        if (IsLikelyGameExe(f))
                                        {
                                            hasRealGameExe = true;
                                            break;
                                        }
                                    }
                                    catch { }
                                }
                            }
                            catch { }
                            if (hasRealGameExe) break;
                        }
                    }
                }
                
                // 检查UE游戏的Binaries\Win64目录
                if (!hasRealGameExe)
                {
                    try
                    {
                        var binariesDirs = GetDirectoriesWithDepthLimit(gamePath, "Win64", 3)
                            .Where(d => 
                            {
                                var parentDir = Path.GetDirectoryName(d);
                                if (string.IsNullOrEmpty(parentDir)) return false;
                                var parentName = Path.GetFileName(parentDir);
                                return !string.IsNullOrEmpty(parentName) && 
                                       parentName.Equals("Binaries", StringComparison.OrdinalIgnoreCase);
                            });
                        
                        foreach (var dir in binariesDirs)
                        {
                            foreach (var f in Directory.GetFiles(dir, "*.exe"))
                            {
                                try
                                {
                                    if (IsLikelyGameExe(f))
                                    {
                                        hasRealGameExe = true;
                                        break;
                                    }
                                }
                                catch { }
                            }
                            if (hasRealGameExe) break;
                        }
                    }
                    catch { }
                }
                
                // 最后手段：递归搜索整个游戏目录（深度8层）
                if (!hasRealGameExe)
                {
                    try
                    {
                        var allExes = GetFilesWithDepthLimit(gamePath, "*.exe", 8);
                        foreach (var f in allExes)
                        {
                            try
                            {
                                if (IsLikelyGameExe(f))
                                {
                                    hasRealGameExe = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
                
                if (!hasRealGameExe)
                {
                    return null; // 没有真正的游戏主程序，可能是已卸载的残留目录
                }
            }
            catch { }

            // 尝试查找游戏exe目录
            var exeDir = FindGameExeDirectory(gamePath);
            
            // 如果找不到已知模式的目录，就直接用用户选择的目录
            if (exeDir == null)
            {
                exeDir = gamePath;
            }

            var exeFile = FindGameExe(exeDir);
            
            // 如果在当前目录找不到exe，尝试递归搜索
            if (exeFile == null)
            {
                try
                {
                    var allExes = GetFilesWithDepthLimit(gamePath, "*.exe", 4)
                        .Where(e => IsLikelyGameExe(e)) // 使用统一的排除逻辑
                        .OrderByDescending(e => 
                        {
                            try { return new FileInfo(e).Length; }
                            catch { return 0; }
                        })
                        .ToList();
                    
                    if (allExes.Count > 0)
                    {
                        // 优先选择包含Shipping或Game的exe
                        var bestExe = allExes.FirstOrDefault(e => 
                            Path.GetFileName(e).Contains("Shipping", StringComparison.OrdinalIgnoreCase) ||
                            Path.GetFileName(e).Contains("Game", StringComparison.OrdinalIgnoreCase));
                        
                        if (bestExe == null) bestExe = allExes[0];
                        
                        exeFile = bestExe;
                        exeDir = Path.GetDirectoryName(exeFile)!;
                    }
                }
                catch { }
            }
            
            // 如果找不到exe，不要直接返回null
            // 尝试用用户选择的目录作为exeDir，用游戏名称作为默认exe名称
            // 这样可以避免弹出"无法识别该游戏目录"的情况，就算识别错了也没太大问题
            // 用户可以后续用"手动添加exe"或"检测运行中游戏"来修正
            if (exeFile == null)
            {
                try
                {
                    // 尝试用游戏名称.exe作为默认exe
                    var defaultExe = Path.Combine(exeDir, gameName + ".exe");
                    if (File.Exists(defaultExe))
                    {
                        exeFile = defaultExe;
                    }
                    else
                    {
                        // 尝试在exeDir中找任意一个exe（不排除任何关键词，只要大于100KB）
                        var anyExe = Directory.GetFiles(exeDir, "*.exe")
                            .Where(e => {
                                try { return new FileInfo(e).Length > 100 * 1024; }
                                catch { return false; }
                            })
                            .OrderByDescending(e => {
                                try { return new FileInfo(e).Length; }
                                catch { return 0; }
                            })
                            .FirstOrDefault();
                        
                        if (anyExe != null)
                        {
                            exeFile = anyExe;
                        }
                        else
                        {
                            // 如果还是找不到，就用游戏名称.exe作为默认exe（即使文件不存在）
                            // 这样至少能添加到列表中，用户可以后续手动修改
                            exeFile = defaultExe;
                        }
                    }
                }
                catch
                {
                    // 如果出错，就用游戏名称.exe作为默认exe
                    exeFile = Path.Combine(exeDir, gameName + ".exe");
                }
            }

            var isREEngine = CheckREEngine(gamePath);
            var is2077 = gameName.Contains("Cyberpunk", StringComparison.OrdinalIgnoreCase);
            var isYanYun = gameName.Contains("燕云", StringComparison.OrdinalIgnoreCase) ||
                           gameName.Contains("yysls", StringComparison.OrdinalIgnoreCase) ||
                           Directory.Exists(Path.Combine(gamePath, "yysls_medium"));
            var is007FirstLight = gameName.Contains("007", StringComparison.OrdinalIgnoreCase) &&
                                   (gameName.Contains("First Light", StringComparison.OrdinalIgnoreCase) ||
                                    gameName.Contains("初露锋芒", StringComparison.OrdinalIgnoreCase));

            // 燕云十六声特殊处理
            if (isYanYun)
            {
                var yanYunExeDir = Path.Combine(gamePath, "yysls_medium", "Engine", "Binaries", "Win64r");
                if (Directory.Exists(yanYunExeDir))
                {
                    exeDir = yanYunExeDir;
                    exeFile = FindGameExe(exeDir) ?? exeFile;
                }
            }

            // 2077特殊处理
            if (is2077)
            {
                var cp2077ExeDir = Path.Combine(gamePath, "bin", "x64");
                if (Directory.Exists(cp2077ExeDir))
                {
                    exeDir = cp2077ExeDir;
                    exeFile = FindGameExe(exeDir) ?? exeFile;
                }
            }

            // 巫师3重制版特殊处理：DX12 主程序在 bin\x64_dx12，不能误选 bin\x64 下的 DX11 版。
            string? witcherDx12Exe = FindWitcher3Dx12Exe(gamePath, exeFile);
            if (!string.IsNullOrEmpty(witcherDx12Exe))
            {
                exeDir = Path.GetDirectoryName(witcherDx12Exe) ?? exeDir;
                exeFile = witcherDx12Exe;
            }

            // 007 First Light特殊处理（exe在Retail目录下）
            if (is007FirstLight)
            {
                var firstLightExeDir = Path.Combine(gamePath, "Retail");
                if (Directory.Exists(firstLightExeDir))
                {
                    exeDir = firstLightExeDir;
                    exeFile = FindGameExe(exeDir) ?? exeFile;
                }
            }

            // 检测渲染 API 与引擎。优先读 PE 导入表和 Source 目录结构，不再用位数猜。
            RendererInfo renderer = RendererDetector.Detect(exeFile ?? Path.Combine(exeDir, gameName + ".exe"), gamePath);
            bool supportsDX9 = renderer.IsDX9;
            bool supportsDX11 = renderer.SupportsDX11;
            HashSet<string> addedPatchFiles = FilePatcher.GetAddedPatchFiles(gamePath, exeDir);
            bool supportsFrameGen = supportsDX11 && CheckNativeFrameGenSupport(gamePath, exeDir, addedPatchFiles);
            bool supportsDlss = supportsDX11 && CheckNativeDlssSupport(gamePath, exeDir, addedPatchFiles);
            if (is2077)
            {
                // 2077 原生带 NVIDIA DLSS 帧生成（RTX 50 上还有原生多帧生成），始终按原生帧生成游戏处理，
                // 走仅部署 MFGUnlocker 代理 DLL 的路径，不部署 RTXMFG-Streamline 场景流包。
                supportsFrameGen = true;
                supportsDlss = true;
            }
            
            // 燕云十六声特殊处理：已知支持多帧生成和DLSS5
            if (isYanYun)
            {
                supportsFrameGen = true;
                supportsDlss = true;
                supportsDX9 = false;
                supportsDX11 = true;
                renderer.Api = "DX11 / DX12";
            }

            
            // 【游戏名称识别】根据找到的真正exe路径，从数据库中查找真正的游戏名称
            if (!string.IsNullOrEmpty(exeFile) && File.Exists(exeFile)) {
                string? dbGameName2 = GameNameDatabase.GetGameName(exeFile, Translator.IsEnglish);
                if (!string.IsNullOrEmpty(dbGameName2)) {
                    gameName = dbGameName2;
                } else {
                    // 数据库中没有，尝试从exe文件版本信息中获取产品名称
                    string? productName2 = GameNameDatabase.GetProductNameFromExe(exeFile);
                    if (!string.IsNullOrEmpty(productName2)) {
                        gameName = productName2;
                    }
                }
            }
            if (Translator.IsEnglish) {
                gameName = GameNameDatabase.EnglishFallback(gameName, exeFile, gamePath);
            }
            var game = new GameInfo
            {
                Name = gameName,
                GamePath = gamePath,
                ExePath = exeFile,
                IsREEngine = isREEngine,
                IsDX9 = supportsDX9,  // 是否支持DX9
                SupportsDX11 = supportsDX11,  // 是否支持DX11/12
                RenderApi = renderer.Api,
                IsSourceEngine = renderer.IsSourceEngine,
                Is2077 = is2077,
                IsYanYun = isYanYun,
                SupportsFrameGen = supportsFrameGen,
                SupportsDlss = supportsDlss,
                NativeSupportChecked = true
            };

            // 影之刃零特殊处理：UE5游戏，原生支持DLSS 4.5和多帧生成，即使目录里没有独立dlssg文件也强制识别
            if (IsForcedNativeSupportGame(gameName, gamePath, exeDir))
            {
                game.SupportsFrameGen = true;
                game.SupportsDlss = true;
                game.IsDX9 = false;
                game.SupportsDX11 = true;
            }

            // 自动检测游戏是否已开启补丁
            if (!game.SupportsDX11)
            {
                // 纯DX9游戏
                game.SupportsFrameGen = false;
                game.SupportsDlss = false;
                game.Dx9Dlss5Enabled = CheckDX9DLSS5Enabled(gamePath, exeDir);
            }
            else
            {
                // 支持DX11/12的游戏
                game.FrameGenEnabled = CheckFrameGenEnabled(gamePath, exeDir);
                game.Dlss5Enabled = CheckDLSS5Enabled(gamePath, exeDir);
                // 同时也检测是否开启了DX9 DLSS5
                game.Dx9Dlss5Enabled = CheckDX9DLSS5Enabled(gamePath, exeDir);
            }

            return game;
        }

        /// <summary>
        /// 查找《巫师3：狂猎》重制版（DX12）主程序：&lt;游戏根&gt;\bin\x64_dx12\witcher3.exe。
        /// 经典 DX11 版没有 x64_dx12 目录，返回 null。
        /// </summary>
        public static string? FindWitcher3Dx12Exe(string? gamePath, string? currentExePath = null)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(currentExePath))
                {
                    string currentDir = Path.GetDirectoryName(currentExePath) ?? "";
                    if (Path.GetFileName(currentDir).Equals("x64_dx12", StringComparison.OrdinalIgnoreCase)
                        && Path.GetFileName(currentExePath).Equals("witcher3.exe", StringComparison.OrdinalIgnoreCase)
                        && File.Exists(currentExePath))
                    {
                        return currentExePath;
                    }
                }

                if (string.IsNullOrWhiteSpace(gamePath))
                {
                    return null;
                }

                string trimmed = gamePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                // 用户手动选择的就是 bin\x64_dx12\witcher3.exe 所在目录
                if (Path.GetFileName(trimmed).Equals("x64_dx12", StringComparison.OrdinalIgnoreCase))
                {
                    string direct = Path.Combine(trimmed, "witcher3.exe");
                    if (File.Exists(direct)) return direct;
                }

                // 标准游戏根目录
                string fromRoot = Path.Combine(trimmed, "bin", "x64_dx12", "witcher3.exe");
                if (File.Exists(fromRoot)) return fromRoot;

                // GamePath 记录成 bin\x64 或 bin 时，向上回溯到游戏根目录
                DirectoryInfo? dirInfo = new DirectoryInfo(trimmed);
                if (dirInfo.Name.Equals("bin", StringComparison.OrdinalIgnoreCase))
                {
                    dirInfo = dirInfo.Parent;
                }
                else if (dirInfo.Name.Equals("x64", StringComparison.OrdinalIgnoreCase)
                         || dirInfo.Name.Equals("x64_dx12", StringComparison.OrdinalIgnoreCase))
                {
                    dirInfo = dirInfo.Parent?.Parent;
                }
                if (dirInfo != null)
                {
                    string fromParent = Path.Combine(dirInfo.FullName, "bin", "x64_dx12", "witcher3.exe");
                    if (File.Exists(fromParent)) return fromParent;
                }
            }
            catch
            {
            }
            return null;
        }

        // 查找游戏真正运行exe目录
        private static string? FindGameExeDirectory(string gamePath)
        {
            if (!Directory.Exists(gamePath)) return null;

            // ========== 特殊游戏优先处理 ==========
            // 异环特殊处理
            var htDir = Path.Combine(gamePath, "Client", "WindowsNoEditor", "HT", "Binaries", "Win64");
            if (Directory.Exists(htDir) && FindGameExe(htDir) != null) return htDir;

            // 燕云十六声特殊处理
            var yanYunDir = Path.Combine(gamePath, "yysls_medium", "Engine", "Binaries", "Win64r");
            if (Directory.Exists(yanYunDir) && FindGameExe(yanYunDir) != null) return yanYunDir;

            // 赛博朋克2077
            var cp2077Dir = Path.Combine(gamePath, "bin", "x64");
            if (Directory.Exists(cp2077Dir) && FindGameExe(cp2077Dir) != null) return cp2077Dir;

            // 影之刃零 / PBZ：真正的游戏主程序在 platform\steam\PBZ.exe，
            // 不能使用 ProjectPBZ\Binaries\Win64 下的 8za_v2.exe（那是 8-Zip 控制台工具）
            var pbzSteamDir = Path.Combine(gamePath, "platform", "steam");
            if (Directory.Exists(pbzSteamDir) && File.Exists(Path.Combine(pbzSteamDir, "PBZ.exe")))
            {
                return pbzSteamDir;
            }

            // ========== RE引擎：根目录 ==========
            if (CheckREEngine(gamePath))
            {
                if (FindGameExe(gamePath) != null) return gamePath;
            }

            // ========== Unity引擎：根目录（检测UnityPlayer.dll） ==========
            if (File.Exists(Path.Combine(gamePath, "UnityPlayer.dll")))
            {
                if (FindGameExe(gamePath) != null) return gamePath;
            }

            // ========== Source引擎：根目录（检测hl2.exe和steam.inf） ==========
            // Source引擎游戏：CSGO、TF2、DOTA2、L4D2等
            // 根目录有hl2.exe（引擎引导）和游戏名exe（如csgo.exe）
            if (File.Exists(Path.Combine(gamePath, "hl2.exe")) || 
                File.Exists(Path.Combine(gamePath, "steam.inf")))
            {
                // Source引擎游戏真正的exe通常是游戏名.exe（如csgo.exe），不是hl2.exe
                var sourceExes = Directory.GetFiles(gamePath, "*.exe")
                    .Where(e => 
                    {
                        var name = Path.GetFileName(e).ToLowerInvariant();
                        // 排除hl2.exe（引擎引导）和其他非游戏exe
                        return name != "hl2.exe" && !name.Contains("unins") && 
                               !name.Contains("setup") && !name.Contains("install") &&
                               !name.Contains("crash") && !name.Contains("tool") &&
                               !name.Contains("editor") && !name.Contains("server");
                    })
                    .ToList();
                if (sourceExes.Count > 0)
                {
                    // 优先选择体积最大的（游戏主程序）
                    var bestSource = sourceExes.OrderByDescending(e =>
                    {
                        try { return new FileInfo(e).Length; }
                        catch { return 0; }
                    }).First();
                    return gamePath;
                }
                // 如果只有hl2.exe，也返回根目录
                if (FindGameExe(gamePath) != null) return gamePath;
            }

            // ========== Source 2引擎：game\bin\win64（CS2、DOTA2等） ==========
            // Source 2引擎游戏真正的exe在 game\bin\win64\ 目录下
            var source2BinDir = Path.Combine(gamePath, "game", "bin", "win64");
            if (Directory.Exists(source2BinDir))
            {
                // Source 2引擎游戏真正的exe通常是游戏名.exe（如cs2.exe、dota2.exe）
                var source2Exes = Directory.GetFiles(source2BinDir, "*.exe")
                    .Where(e => 
                    {
                        var name = Path.GetFileName(e).ToLowerInvariant();
                        // 排除工具exe
                        string[] source2Tools = new[]
                        {
                            "vrad3", "resourcecompiler", "resourcecopy", "resourceinfo",
                            "dmxconvert", "cs_mdl_import", "cs2_build", "csgocfg", "vconsole2",
                            "vpk", "vtex", "vmt", "vbsp", "vvis", "vrad", "vmpi", "vfont",
                            "source1import", "import", "legacy", "dotnet", "createdump"
                        };
                        foreach (var tool in source2Tools)
                        {
                            if (name.Contains(tool)) return false;
                        }
                        return true;
                    })
                    .ToList();
                if (source2Exes.Count > 0)
                {
                    return source2BinDir;
                }
            }

            // ========== 标准UE游戏：Binaries\Win64（排除Engine目录） ==========
            // 注意：必须精确匹配 Binaries\Win64，不能匹配 bin\win64（Source引擎等其他引擎的目录）
            try
            {
                var binariesDirs = GetDirectoriesWithDepthLimit(gamePath, "Win64", 3)
                    .Where(d => 
                    {
                        // 必须包含 Binaries\Win64（精确匹配，区分大小写不敏感但路径结构要对）
                        var parentDir = Path.GetDirectoryName(d);
                        if (string.IsNullOrEmpty(parentDir)) return false;
                        var parentName = Path.GetFileName(parentDir);
                        if (string.IsNullOrEmpty(parentName) || !parentName.Equals("Binaries", StringComparison.OrdinalIgnoreCase))
                            return false;
                        // 排除Engine目录下的
                        if (d.Contains($"{Path.DirectorySeparatorChar}Engine{Path.DirectorySeparatorChar}Binaries", StringComparison.OrdinalIgnoreCase))
                            return false;
                        // 排除game\bin\win64这种Source引擎结构
                        if (d.Contains($"{Path.DirectorySeparatorChar}game{Path.DirectorySeparatorChar}bin", StringComparison.OrdinalIgnoreCase))
                            return false;
                        return FindGameExe(d) != null;
                    })
                    .ToList();

                if (binariesDirs.Count > 0)
                {
                    // 优先选择路径最短的（通常是游戏主目录，不是DLC或其他子目录）
                    return binariesDirs.OrderBy(d => d.Length).First();
                }
            }
            catch { }

            // ========== 根目录有exe（很多老游戏、独立游戏） ==========
            if (FindGameExe(gamePath) != null) return gamePath;

            // ========== 巫师3重制版：优先 DX12 主程序（bin\x64_dx12） ==========
            var witcher3Dx12Dir = Path.Combine(gamePath, "bin", "x64_dx12");
            if (Directory.Exists(witcher3Dx12Dir) && FindGameExe(witcher3Dx12Dir) != null) return witcher3Dx12Dir;

            // ========== bin目录（DX9游戏、一些老游戏） ==========
            var binDir = Path.Combine(gamePath, "bin");
            if (Directory.Exists(binDir))
            {
                var bin64 = Path.Combine(binDir, "x64");
                var bin32 = Path.Combine(binDir, "x86");
                var binBin64 = Path.Combine(binDir, "Bin64");
                var binBin32 = Path.Combine(binDir, "Bin32");
                
                if (Directory.Exists(bin64) && FindGameExe(bin64) != null) return bin64;
                if (Directory.Exists(binBin64) && FindGameExe(binBin64) != null) return binBin64;
                if (Directory.Exists(bin32) && FindGameExe(bin32) != null) return bin32;
                if (Directory.Exists(binBin32) && FindGameExe(binBin32) != null) return binBin32;
                if (FindGameExe(binDir) != null) return binDir;
            }

            // ========== 其他常见目录结构 ==========
            string[] commonSubDirs = { "Binaries", "Win64", "Win32", "x64", "x86", "game", "Game", "Retail", "retail" };
            foreach (var subDir in commonSubDirs)
            {
                var dir = Path.Combine(gamePath, subDir);
                if (Directory.Exists(dir) && FindGameExe(dir) != null) return dir;
            }

            // ========== 兜底：递归搜索整个目录，使用改进后的FindGameExe逻辑 ==========
            try
            {
                var allExes = GetFilesWithDepthLimit(gamePath, "*.exe", 4)
                    .Where(e => IsLikelyGameExe(e)) // 使用统一的排除逻辑
                    .ToList();

                if (allExes.Count > 0)
                {
                    // 使用FindGameExe的优先级逻辑来选择最佳exe
                    // 1. Win64-Shipping
                    var best = allExes.FirstOrDefault(e => 
                        Path.GetFileName(e).Contains("Win64-Shipping", StringComparison.OrdinalIgnoreCase));
                    // 2. Shipping
                    if (best == null) best = allExes.FirstOrDefault(e => 
                        Path.GetFileName(e).Contains("Shipping", StringComparison.OrdinalIgnoreCase));
                    // 3. Game
                    if (best == null) best = allExes.FirstOrDefault(e => 
                        Path.GetFileName(e).Contains("Game", StringComparison.OrdinalIgnoreCase));
                    // 4. 大于1MB的最大exe
                    if (best == null)
                    {
                        var largeExes = allExes.Where(e =>
                        {
                            try { return new FileInfo(e).Length > 1024 * 1024; }
                            catch { return false; }
                        }).ToList();
                        if (largeExes.Count > 0)
                        {
                            best = largeExes.OrderByDescending(e =>
                            {
                                try { return new FileInfo(e).Length; }
                                catch { return 0; }
                            }).First();
                        }
                    }
                    // 5. 任意exe
                    if (best == null) best = allExes[0];

                    var exeDir = Path.GetDirectoryName(best);
                    if (exeDir != null) return exeDir;
                }
            }
            catch { }

            return null;
        }

        // 查找游戏真正运行exe
        private static string? FindGameExe(string dir)
        {
            if (!Directory.Exists(dir)) return null;

            // 使用统一的IsLikelyGameExe函数来排除非游戏主程序
            var exes = Directory.GetFiles(dir, "*.exe")
                .Where(e => IsLikelyGameExe(e))
                .ToList();

            if (exes.Count == 0) return null;

            // 如果只有一个exe，直接返回
            if (exes.Count == 1) return exes[0];

            // ========== 优先级1：UE游戏标准命名 ==========
            // 最精确：Win64-Shipping（UE4/UE5游戏真正的运行程序）
            var win64Shipping = exes.FirstOrDefault(e =>
                Path.GetFileName(e).Contains("Win64-Shipping", StringComparison.OrdinalIgnoreCase));
            if (win64Shipping != null) return win64Shipping;

            // 次精确：Shipping（可能是Win32-Shipping或其他平台）
            var shipping = exes.FirstOrDefault(e =>
                Path.GetFileName(e).Contains("Shipping", StringComparison.OrdinalIgnoreCase));
            if (shipping != null) return shipping;

            // ========== 优先级2：Unity引擎检测 ==========
            // Unity游戏：exe旁边有UnityPlayer.dll和同名_Data目录
            var hasUnityPlayer = File.Exists(Path.Combine(dir, "UnityPlayer.dll"));
            if (hasUnityPlayer)
            {
                // 查找与_Data目录同名的exe
                var dataDirs = Directory.GetDirectories(dir, "*_Data");
                foreach (var dataDir in dataDirs)
                {
                    var dataName = Path.GetFileNameWithoutExtension(dataDir).Replace("_Data", "");
                    var unityExe = exes.FirstOrDefault(e =>
                        Path.GetFileNameWithoutExtension(e).Equals(dataName, StringComparison.OrdinalIgnoreCase));
                    if (unityExe != null) return unityExe;
                }
                // 如果没找到完全匹配，选择包含目录名的exe
                var dirName = Path.GetFileName(dir).ToLowerInvariant();
                var unityMatch = exes.FirstOrDefault(e =>
                    Path.GetFileNameWithoutExtension(e).ToLowerInvariant().Contains(dirName));
                if (unityMatch != null) return unityMatch;
            }

            // ========== 优先级3：包含Game关键词 ==========
            var game = exes.FirstOrDefault(e =>
                Path.GetFileName(e).Contains("Game", StringComparison.OrdinalIgnoreCase));
            if (game != null) return game;

            // ========== 优先级4：名称匹配游戏目录名 ==========
            var currentDirName = Path.GetFileName(dir).ToLowerInvariant();
            var parentDirName = Directory.GetParent(dir)?.Name.ToLowerInvariant() ?? "";
            var grandParentDirName = Directory.GetParent(dir)?.Parent?.Name.ToLowerInvariant() ?? "";
            
            var nameMatch = exes.FirstOrDefault(e =>
            {
                var fileName = Path.GetFileNameWithoutExtension(e).ToLowerInvariant();
                // 精确匹配优先
                if (fileName == currentDirName || fileName == parentDirName || fileName == grandParentDirName)
                    return true;
                // 包含匹配
                return fileName.Contains(currentDirName) || fileName.Contains(parentDirName);
            });
            if (nameMatch != null) return nameMatch;

            // ========== 优先级5：排除bootstrap/启动器后选最大的 ==========
            // UE游戏根目录通常有一个小的bootstrap exe（几十KB），真正的游戏exe在Binaries\Win64
            // 如果当前目录是根目录且有Binaries\Win64子目录，优先选择子目录中的exe
            var binariesWin64 = Path.Combine(dir, "Binaries", "Win64");
            if (Directory.Exists(binariesWin64))
            {
                var subExe = FindGameExe(binariesWin64);
                if (subExe != null) return subExe;
            }

            // 过滤掉明显过小的exe（小于1MB的通常是启动器/引导程序）
            var largeEnough = exes.Where(e =>
            {
                try { return new FileInfo(e).Length > 1024 * 1024; } // > 1MB
                catch { return false; }
            }).ToList();

            if (largeEnough.Count > 0)
            {
                // 选择体积最大的
                return largeEnough.OrderByDescending(e =>
                {
                    try { return new FileInfo(e).Length; }
                    catch { return 0; }
                }).First();
            }

            // 最后兜底：返回第一个
            return exes.FirstOrDefault();
        }

        // 检测是否RE引擎
        public static bool CheckREEngine(string gamePath)
        {
            return DirectoryContainsFile(gamePath, "re_chunk_000.pak");
        }

        // 检测游戏的DX支持情况（兼容旧调用；新代码优先用 RendererDetector）
        public static (bool supportsDX9, bool supportsDX11) CheckDXSupport(string exeDir, string gamePath)
        {
            string? exeFile = FindGameExe(exeDir);
            if (exeFile == null || !File.Exists(exeFile))
            {
                // 没有可执行文件时不要凭空判 DX9；交给调用方按未知处理。
                return (false, true);
            }

            RendererInfo info = RendererDetector.Detect(exeFile, gamePath);
            return (info.IsDX9, info.SupportsDX11);
        }
        
        // 检测是否DX9游戏（保留兼容）
        public static bool CheckIsDX9(string exeDir)
        {
            string? exeFile = FindGameExe(exeDir);
            if (exeFile == null || !File.Exists(exeFile)) return false;
            RendererInfo info = RendererDetector.Detect(exeFile, exeDir);
            // 只支持DX9，不支持DX11，才认为是纯DX9游戏
            return info.IsDX9 && !info.SupportsDX11;
        }
        
        // 检测exe是否是32位
        private static bool Is32BitExe(string exePath)
        {
            try
            {
                using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read);
                using var reader = new BinaryReader(fs);
                
                // 读取PE签名位置
                fs.Position = 0x3C;
                int peOffset = reader.ReadInt32();
                
                // 移动到PE签名
                fs.Position = peOffset;
                uint peSignature = reader.ReadUInt32();
                if (peSignature != 0x00004550) return false; // "PE\0\0"
                
                // 读取Machine字段
                ushort machine = reader.ReadUInt16();
                
                // 0x14c = i386 (32位), 0x8664 = x64 (64位)
                return machine == 0x14c;
            }
            catch
            {
                return false;
            }
        }

        // 检测游戏是否已开启多帧生成（通过检测特征文件）
        // 检查备份目录是否真的属于当前游戏（通过game_path.txt比对路径）
        private static bool CheckBackupBelongsToGame(string backupDir, string gamePath)
        {
            try
            {
                var pathFile = Path.Combine(backupDir, "game_path.txt");
                if (File.Exists(pathFile))
                {
                    var savedPath = File.ReadAllText(pathFile).Trim();
                    // 路径一致才判定（忽略末尾的斜杠差异）
                    return string.Equals(
                        savedPath.TrimEnd('\\', '/'), 
                        gamePath.TrimEnd('\\', '/'), 
                        StringComparison.OrdinalIgnoreCase);
                }
                // 旧版本备份没有game_path.txt，为了避免同名游戏误判，不判定
                // 用户重新开启一次补丁后会生成新的带路径标记的备份
                return false;
            }
            catch { return false; }
        }

        // 影之刃零 / PBZ 等已确认原生支持 DLSS + 多帧生成，但目录里不一定有独立 dlssg 文件
        private static bool IsForcedNativeSupportGame(string gameName, string gamePath, string exeDir)
        {
            gameName ??= "";
            gamePath ??= "";
            exeDir ??= "";
            return gameName.Contains("影之刃零", StringComparison.OrdinalIgnoreCase)
                || gameName.Contains("Phantom Blade Zero", StringComparison.OrdinalIgnoreCase)
                || gameName.Contains("PBZ", StringComparison.OrdinalIgnoreCase)
                || gamePath.Contains("PBZ", StringComparison.OrdinalIgnoreCase)
                || exeDir.Contains("PBZ", StringComparison.OrdinalIgnoreCase)
                || gameName.Contains("燕云", StringComparison.OrdinalIgnoreCase)
                || gameName.Contains("yysls", StringComparison.OrdinalIgnoreCase)
                || gamePath.Contains("yysls", StringComparison.OrdinalIgnoreCase)
                || exeDir.Contains("yysls", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 重新检测游戏的原生 DLSS / 多帧生成支持（排除本工具自己安装进去的补丁 DLL）。
        /// 用于旧存档迁移，也可在游戏目录变化后主动刷新。
        /// </summary>
        public static void RefreshNativeSupport(GameInfo game)
        {
            if (game == null) return;
            try
            {
                string gamePath = game.GamePath ?? "";
                string exeDir = !string.IsNullOrEmpty(game.ExePath) ? (Path.GetDirectoryName(game.ExePath) ?? "") : "";
                bool isCyberpunk2077 = game.Is2077
                    || game.Name.Contains("Cyberpunk", StringComparison.OrdinalIgnoreCase)
                    || game.Name.Contains("赛博朋克", StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileName(game.ExePath ?? "").Equals("Cyberpunk2077.exe", StringComparison.OrdinalIgnoreCase);
                bool forced = game.IsYanYun || isCyberpunk2077 || IsForcedNativeSupportGame(game.Name, gamePath, exeDir);
                bool hasPath = (!string.IsNullOrEmpty(gamePath) && Directory.Exists(gamePath))
                    || (!string.IsNullOrEmpty(exeDir) && Directory.Exists(exeDir));
                if (hasPath)
                {
                    string gameRoot = (!string.IsNullOrEmpty(gamePath) && Directory.Exists(gamePath)) ? gamePath : exeDir;
                    HashSet<string> addedFiles = FilePatcher.GetAddedPatchFiles(gameRoot, exeDir);
                    bool nativeFrame = CheckNativeFrameGenSupport(gameRoot, exeDir, addedFiles);
                    bool nativeDlss = CheckNativeDlssSupport(gameRoot, exeDir, addedFiles);
                    if (forced)
                    {
                        nativeFrame = true;
                        nativeDlss = true;
                    }
                    if (!game.SupportsDX11 && !forced)
                    {
                        nativeFrame = false;
                        nativeDlss = false;
                    }
                    game.SupportsFrameGen = nativeFrame;
                    game.SupportsDlss = nativeDlss;
                }
                else if (forced)
                {
                    game.SupportsFrameGen = true;
                    game.SupportsDlss = true;
                }
            }
            catch { }
            finally
            {
                game.NativeSupportChecked = true;
            }
        }

        // 检测游戏是否原生支持多帧生成（游戏目录中是否有 nvngx_dlssg.dll 文件）
        public static bool CheckNativeFrameGenSupport(string gamePath, string exeDir, HashSet<string>? addedFiles = null)
        {
            try
            {
                const string targetFile = "nvngx_dlssg.dll";
                string[] streamlineFrameGenFiles = new[] { targetFile, "sl.dlss_g.dll" };
                
                // 1. 先检查exe目录下是否有 nvngx_dlssg.dll 或 Streamline 的 sl.dlss_g.dll（网络版/Streamline 游戏）
                if (!string.IsNullOrEmpty(exeDir) && Directory.Exists(exeDir))
                {
                    foreach (string candidate in streamlineFrameGenFiles)
                    {
                        if (HasNativeFileAtDepth(exeDir, candidate, addedFiles, 1, 3))
                        {
                            return true;
                        }
                    }
                }
                
                // 2. 在游戏最根目录下搜索，深度15层
                string rootDir = ResolveNativeSearchRoot(gamePath, exeDir);
                if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
                {
                    return false;
                }
                foreach (string candidate in streamlineFrameGenFiles)
                {
                    if (HasNativeFileAtDepth(rootDir, candidate, addedFiles, 1, 15))
                    {
                        return true;
                    }
                }
                return false;
            }
            catch { return false; }
        }

        // 检测游戏是否原生支持 DLSS（存在原生 nvngx_dlss.dll / sl.dlss.dll，或原生支持帧生成）
        public static bool CheckNativeDlssSupport(string gamePath, string exeDir, HashSet<string>? addedFiles = null)
        {
            try
            {
                if (CheckNativeFrameGenSupport(gamePath, exeDir, addedFiles))
                {
                    return true;
                }
                string[] candidates = new[] { "nvngx_dlss.dll", "sl.dlss.dll" };
                if (!string.IsNullOrEmpty(exeDir) && Directory.Exists(exeDir))
                {
                    foreach (string name in candidates)
                    {
                        if (HasNativeFileAtDepth(exeDir, name, addedFiles, 1, 1))
                        {
                            return true;
                        }
                    }
                }
                string rootDir = ResolveNativeSearchRoot(gamePath, exeDir);
                if (string.IsNullOrEmpty(rootDir) || !Directory.Exists(rootDir))
                {
                    return false;
                }
                foreach (string name in candidates)
                {
                    if (HasNativeFileAtDepth(rootDir, name, addedFiles, 1, 15))
                    {
                        return true;
                    }
                }
                return false;
            }
            catch { return false; }
        }

        private static string ResolveNativeSearchRoot(string gamePath, string exeDir)
        {
            // 优先使用gamePath（用户手动指定的游戏根目录）
            if (!string.IsNullOrEmpty(gamePath) && Directory.Exists(gamePath))
            {
                return gamePath;
            }
            if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir))
            {
                return exeDir ?? "";
            }
            // 从exe目录往上找，精准判断游戏最根目录
            string checkDir = exeDir;
            string bestRoot = exeDir;
            for (int i = 0; i < 8; i++) // 最多往上找8层
            {
                var parent = Directory.GetParent(checkDir);
                if (parent == null || parent.FullName == checkDir) break;
                // 检查是否是盘符根目录，如果是就停止（不能回到盘符）
                if (parent.FullName.Length <= 3) break;
                checkDir = parent.FullName;
                // 判断是否是游戏最根目录：包含Engine目录（UE引擎游戏）
                if (Directory.Exists(Path.Combine(checkDir, "Engine")))
                {
                    bestRoot = checkDir;
                    break;
                }
                // 或者包含多个游戏特征目录（Content、Data、Binaries等）
                int featureCount = 0;
                string[] gameFeatures = { "Content", "content", "Data", "data", "Binaries", "binaries", "Retail", "retail", "Game", "game" };
                foreach (var feature in gameFeatures)
                {
                    if (Directory.Exists(Path.Combine(checkDir, feature))) featureCount++;
                }
                if (featureCount >= 2)
                {
                    bestRoot = checkDir;
                    break;
                }
                // 或者有大于5MB的exe（游戏启动器通常在根目录）
                try
                {
                    foreach (var f in Directory.GetFiles(checkDir, "*.exe", SearchOption.TopDirectoryOnly))
                    {
                        if (new FileInfo(f).Length > 5 * 1024 * 1024)
                        {
                            bestRoot = checkDir;
                            break;
                        }
                    }
                }
                catch { }
            }
            return bestRoot;
        }

        private static bool IsAddedPatchFile(string path, HashSet<string>? addedFiles)
        {
            if (addedFiles == null || addedFiles.Count == 0)
            {
                return false;
            }
            try
            {
                return addedFiles.Contains(Path.GetFullPath(path));
            }
            catch
            {
                return addedFiles.Contains(path);
            }
        }

        // 深度受限查找原生 DLL，找到第一个未被本工具 backup 记录为“新增”的文件就立即返回
        private static bool HasNativeFileAtDepth(string dir, string fileName, HashSet<string>? addedFiles, int currentDepth, int maxDepth)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return false;
            }
            try
            {
                foreach (string f in Directory.EnumerateFiles(dir, fileName, SearchOption.TopDirectoryOnly))
                {
                    if (!IsAddedPatchFile(f, addedFiles))
                    {
                        return true;
                    }
                }
            }
            catch { }
            if (currentDepth >= maxDepth)
            {
                return false;
            }
            try
            {
                foreach (string sub in Directory.EnumerateDirectories(dir))
                {
                    if (HasNativeFileAtDepth(sub, fileName, addedFiles, currentDepth + 1, maxDepth))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool CheckFrameGenEnabled(string gamePath, string exeDir)
        {
            try
            {
                // 1. 最可靠：检查备份目录是否存在，并且路径匹配
                var backupBase = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DLSSFrameGenEnabler", "Backups");
                
                // 只用游戏根目录名匹配（exe目录名可能是Win64/Bin等通用名称，容易误判）
                var gameName = Path.GetFileName(gamePath);
                
                string[] frameGenFeatures = new[] 
                { 
                    "FrameGen_Classic", "FrameGen_Advanced", "FrameGen_RTX20", 
                    "FrameGen_RTX30", "FrameGen_RE", "FrameGen_2077" 
                };
                
                if (!string.IsNullOrEmpty(gameName))
                {
                    foreach (var feature in frameGenFeatures)
                    {
                        var backupDir = Path.Combine(backupBase, gameName, feature);
                        if (Directory.Exists(backupDir) && CheckBackupBelongsToGame(backupDir, gamePath))
                        {
                            return true;
                        }
                    }
                }
                
                // 2. 检查exe目录下的特征文件组合（单独一个文件不能判定）
                // RTX40系多帧生成：RTX40MFG.asi + RTX40MFG_config.json
                if (File.Exists(Path.Combine(exeDir, "RTX40MFG.asi")) && 
                    File.Exists(Path.Combine(exeDir, "RTX40MFG_config.json")))
                {
                    return true;
                }
                
                // RTX40MFGCore.dll + RTX40MFG-UI.addon64
                if (File.Exists(Path.Combine(exeDir, "RTX40MFGCore.dll")) && 
                    File.Exists(Path.Combine(exeDir, "RTX40MFG-UI.addon64")))
                {
                    return true;
                }
                
                // 3. RE引擎多帧生成：dinput8.dll + version.dll
                // 单独的dinput8.dll不能判定，因为很多游戏本身就有
                if (File.Exists(Path.Combine(exeDir, "dinput8.dll")) && 
                    File.Exists(Path.Combine(exeDir, "version.dll")))
                {
                    return true;
                }
                
                return false;
            }
            catch { return false; }
        }

        // 检测游戏是否已开启DLSS5（通过检测特征文件）
        public static bool CheckDLSS5Enabled(string gamePath, string exeDir)
        {
            try
            {
                // 1. 最可靠：检查备份目录是否存在，并且路径匹配
                var backupBase = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DLSSFrameGenEnabler", "Backups");
                
                // 只用游戏根目录名匹配
                var gameName = Path.GetFileName(gamePath);
                
                string[] dlss5Features = new[] 
                { 
                    "DLSS5_Common", "DLSS5_AMD", "DLSS5_RE", "DLSS5_YanYun"
                };
                
                if (!string.IsNullOrEmpty(gameName))
                {
                    foreach (var feature in dlss5Features)
                    {
                        var backupDir = Path.Combine(backupBase, gameName, feature);
                        if (Directory.Exists(backupDir) && CheckBackupBelongsToGame(backupDir, gamePath))
                        {
                            return true;
                        }
                    }
                }
                
                // 2. 检查exe目录下的特征文件组合（单独一个文件不能判定，必须是组合）
                // renodx-dlss5.addon64 + nvngx_dlssnr.dll（通用DLSS5的核心组合）
                if (File.Exists(Path.Combine(exeDir, "renodx-dlss5.addon64")) && 
                    File.Exists(Path.Combine(exeDir, "nvngx_dlssnr.dll")))
                {
                    return true;
                }
                
                // RE_DLSS5_Core.dll + dinput8.dll（RE引擎DLSS5的核心组合）
                if (File.Exists(Path.Combine(exeDir, "RE_DLSS5_Core.dll")) && 
                    File.Exists(Path.Combine(exeDir, "dinput8.dll")))
                {
                    return true;
                }
                
                // 3. dxgi.dll + ReShade.ini + renodx插件/nvngx_dlssnr 三个同时存在才判定
                if (File.Exists(Path.Combine(exeDir, "dxgi.dll")) && 
                    File.Exists(Path.Combine(exeDir, "ReShade.ini")) &&
                    (File.Exists(Path.Combine(exeDir, "renodx-dlss5.addon64")) ||
                     File.Exists(Path.Combine(exeDir, "nvngx_dlssnr.dll"))))
                {
                    return true;
                }
                
                return false;
            }
            catch { return false; }
        }

        // 检测游戏是否已开启DX9 DLSS5（通过检测特征文件）
        public static bool CheckDX9DLSS5Enabled(string gamePath, string exeDir)
        {
            try
            {
                // 1. 最可靠：检查备份目录是否存在，并且路径匹配
                var backupBase = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DLSSFrameGenEnabler", "Backups");
                
                // 只用游戏根目录名匹配
                var gameName = Path.GetFileName(gamePath);
                
                string[] dx9Features = new[] { "DX9DLSS5_32", "DX9DLSS5_64" };
                
                if (!string.IsNullOrEmpty(gameName))
                {
                    foreach (var feature in dx9Features)
                    {
                        var backupDir = Path.Combine(backupBase, gameName, feature);
                        if (Directory.Exists(backupDir) && CheckBackupBelongsToGame(backupDir, gamePath))
                        {
                            return true;
                        }
                    }
                }
                
                // 2. DX9 DLSS5特征文件（dgVoodoo + DLSS5 Feed组合，游戏本身不会有这种组合）
                var hasDgVoodoo = File.Exists(Path.Combine(exeDir, "D3D9.dll")) &&
                                  File.Exists(Path.Combine(exeDir, "dgVoodoo.conf"));
                var hasFeed = File.Exists(Path.Combine(exeDir, "dlss5-feed.addon32")) ||
                              File.Exists(Path.Combine(exeDir, "dlss5-feed.addon64"));
                
                // 需要同时有dgVoodoo和feed才能确定是DX9 DLSS5
                if (hasDgVoodoo && hasFeed) return true;
                
                // 检测host64目录（32位DX9 DLSS5的特征）
                if (Directory.Exists(Path.Combine(exeDir, "host64")) && hasDgVoodoo)
                {
                    return true;
                }
                
                return false;
            }
            catch { return false; }
        }

        // 辅助方法
        private static bool DirectoryContainsFile(string root, string fileName)
        {
            try
            {
                return GetFilesWithDepthLimit(root, fileName, 4).Length > 0;
            }
            catch { return false; }
        }

        private static string FindGameRoot(string exeDir)
        {
            // 向上查找游戏根目录（增加查找深度到10级，覆盖目录结构深的游戏）
            var dir = exeDir;
            string childDir = exeDir;
            string bestRoot = exeDir; // 默认返回exe目录
            
            for (int i = 0; i < 10; i++)
            {
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                childDir = dir;
                dir = parent.FullName;
                
                // 到达 Steam / Epic 库的公共父目录时，上一级 childDir 才是具体游戏目录；
                // 不能把 steamapps\common 或 Epic Games 本身当成游戏根目录。
                if (dir.EndsWith("steamapps" + Path.DirectorySeparatorChar + "common", StringComparison.OrdinalIgnoreCase) ||
                    dir.EndsWith("steamapps/common", StringComparison.OrdinalIgnoreCase) ||
                    dir.EndsWith(Path.DirectorySeparatorChar + "Epic Games", StringComparison.OrdinalIgnoreCase) ||
                    dir.EndsWith("/Epic Games", StringComparison.OrdinalIgnoreCase))
                {
                    return childDir;
                }
                
                // 检查是否有游戏特征文件/目录（这些通常在游戏根目录）
                bool hasGameFeatures = false;
                try
                {
                    // 检查常见的游戏根目录特征
                    string[] gameRootMarkers = { 
                        "game.ico", "Game.ico", "steam_api.dll", "steam_api64.dll",
                        "steam_appid.txt", "EOSSDK-Win64-Shipping.dll", "eossdk-win64-shipping.dll",
                        "GOG.com", "goggame-", "uplay_r1_loader64.dll", "ubiorbitapi_r2_loader64.dll",
                        "Engine", "engine", "Content", "content", "Data", "data",
                        "Retail", "retail", "Binaries", "binaries"
                    };
                    
                    foreach (var marker in gameRootMarkers)
                    {
                        if (File.Exists(Path.Combine(dir, marker)) || Directory.Exists(Path.Combine(dir, marker)))
                        {
                            hasGameFeatures = true;
                            break;
                        }
                    }
                    
                    // 检查是否有大于5MB的exe在当前目录（游戏根目录通常有启动器exe）
                    if (!hasGameFeatures)
                    {
                        foreach (var f in Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly))
                        {
                            try
                            {
                                if (new FileInfo(f).Length > 5 * 1024 * 1024)
                                {
                                    hasGameFeatures = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
                
                if (hasGameFeatures)
                {
                    bestRoot = dir;
                }
            }
            
            return bestRoot;
        }

        private static string GetJsonValue(string json, string key)
        {
            try
            {
                var pattern = $"\"{key}\"";
                var idx = json.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return "";
                idx = json.IndexOf(':', idx);
                if (idx < 0) return "";
                var start = json.IndexOf('"', idx) + 1;
                var end = json.IndexOf('"', start);
                return json.Substring(start, end - start);
            }
            catch { return ""; }
        }
    }
}


