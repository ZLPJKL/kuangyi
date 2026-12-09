using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using KuangYi.Core;
using KuangYi.Core.Models;
using KuangYi.Core.Services;
using KuangYi.Core.Services.Translation;

namespace KuangYi.App.Services;

/// <summary>
/// 一键诊断包：版本、系统信息、OCR 语言、离线模型清单与日志。
/// 刻意不包含模型权重、历史正文和 API Key，只有 Key 是否存在。
/// </summary>
public static class DiagnosticsService
{
	public static void Create(string targetPath)
	{
		using FileStream stream = File.Create(targetPath);
		using ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create);

		WriteEntry(archive, "version.txt", BuildVersionText());
		WriteEntry(archive, "system.txt", BuildSystemText());
		WriteEntry(archive, "settings-summary.txt", BuildSettingsSummary());
		WriteEntry(archive, "ocr-languages.txt", BuildOcrText());
		WriteEntry(archive, "offline-models.txt", BuildModelText());
		CopyLogs(archive);
	}

	private static void WriteEntry(ZipArchive archive, string name, string content)
	{
		ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
		using Stream stream = entry.Open();
		using StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false));
		writer.Write(content);
	}

	private static string BuildVersionText()
	{
		StringBuilder builder = new StringBuilder();
		builder.AppendLine("app=" + BuildVersion.Number);
		builder.AppendLine("app4=" + BuildVersion.Number4);
		builder.AppendLine("runtime=" + Environment.Version);
		builder.AppendLine("os=" + Environment.OSVersion.VersionString);
		builder.AppendLine("os64=" + Environment.Is64BitOperatingSystem);
		builder.AppendLine("proc64=" + Environment.Is64BitProcess);
		builder.AppendLine("culture=" + CultureInfo.CurrentCulture.Name);
		builder.AppendLine("ui=" + CultureInfo.CurrentUICulture.Name);
		builder.AppendLine("data=" + AppPaths.Root);
		return builder.ToString();
	}

	private static string BuildSystemText()
	{
		StringBuilder builder = new StringBuilder();
		builder.AppendLine("machine=" + Environment.MachineName);
		builder.AppendLine("processors=" + Environment.ProcessorCount);
		builder.AppendLine("working-set-mb=" + (Environment.WorkingSet / 1024 / 1024));
		builder.AppendLine("64-bit-wpf=" + (IntPtr.Size == 8));
		builder.AppendLine("memory-mb=" + GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024 / 1024);
		return builder.ToString();
	}

	private static string BuildSettingsSummary()
	{
		StringBuilder builder = new StringBuilder();
		try
		{
			AppSettings settings = App.Current.Settings;
			builder.AppendLine("theme=" + settings.Theme);
			builder.AppendLine("hotkey=" + settings.Hotkey);
			builder.AppendLine("result-hotkey=" + settings.ResultHotkey);
			builder.AppendLine("source=" + settings.SourceLanguage);
			builder.AppendLine("target=" + settings.TargetLanguage);
			builder.AppendLine("local-only=" + settings.LocalOnly);
			builder.AppendLine("online-enabled=" + settings.OnlineEnabled);
			builder.AppendLine("online-provider=" + settings.OnlineProvider);
			builder.AppendLine("ocr-quality=" + settings.OcrQuality);
			builder.AppendLine("cache-enabled=" + settings.CacheEnabled);
			builder.AppendLine("cache-max=" + settings.CacheMaxEntries);
			builder.AppendLine("history-limit=" + settings.HistoryLimit);
			builder.AppendLine("history-days=" + settings.HistoryDays);
			builder.AppendLine("has-deepl-key=" + (!string.IsNullOrWhiteSpace(settings.DeepLApiKey)));
			builder.AppendLine("has-libre-key=" + (!string.IsNullOrWhiteSpace(settings.LibreTranslateApiKey)));
		}
		catch (Exception ex)
		{
			builder.AppendLine("settings unreadable: " + ex.Message);
		}
		return builder.ToString();
	}

	private static string BuildOcrText()
	{
		StringBuilder builder = new StringBuilder();
		try
		{
			OcrService ocr = App.Current.Ocr;
			builder.AppendLine("installed=" + string.Join(", ", ocr.AvailableLanguageTags));
			foreach (string code in new[] { "zh", "en", "ja", "ko", "ru" })
			{
				builder.AppendLine(code + "=" + ocr.IsLanguageInstalled(code));
			}
		}
		catch (Exception ex)
		{
			builder.AppendLine("ocr probe failed: " + ex.Message);
		}
		return builder.ToString();
	}

	private static string BuildModelText()
	{
		StringBuilder builder = new StringBuilder();
		try
		{
			TranslationService translations = App.Current.Translations;
			builder.AppendLine("root=" + translations.OfflineModelRoot);
			builder.AppendLine("available=" + translations.OfflineAvailable);
			builder.AppendLine("directions=" + string.Join(", ", translations.OfflineDirections));
			if (Directory.Exists(translations.OfflineModelRoot))
			{
				foreach (string directory in Directory.EnumerateDirectories(translations.OfflineModelRoot).OrderBy((string d) => d, StringComparer.OrdinalIgnoreCase))
				{
					long size = 0L;
					try
					{
						size = new DirectoryInfo(directory).EnumerateFiles("*", SearchOption.AllDirectories).Sum((FileInfo f) => f.Length);
					}
					catch
					{
					}
					builder.AppendLine(Path.GetFileName(directory) + "=" + (size / 1024 / 1024) + " MB");
				}
			}
		}
		catch (Exception ex)
		{
			builder.AppendLine("model probe failed: " + ex.Message);
		}
		return builder.ToString();
	}

	private static void CopyLogs(ZipArchive archive)
	{
		try
		{
			if (!Directory.Exists(AppPaths.LogDir))
			{
				return;
			}
			foreach (string file in Directory.EnumerateFiles(AppPaths.LogDir).OrderBy((string f) => f, StringComparer.OrdinalIgnoreCase))
			{
				try
				{
					FileInfo info = new FileInfo(file);
					if (info.Length > 8L * 1024 * 1024)
					{
						continue;
					}
					ZipArchiveEntry entry = archive.CreateEntry("logs/" + info.Name, CompressionLevel.Optimal);
					using Stream target = entry.Open();
					using FileStream source = File.OpenRead(file);
					source.CopyTo(target);
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}
}
