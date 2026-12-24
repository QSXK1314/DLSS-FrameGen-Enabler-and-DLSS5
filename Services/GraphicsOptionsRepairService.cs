using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DLSSFrameGenEnabler_WinUI3.Models;

namespace DLSSFrameGenEnabler_WinUI3.Services;

public enum GraphicsRepairKind
{
    None,
    Cyberpunk2077,
    Witcher3Remastered
}

public sealed class GraphicsRepairResult
{
    public bool Success { get; set; } = true;

    public GraphicsRepairKind Kind { get; set; }

    public string BackupDir { get; set; } = "";

    /// <summary>已备份并从原位置移走的重置设置文件（如 UserSettings.json / dx12user.settings）。</summary>
    public List<string> ResetFiles { get; } = new();

    public bool DfgeRestoreAttempted { get; set; }

    public bool DfgeRestored { get; set; }

    /// <summary>移入备份目录的旧 Mod / 覆盖 DLL / MFG 残留文件或目录名。</summary>
    public List<string> QuarantinedItems { get; } = new();

    public List<string> Warnings { get; } = new();

    public string Error { get; set; } = "";

    /// <summary>巫师3重制版若之前记录的是 DX11 exe，修复时同步纠正为 bin\x64_dx12 下的主程序。</summary>
    public string? UpdatedExePath { get; set; }
}

/// <summary>
/// 一键修复显卡选项（首批支持：赛博朋克2077、巫师3：狂猎 重制版）。
/// 只重置玩家设置文件、还原 DFGE 补丁并移走已知的覆盖型残留文件，不删除游戏存档和原生 DLSS/Streamline 文件。
/// 所有被移走的文件都先复制到 backup\显卡选项修复 下，可手动恢复。
/// </summary>
public static class GraphicsOptionsRepairService
{
    private static readonly string[] ProxyCandidateNames =
    {
        "version.dll", "winmm.dll", "xinput9_1_0.dll", "dxgi.dll",
        "d3d12.dll", "dinput8.dll", "dbghelp.dll", "d3d11.dll"
    };

    private static readonly string[] OverrideFilePatterns =
    {
        "nvngx.ini",
        "nvngx-wrapper.dll",
        "dlss-enabler*",
        "dlssg_to_fsr3*",
        "_nvngx.dll",
        "nvapi64-proxy.dll"
    };

    private static readonly string[] MfgFilePatterns =
    {
        "RTX40MFG-*",
        "RTXMFG-*"
    };

    private static readonly string[] MfgDirectoryNames =
    {
        "RTXMFG-Streamline",
        "MFG-Unlocker"
    };

    private static readonly string[] WitcherSettingFiles =
    {
        "dx12user.settings",
        "user.settings"
    };

    public static GraphicsRepairKind GetKind(GameInfo? game)
    {
        if (game == null)
        {
            return GraphicsRepairKind.None;
        }

        string name = game.Name ?? "";
        string compactName = name.Replace(" ", "");
        string exeName = Path.GetFileName(game.ExePath ?? "");

        bool is2077 = game.Is2077
            || name.Contains("Cyberpunk", StringComparison.OrdinalIgnoreCase)
            || name.Contains("赛博朋克", StringComparison.OrdinalIgnoreCase)
            || exeName.Equals("Cyberpunk2077.exe", StringComparison.OrdinalIgnoreCase);
        if (is2077)
        {
            return GraphicsRepairKind.Cyberpunk2077;
        }

        bool isWitcher3 = compactName.Contains("Witcher", StringComparison.OrdinalIgnoreCase)
            || compactName.Contains("巫师3", StringComparison.OrdinalIgnoreCase)
            || exeName.Equals("witcher3.exe", StringComparison.OrdinalIgnoreCase);
        if (!isWitcher3)
        {
            return GraphicsRepairKind.None;
        }

        // 只有重制版/次世代版才有 bin\x64_dx12\witcher3.exe；经典 DX11 版没有原生显卡选项，不提供该修复入口。
        string? dx12Exe = GameScanner.FindWitcher3Dx12Exe(game.GamePath, game.ExePath);
        return !string.IsNullOrEmpty(dx12Exe) ? GraphicsRepairKind.Witcher3Remastered : GraphicsRepairKind.None;
    }

    /// <summary>给前端卡片使用的修复类型标识：空字符串表示不显示入口。</summary>
    public static string GetRepairKindValue(GameInfo? game)
    {
        return GetKind(game) switch
        {
            GraphicsRepairKind.Cyberpunk2077 => "2077",
            GraphicsRepairKind.Witcher3Remastered => "witcher3",
            _ => ""
        };
    }

    /// <summary>
    /// 执行一键修复。configDirOverride / backupRootOverride 仅用于测试，正式运行时留空即可。
    /// </summary>
    public static GraphicsRepairResult Repair(GameInfo game, string? configDirOverride = null, string? backupRootOverride = null)
    {
        GraphicsRepairResult result = new GraphicsRepairResult
        {
            Kind = GetKind(game)
        };

        if (result.Kind == GraphicsRepairKind.None)
        {
            result.Success = false;
            result.Error = "该游戏暂不支持一键修复显卡选项（首批仅支持《赛博朋克2077》和《巫师3：狂猎 重制版》）";
            return result;
        }

        try
        {
            string backupDir = CreateBackupDirectory(game, result.Kind, backupRootOverride);
            result.BackupDir = backupDir;

            if (result.Kind == GraphicsRepairKind.Cyberpunk2077)
            {
                RepairCyberpunk2077(game, backupDir, configDirOverride, result);
            }
            else
            {
                RepairWitcher3Remastered(game, backupDir, configDirOverride, result);
            }

            WriteReport(game, result);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Error = ex.Message;
        }

        return result;
    }

    private static string CreateBackupDirectory(GameInfo game, GraphicsRepairKind kind, string? backupRootOverride)
    {
        string backupRoot = backupRootOverride ?? Path.Combine(AppContext.BaseDirectory, "backup", "显卡选项修复");
        string safeGameName = kind == GraphicsRepairKind.Cyberpunk2077 ? "Cyberpunk 2077" : "The Witcher 3 Remastered";
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string dir = Path.Combine(backupRoot, safeGameName, stamp);
        int suffix = 2;
        while (Directory.Exists(dir))
        {
            dir = Path.Combine(backupRoot, safeGameName, stamp + "-" + suffix);
            suffix++;
        }
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void RepairCyberpunk2077(GameInfo game, string backupDir, string? configDirOverride, GraphicsRepairResult result)
    {
        bool failed = false;
        string exeDir = Path.GetDirectoryName(game.ExePath) ?? game.GamePath;

        RestoreDfgeFrameGen(game, result, ref failed);
        QuarantineGameDirLeftovers(exeDir, backupDir, result, ref failed);

        string configDir = configDirOverride
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CD Projekt Red", "Cyberpunk 2077");
        ResetSettingFiles(configDir, new[] { "UserSettings.json" }, backupDir, result, ref failed);

        result.Success = !failed;
        if (!result.Success && string.IsNullOrEmpty(result.Error))
        {
            result.Error = "部分修复步骤未完成，可能有文件仍被游戏占用";
        }
    }

    private static void RepairWitcher3Remastered(GameInfo game, string backupDir, string? configDirOverride, GraphicsRepairResult result)
    {
        bool failed = false;
        string? dx12Exe = GameScanner.FindWitcher3Dx12Exe(game.GamePath, game.ExePath);
        if (string.IsNullOrEmpty(dx12Exe))
        {
            result.Success = false;
            result.Error = "未找到 bin\\x64_dx12\\witcher3.exe（巫师3重制版 DX12 主程序）";
            return;
        }

        string oldExeDir = Path.GetDirectoryName(game.ExePath) ?? game.GamePath;
        string dx12Dir = Path.GetDirectoryName(dx12Exe) ?? oldExeDir;

        // 先按旧记录还原 DFGE 补丁（备份里记录的是绝对路径，可同时清掉旧版装到 bin\x64 的文件）
        RestoreDfgeFrameGen(game, result, ref failed);

        // 旧位置和新位置都清理一次，避免旧版把代理 DLL/场景流装到 bin\x64 留下残留
        HashSet<string> seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dir in new[] { oldExeDir, dx12Dir })
        {
            if (!string.IsNullOrWhiteSpace(dir) && seenDirs.Add(dir))
            {
                QuarantineGameDirLeftovers(dir, backupDir, result, ref failed);
            }
        }

        string configDir = configDirOverride
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "The Witcher 3");
        ResetSettingFiles(configDir, WitcherSettingFiles, backupDir, result, ref failed);

        if (!string.Equals(game.ExePath, dx12Exe, StringComparison.OrdinalIgnoreCase))
        {
            result.UpdatedExePath = dx12Exe;
        }

        result.Success = !failed;
        if (!result.Success && string.IsNullOrEmpty(result.Error))
        {
            result.Error = "部分修复步骤未完成，可能有文件仍被游戏占用";
        }
    }

    private static void RestoreDfgeFrameGen(GameInfo game, GraphicsRepairResult result, ref bool failed)
    {
        try
        {
            if (!FilePatcher.HasFrameGenBackup(game))
            {
                return;
            }
            result.DfgeRestoreAttempted = true;
            bool ok = FilePatcher.RestoreFrameGen(game);
            result.DfgeRestored = ok;
            if (!ok)
            {
                result.Warnings.Add("DFGE 多帧生成补丁还原失败，可能仍有补丁文件被占用");
                failed = true;
            }
        }
        catch (Exception ex)
        {
            result.Warnings.Add("还原 DFGE 多帧生成补丁失败：" + ex.Message);
            failed = true;
        }
    }

    private static void QuarantineGameDirLeftovers(string exeDir, string backupDir, GraphicsRepairResult result, ref bool failed)
    {
        if (string.IsNullOrWhiteSpace(exeDir) || !Directory.Exists(exeDir))
        {
            return;
        }

        try
        {
            foreach (string file in Directory.GetFiles(exeDir))
            {
                string fileName = Path.GetFileName(file);
                bool isOrphanMfgProxy = ProxyCandidateNames.Any(n => n.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                    && FilePatcher.IsMfgUnlockerFile(file);
                bool isOverrideLeftover = MatchesAnyPattern(fileName, OverrideFilePatterns)
                    || MatchesAnyPattern(fileName, MfgFilePatterns);
                if (!isOrphanMfgProxy && !isOverrideLeftover)
                {
                    continue;
                }
                if (!QuarantinePath(file, backupDir, result, ref failed, isDirectory: false))
                {
                    result.Warnings.Add("无法移走残留文件：" + fileName);
                }
            }

            foreach (string directory in Directory.GetDirectories(exeDir))
            {
                string dirName = Path.GetFileName(directory);
                bool isMfgDir = MfgDirectoryNames.Any(n => n.Equals(dirName, StringComparison.OrdinalIgnoreCase))
                    || MatchesAnyPattern(dirName, new[] { "dlss-enabler*" });
                if (!isMfgDir)
                {
                    continue;
                }
                if (!QuarantinePath(directory, backupDir, result, ref failed, isDirectory: true))
                {
                    result.Warnings.Add("无法移走残留目录：" + dirName);
                }
            }
        }
        catch (Exception ex)
        {
            result.Warnings.Add("清理残留覆盖文件失败：" + ex.Message);
            failed = true;
        }
    }

    private static bool QuarantinePath(string sourcePath, string backupDir, GraphicsRepairResult result, ref bool failed, bool isDirectory)
    {
        try
        {
            if (isDirectory)
            {
                if (!Directory.Exists(sourcePath)) return true;
            }
            else if (!File.Exists(sourcePath))
            {
                return true;
            }

            string quarantineRoot = Path.Combine(backupDir, "quarantine");
            Directory.CreateDirectory(quarantineRoot);
            string name = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string destination = MakeUniquePath(quarantineRoot, name);

            if (isDirectory)
            {
                CopyDirectoryPlain(sourcePath, destination);
                if (!TryDeleteDirectory(sourcePath))
                {
                    failed = true;
                    return false;
                }
            }
            else
            {
                File.Copy(sourcePath, destination, overwrite: true);
                if (!TryDeleteFile(sourcePath))
                {
                    failed = true;
                    return false;
                }
            }

            result.QuarantinedItems.Add(name);
            return true;
        }
        catch
        {
            failed = true;
            return false;
        }
    }

    private static void ResetSettingFiles(string configDir, string[] fileNames, string backupDir, GraphicsRepairResult result, ref bool failed)
    {
        if (string.IsNullOrWhiteSpace(configDir) || !Directory.Exists(configDir))
        {
            return;
        }

        string settingsBackupDir = Path.Combine(backupDir, "settings");
        foreach (string fileName in fileNames)
        {
            string source = Path.Combine(configDir, fileName);
            if (!File.Exists(source))
            {
                continue;
            }
            try
            {
                Directory.CreateDirectory(settingsBackupDir);
                string destination = MakeUniquePath(settingsBackupDir, fileName);
                File.Copy(source, destination, overwrite: true);
                if (!TryDeleteFile(source))
                {
                    failed = true;
                    result.Warnings.Add("无法重置设置文件（可能被占用）：" + fileName);
                    continue;
                }
                result.ResetFiles.Add(fileName);
            }
            catch (Exception ex)
            {
                failed = true;
                result.Warnings.Add("重置设置文件失败（" + fileName + "）：" + ex.Message);
            }
        }
    }

    private static bool TryDeleteFile(string path)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                if (!File.Exists(path)) return true;
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                if (!File.Exists(path)) return true;
            }
            catch
            {
            }
            System.Threading.Thread.Sleep(120);
        }
        return !File.Exists(path);
    }

    private static bool TryDeleteDirectory(string path)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                if (!Directory.Exists(path)) return true;
                foreach (string file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(path, recursive: true);
                if (!Directory.Exists(path)) return true;
            }
            catch
            {
            }
            System.Threading.Thread.Sleep(120);
        }
        return !Directory.Exists(path);
    }

    private static void CopyDirectoryPlain(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (string file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        }
        foreach (string dir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectoryPlain(dir, Path.Combine(destDir, Path.GetFileName(dir)));
        }
    }

    private static string MakeUniquePath(string directory, string fileName)
    {
        string candidate = Path.Combine(directory, fileName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
        {
            return candidate;
        }
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string extension = Path.GetExtension(fileName);
        int suffix = 2;
        do
        {
            candidate = Path.Combine(directory, stem + "_" + suffix + extension);
            suffix++;
        }
        while (File.Exists(candidate) || Directory.Exists(candidate));
        return candidate;
    }

    private static bool MatchesAnyPattern(string name, string[] patterns)
    {
        foreach (string pattern in patterns)
        {
            string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            if (Regex.IsMatch(name, regex, RegexOptions.IgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static void WriteReport(GameInfo game, GraphicsRepairResult result)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(result.BackupDir) || !Directory.Exists(result.BackupDir))
            {
                return;
            }
            List<string> lines = new List<string>
            {
                "DFGE 显卡选项一键修复报告",
                "时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                "游戏：" + (game.Name ?? ""),
                "主程序：" + (game.ExePath ?? ""),
                "结果：" + (result.Success ? "完成" : "未完成"),
                "重置的设置文件：" + (result.ResetFiles.Count == 0 ? "（未发现）" : string.Join("、", result.ResetFiles)),
                "DFGE 补丁还原：" + (result.DfgeRestoreAttempted ? (result.DfgeRestored ? "已还原" : "失败") : "无备份记录"),
                "移走的残留项：" + (result.QuarantinedItems.Count == 0 ? "（无）" : string.Join("、", result.QuarantinedItems))
            };
            if (!string.IsNullOrEmpty(result.UpdatedExePath))
            {
                lines.Add("已修正主程序为：" + result.UpdatedExePath);
            }
            if (!string.IsNullOrEmpty(result.Error))
            {
                lines.Add("错误：" + result.Error);
            }
            foreach (string warning in result.Warnings)
            {
                lines.Add("提示：" + warning);
            }
            File.WriteAllLines(Path.Combine(result.BackupDir, "repair_report.txt"), lines);
        }
        catch
        {
        }
    }
}