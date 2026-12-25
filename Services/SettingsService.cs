using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using DLSSFrameGenEnabler_WinUI3.Models;

namespace DLSSFrameGenEnabler_WinUI3.Services;

public class SettingsService
{
	private static readonly string SettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DLSSFrameGenEnabler", "settings.json");

	private static readonly string GamesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DLSSFrameGenEnabler", "games.json");

	private const string StableUpdateUrl = "https://gist.githubusercontent.com/QSXK1314/a9595f510bc16c77051ee386e085f8f1/raw/version.json";

	private const string BetaUpdateUrl = "https://gist.githubusercontent.com/QSXK1314/64d60ba126dc8ddabda2dfe39efe0970/raw/version-beta.json";

	private static SettingsService? _instance;

	public bool DarkMode { get; set; } = true;

	public bool ShowStartupDialog { get; set; } = true;

	public bool EnableAnimation { get; set; }

	public bool ShowUpdateLogOnFirstRun { get; set; } = true;

	public string LastVersion { get; set; } = "";

	public string SelectedGpuName { get; set; } = "";

	public int Language { get; set; }

	/// <summary>HSF 菜单语言：0=跟随软件，1=简体中文，2=English。</summary>
	public int HsfMenuLanguage { get; set; }

	public int FontSize { get; set; }

	public int BackdropType { get; set; }

	public string CustomWallpaperPath { get; set; } = "";

	public string XiaoheiheUrl { get; set; } = "https://www.xiaoheihe.cn/app/user/profile/33117847";

	public string GithubUrl { get; set; } = "https://github.com/QSXK1314/DLSS-FrameGen-Enabler-and-DLSS5";

	/// <summary>内置下载、更新检查使用的代理；留空时跟随系统代理，支持 http/https/socks。</summary>
	public string DownloadProxy { get; set; } = "";

	public string BilibiliUrl { get; set; } = "https://space.bilibili.com/414911649";

	public string UpdateCheckUrl
	{
		get
		{
			if (App.IsBeta)
			{
				return "https://gist.githubusercontent.com/QSXK1314/64d60ba126dc8ddabda2dfe39efe0970/raw/version-beta.json";
			}

			{
				return "https://gist.githubusercontent.com/QSXK1314/a9595f510bc16c77051ee386e085f8f1/raw/version.json";
			}
		}
		set
		{
		}
	}

	public bool UseBetaUpdate { get; set; } = true;
	public bool RememberGames { get; set; } = true;

	public string SkipUpdateVersion { get; set; } = "";

	public double WindowWidth { get; set; }

	public double WindowHeight { get; set; }

	public bool ShowUsageGuide { get; set; } = true;

	public bool ShowBetaFeedback { get; set; } = true;

	public bool AutoCheckUpdate { get; set; } = true;

	/// <summary>软件安装根目录（包含 DLSS5+MFG Enable 子目录的父目录）。每次启动由主程序重新识别。</summary>
	public string InstallRoot { get; set; } = "";

	public static SettingsService Instance => _instance ?? (_instance = Load());

	private static SettingsService Load()
	{
		try
		{
			if (File.Exists(SettingsPath))
			{
				SettingsService settingsService = JsonSerializer.Deserialize<SettingsService>(File.ReadAllText(SettingsPath)) ?? new SettingsService();
				string xiaoheiheUrl = "https://www.xiaoheihe.cn/app/user/profile/33117847";
				if (string.IsNullOrEmpty(settingsService.XiaoheiheUrl) || settingsService.XiaoheiheUrl != xiaoheiheUrl)
				{
					settingsService.XiaoheiheUrl = xiaoheiheUrl;
					settingsService.Save();
				}
				return settingsService;
			}
		}
		catch (Exception ex)
		{
			WriteSaveDebug("设置加载失败：" + ex.Message + "\n" + ex.StackTrace);
		}
		return new SettingsService();
	}

	internal static void WriteSaveDebug(string message)
	{
		try
		{
			string? directory = Path.GetDirectoryName(SettingsPath);
			if (string.IsNullOrEmpty(directory))
			{
				return;
			}
			Directory.CreateDirectory(directory);
			File.AppendAllText(
				Path.Combine(directory, "save_debug.log"),
				$"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}\n",
				Encoding.UTF8);
		}
		catch
		{
		}
	}

	public void Save()
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
			string contents = JsonSerializer.Serialize(this, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(SettingsPath, contents);
		}
		catch (Exception ex)
		{
			WriteSaveDebug("设置保存失败：" + ex.Message + "\n" + ex.StackTrace);
		}
	}

	public static void SaveGames(List<GameInfo> games)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(GamesPath));
			string contents = JsonSerializer.Serialize(games, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(GamesPath, contents, Encoding.UTF8);
			string path = Path.Combine(Path.GetDirectoryName(GamesPath), "save_debug.log");
			try
			{
				File.AppendAllText(path, $"[{DateTime.Now}] 保存游戏列表，数量：{games.Count}\n");
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(GamesPath));
				File.AppendAllText(Path.Combine(Path.GetDirectoryName(GamesPath), "save_debug.log"), $"[{DateTime.Now}] 保存失败：{ex.Message}\n{ex.StackTrace}\n");
			}
			catch
			{
			}
		}
	}

	public static List<GameInfo> LoadGames()
	{
		try
		{
			string directoryName = Path.GetDirectoryName(GamesPath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			string path = Path.Combine(directoryName, "save_debug.log");
			if (File.Exists(GamesPath))
			{
				List<GameInfo> list = JsonSerializer.Deserialize<List<GameInfo>>(File.ReadAllText(GamesPath, Encoding.UTF8)) ?? new List<GameInfo>();
				try
				{
					File.AppendAllText(path, $"[{DateTime.Now}] 加载游戏列表，数量：{list.Count}\n");
				}
				catch
				{
				}
				return list;
			}
			try
			{
				File.AppendAllText(path, $"[{DateTime.Now}] 游戏列表文件不存在\n");
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			try
			{
				string directoryName2 = Path.GetDirectoryName(GamesPath);
				if (!string.IsNullOrEmpty(directoryName2))
				{
					Directory.CreateDirectory(directoryName2);
				}
				File.AppendAllText(Path.Combine(directoryName2, "save_debug.log"), $"[{DateTime.Now}] 加载失败：{ex.Message}\n");
			}
			catch
			{
			}
		}
		return new List<GameInfo>();
	}
}
