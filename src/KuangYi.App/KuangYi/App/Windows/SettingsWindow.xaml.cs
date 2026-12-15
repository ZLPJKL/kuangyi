using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using KuangYi.App.Services;
using KuangYi.Core.Models;
using KuangYi.Core.Services;

namespace KuangYi.App.Windows;

public partial class SettingsWindow : Window, IComponentConnector
{
	private bool _initializing = true;

	private bool _forceClose;

	public event EventHandler? ForceClosed;

	public SettingsWindow()
	{
		InitializeComponent();
		ThemeCombo.ItemsSource = new string[3] { "纯白主题", "纯黑主题", "跟随系统" };
		Closing += OnClosing;
		Closed += (object? _, EventArgs _) =>
		{
			ForceClosed?.Invoke(this, EventArgs.Empty);
		};
		Reload();
		ShowSection("General");
	}

	private void Nav_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { Tag: string tag })
		{
			ShowSection(tag);
		}
	}

	private void ShowSection(string tag)
	{
		GeneralPanel.Visibility = tag == "General" ? Visibility.Visible : Visibility.Collapsed;
		TranslationPanel.Visibility = tag == "Translation" ? Visibility.Visible : Visibility.Collapsed;
		RecognitionPanel.Visibility = tag == "Recognition" ? Visibility.Visible : Visibility.Collapsed;
		HistoryPanel.Visibility = tag == "History" ? Visibility.Visible : Visibility.Collapsed;
		AboutPanel.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;

		foreach (var button in NavButtons.Children.OfType<Button>())
		{
			button.Style = (Style)FindResource(
				string.Equals(button.Tag as string, tag, StringComparison.Ordinal)
					? "NavButtonActive"
					: "NavButton");
		}

		ContentScroll.ScrollToTop();
	}

	public void Reload()
	{
		_initializing = true;
		AppSettings settings = App.Current.Settings;
		HotkeyBox.Text = settings.Hotkey;
		ResultHotkeyBox.Text = settings.ResultHotkey;
		ThemeCombo.SelectedIndex = (string.Equals(settings.Theme, "Black", StringComparison.OrdinalIgnoreCase) ? 1 : (string.Equals(settings.Theme, "Auto", StringComparison.OrdinalIgnoreCase) ? 2 : 0));
		ResultFontSlider.Value = settings.ResultFontSize;
		ResultOpacitySlider.Value = settings.ResultOpacity;
		SourceLangCombo.ItemsSource = Languages.SourceChoices;
		SourceLangCombo.SelectedItem = Languages.SourceChoices.FirstOrDefault((LanguageInfo l) => string.Equals(l.Code, settings.SourceLanguage, StringComparison.OrdinalIgnoreCase)) ?? Languages.AutoInfo;
		TargetLangCombo.ItemsSource = Languages.All;
		TargetLangCombo.SelectedItem = Languages.Resolve(string.IsNullOrEmpty(settings.TargetLanguage) ? Languages.DefaultTargetForCurrentSystem() : settings.TargetLanguage);
		OnlineCheck.IsChecked = settings.OnlineEnabled;
		ProviderCombo.SelectedValue = settings.OnlineProvider;
		EndpointBox.Text = settings.LibreTranslateEndpoint;
		ApiKeyBox.Text = (string.Equals(settings.OnlineProvider, "deepl", StringComparison.OrdinalIgnoreCase) ? settings.DeepLApiKey : settings.LibreTranslateApiKey);
		LocalOnlyCheck.IsChecked = settings.LocalOnly;
		HistoryCheck.IsChecked = settings.HistoryEnabled;
		HistoryLimitBox.Text = settings.HistoryLimit.ToString();
		HistoryDaysBox.Text = settings.HistoryDays.ToString();
		ThumbnailCheck.IsChecked = settings.ThumbnailsEnabled;
		OriginalCheck.IsChecked = settings.KeepOriginalImage;
		StartupCheck.IsChecked = settings.StartWithWindows;
		CacheEnabledCheck.IsChecked = settings.CacheEnabled;
		SelectCacheLimit(settings.CacheMaxEntries);
		SelectOcrQuality(settings.OcrQuality);
		ErrorText.Text = string.Empty;
		DataStatusText.Text = string.Empty;
		TestOnlineText.Text = string.Empty;
		GlossaryStatusText.Text = $"已加载 {App.Current.Translations.Glossary.Count} 条术语";
		UpdateOnlineState();
		UpdateEnvironmentStatus();
		_initializing = false;
		RefreshStatsAsync();
	}

	public void ForceClose()
	{
		_forceClose = true;
		Close();
	}

	private void UpdateEnvironmentStatus()
	{
		IReadOnlyList<string> availableLanguageTags = App.Current.Ocr.AvailableLanguageTags;
		if (availableLanguageTags.Count == 0)
		{
			OcrStatusText.Text = "识别语言：未发现任何 Windows 识别语言包，请先在系统设置中安装语言。";
		}
		else
		{
			List<string> list = new List<string>();
			string[] array = new string[5] { "zh", "en", "ja", "ko", "ru" };
			foreach (string code in array)
			{
				if (!App.Current.Ocr.IsLanguageInstalled(code))
				{
					list.Add(Languages.Resolve(code).NameZh);
				}
			}
			string text = ((list.Count == 0) ? "（五语齐全）" : ("（缺少：" + string.Join("、", list) + "）"));
			OcrStatusText.Text = "识别语言：" + string.Join("、", availableLanguageTags) + text;
		}
		DictionaryStatusText.Text = (App.Current.Translations.DictionaryAvailable ? ("词典数据包：已安装（" + AppPaths.DictionaryDb + "）") : ("词典数据包：未安装。把 SQLite 词库放到 " + AppPaths.DictionaryDb + " 后重启即可用于单词与短语。"));
		IReadOnlyList<string> offlineDirections = App.Current.Translations.OfflineDirections;
		ModelStatusText.Text = ((offlineDirections.Count == 0) ? ("离线翻译模型：未安装。把模型目录放到 " + App.Current.Translations.OfflineModelRoot + " 后重启生效。") : ($"离线翻译模型：已安装 {offlineDirections.Count} 个方向（{string.Join("、", offlineDirections)}）。" + Environment.NewLine + "目录：" + App.Current.Translations.OfflineModelRoot));
	}

	private async Task RefreshStatsAsync()
	{
		try
		{
			HistoryStats historyStats = await App.Current.HistoryStore.GetStatsAsync();
			HistoryStatsText.Text = $"当前：最近 {historyStats.RecentCount} 条 · 收藏 {historyStats.FavoriteCount} 条（收藏独立计数，上限 50 条）";
			int cacheCount = await App.Current.Translations.Cache.CountAsync();
			CacheStatusText.Text = $"当前缓存：{cacheCount} 条 / 上限 {App.Current.Settings.CacheMaxEntries} 条";
		}
		catch (Exception ex)
		{
			AppLog.Warn("stats failed: " + ex.Message);
		}
	}

	private void SelectCacheLimit(int value)
	{
		foreach (var item in CacheLimitCombo.Items)
		{
			if (item is ComboBoxItem { Tag: string tag }
				&& int.TryParse(tag, out var candidate)
				&& candidate == value)
			{
				CacheLimitCombo.SelectedItem = item;
				return;
			}
		}
		CacheLimitCombo.SelectedIndex = 2;
	}

	private void SelectOcrQuality(string value)
	{
		foreach (var item in OcrQualityCombo.Items)
		{
			if (item is ComboBoxItem { Tag: string tag }
				&& string.Equals(tag, value, StringComparison.OrdinalIgnoreCase))
			{
				OcrQualityCombo.SelectedItem = item;
				return;
			}
		}
		OcrQualityCombo.SelectedIndex = 1;
	}

	private void UpdateOnlineState()
	{
		bool flag = OnlineCheck.IsChecked == true && LocalOnlyCheck.IsChecked != true;
		string a = (ProviderCombo.SelectedValue as string) ?? "mymemory";
		bool flag2 = string.Equals(a, "libretranslate", StringComparison.OrdinalIgnoreCase);
		bool flag3 = string.Equals(a, "deepl", StringComparison.OrdinalIgnoreCase);
		ProviderCombo.IsEnabled = flag;
		EndpointLabel.IsEnabled = flag & flag2;
		EndpointBox.IsEnabled = flag & flag2;
		ApiKeyLabel.Text = (flag3 ? "DeepL API Key（免费版通常以 :fx 结尾）" : "接口密钥（可选）");
		ApiKeyLabel.IsEnabled = flag && (flag2 | flag3);
		ApiKeyBox.IsEnabled = flag && (flag2 | flag3);
		ProviderHintText.Visibility = ((!flag3) ? Visibility.Collapsed : Visibility.Visible);
		DeepLTutorialButton.Visibility = ((!flag3) ? Visibility.Collapsed : Visibility.Visible);
		LibreTutorialButton.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
		TestOnlineButton.IsEnabled = flag;
		EndpointLabel.Opacity = (EndpointBox.IsEnabled ? 1.0 : 0.45);
		ApiKeyLabel.Opacity = (ApiKeyBox.IsEnabled ? 1.0 : 0.45);
	}

	private void OnlineCheck_Changed(object sender, RoutedEventArgs e)
	{
		if (!_initializing)
		{
			UpdateOnlineState();
		}
	}

	private void LocalOnlyCheck_Changed(object sender, RoutedEventArgs e)
	{
		if (!_initializing)
		{
			UpdateOnlineState();
		}
	}

	private void ProviderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!_initializing)
		{
			SyncApiKeyForProvider();
			UpdateOnlineState();
		}
	}

	private void SyncApiKeyForProvider()
	{
		AppSettings settings = App.Current.Settings;
		string a = (ProviderCombo.SelectedValue as string) ?? "mymemory";
		ApiKeyBox.Text = (string.Equals(a, "deepl", StringComparison.OrdinalIgnoreCase) ? settings.DeepLApiKey : settings.LibreTranslateApiKey);
	}

	private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		// 按住 Alt 时 WPF 把 e.Key 报成 Key.System，真正的键在 e.SystemKey；
		// 不取 SystemKey 的话 Alt+Q 这类组合会被录成 "Alt+System"。
		Key key = (e.Key == Key.System ? e.SystemKey : e.Key);
		if (key != Key.Tab)
		{
			e.Handled = true;
			if (!HotkeyGesture.IsModifierKey(key) && key != Key.None)
			{
				HotkeyBox.Text = HotkeyGesture.Format(key, Keyboard.Modifiers);
				ErrorText.Text = string.Empty;
			}
		}
	}

	private void ResetHotkey_Click(object sender, RoutedEventArgs e)
	{
		HotkeyBox.Text = "F2";
		ErrorText.Text = string.Empty;
	}

	private void ResultHotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		Key key = (e.Key == Key.System ? e.SystemKey : e.Key);
		if (key != Key.Tab)
		{
			e.Handled = true;
			if (!HotkeyGesture.IsModifierKey(key) && key != Key.None)
			{
				ResultHotkeyBox.Text = HotkeyGesture.Format(key, Keyboard.Modifiers);
				ErrorText.Text = string.Empty;
			}
		}
	}

	private void ResetResultHotkey_Click(object sender, RoutedEventArgs e)
	{
		ResultHotkeyBox.Text = "Alt+Q";
		ErrorText.Text = string.Empty;
	}

	private void Save_Click(object sender, RoutedEventArgs e)
	{
		if (!HotkeyGesture.TryParse(HotkeyBox.Text, out ParsedHotkey _, out string error))
		{
			ShowError(error ?? "快捷键无效");
			return;
		}
		if (!HotkeyGesture.TryParse(ResultHotkeyBox.Text, out ParsedHotkey _, out string? resultHotkeyError))
		{
			ShowError("显示翻译结果的快捷键无效：" + (resultHotkeyError ?? "无法识别"));
			return;
		}
		if (string.Equals(HotkeyBox.Text.Trim(), ResultHotkeyBox.Text.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			ShowError("两个热键不能用同一个组合");
			return;
		}
		if (!int.TryParse(HistoryLimitBox.Text.Trim(), out var result) || result < 10 || result > 500)
		{
			ShowError("最近记录上限需在 10 到 500 之间");
			return;
		}
		if (!int.TryParse(HistoryDaysBox.Text.Trim(), out var result2) || result2 < 1 || result2 > 3650)
		{
			ShowError("保留天数需在 1 到 3650 之间");
			return;
		}
		string text = (ProviderCombo.SelectedValue as string) ?? "mymemory";
		string text2 = EndpointBox.Text.Trim();
		string text3 = ApiKeyBox.Text.Trim();
		bool flag = OnlineCheck.IsChecked == true && LocalOnlyCheck.IsChecked != true;
		if ((string.Equals(text, "libretranslate", StringComparison.OrdinalIgnoreCase) & flag) && text2.Length == 0)
		{
			ShowError("使用 LibreTranslate 时必须填写地址");
			return;
		}
		if ((string.Equals(text, "deepl", StringComparison.OrdinalIgnoreCase) & flag) && text3.Length == 0)
		{
			ShowError("使用 DeepL 时必须填写 API Key（免费版密钥通常以 :fx 结尾）");
			return;
		}
		AppSettings appSettings = App.Current.Settings.Clone();
		appSettings.Hotkey = HotkeyBox.Text.Trim();
		appSettings.ResultHotkey = ResultHotkeyBox.Text.Trim();
		AppSettings appSettings2 = appSettings;
		string theme;
		if (ThemeCombo.SelectedIndex == 1)
		{
			theme = "Black";
		}
		else
		{
			theme = ((ThemeCombo.SelectedIndex == 2) ? "Auto" : "White");
		}
		appSettings2.Theme = theme;
		appSettings.SourceLanguage = (SourceLangCombo.SelectedItem as LanguageInfo)?.Code ?? "auto";
		appSettings.TargetLanguage = (TargetLangCombo.SelectedItem as LanguageInfo)?.Code ?? Languages.Chinese.Code;
		appSettings.OnlineEnabled = OnlineCheck.IsChecked == true;
		appSettings.OnlineProvider = text;
		appSettings.LibreTranslateEndpoint = text2;
		if (string.Equals(text, "deepl", StringComparison.OrdinalIgnoreCase))
		{
			appSettings.DeepLApiKey = text3;
		}
		else if (string.Equals(text, "libretranslate", StringComparison.OrdinalIgnoreCase))
		{
			appSettings.LibreTranslateApiKey = text3;
		}
		appSettings.LocalOnly = LocalOnlyCheck.IsChecked == true;
		appSettings.HistoryEnabled = HistoryCheck.IsChecked == true;
		appSettings.HistoryLimit = result;
		appSettings.HistoryDays = result2;
		appSettings.ThumbnailsEnabled = ThumbnailCheck.IsChecked == true;
		appSettings.KeepOriginalImage = OriginalCheck.IsChecked == true;
		appSettings.StartWithWindows = StartupCheck.IsChecked == true;
		appSettings.ResultFontSize = ResultFontSlider.Value;
		appSettings.ResultOpacity = ResultOpacitySlider.Value;
		appSettings.CacheEnabled = CacheEnabledCheck.IsChecked == true;
		appSettings.CacheMaxEntries = int.TryParse((CacheLimitCombo.SelectedItem as ComboBoxItem)?.Tag as string, out var cacheLimit)
			? cacheLimit
			: 1000;
		appSettings.OcrQuality = (OcrQualityCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Balanced";
		App.Current.ApplySettings(appSettings);
		StartupService.SetEnabled(appSettings.StartWithWindows);
		if (!App.Current.Hotkey.IsRegistered)
		{
			ShowError("设置已保存，但框选热键注册失败：" + App.Current.Hotkey.LastError);
			return;
		}
		if (!App.Current.Hotkey.IsResultRegistered)
		{
			ShowError("设置已保存，但「显示翻译结果」的热键注册失败：" + App.Current.Hotkey.LastResultError + "。可以换一个组合键。");
			return;
		}
		Hide();
	}

	private async void TestOnline_Click(object sender, RoutedEventArgs e)
	{
		string provider = (ProviderCombo.SelectedValue as string) ?? "mymemory";
		string libreEndpoint = EndpointBox.Text.Trim();
		string text = ApiKeyBox.Text.Trim();
		TestOnlineText.Text = "测试中…";
		TestOnlineButton.IsEnabled = false;
		try
		{
			string text2 = await App.Current.Translations.TestOnlineAsync(provider, text, libreEndpoint, text, App.Current.Settings.OnlineTimeoutSeconds);
			TestOnlineText.Text = "连接成功：" + text2;
		}
		catch (Exception ex)
		{
			string text3 = ex.Message;
			if (text3.Length > 120)
			{
				text3 = text3.Substring(0, 120) + "…";
			}
			TestOnlineText.Text = "测试失败：" + text3;
		}
		finally
		{
			TestOnlineButton.IsEnabled = OnlineCheck.IsChecked == true && LocalOnlyCheck.IsChecked != true;
		}
	}

	private void ShowError(string message)
	{
		ErrorText.Text = message;
		DataStatusText.Text = string.Empty;
	}

	private void ShowStatus(string message)
	{
		ErrorText.Text = string.Empty;
		DataStatusText.Text = message;
	}

	private void OpenGlossary_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			var window = new GlossaryWindow
			{
				Owner = this
			};
			window.ShowDialog();
			GlossaryStatusText.Text = $"已加载 {App.Current.Translations.Glossary.Count} 条术语";
			ShowStatus("术语表已更新。");
		}
		catch (Exception ex)
		{
			ShowError("无法打开术语表：" + ex.Message);
		}
	}

	private void DownloadModels_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			new ModelDownloadWindow { Owner = this }.ShowDialog();
		}
		catch (Exception ex)
		{
			ShowError("无法打开下载窗口：" + ex.Message);
		}
	}

	private async void ClearCache_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			int count = await App.Current.Translations.Cache.ClearAsync();
			ShowStatus($"已清除 {count} 条翻译缓存。");
			await RefreshStatsAsync();
		}
		catch (Exception ex)
		{
			ShowError("清除缓存失败：" + ex.Message);
		}
	}

	private async void ClearHistoryCache_Click(object sender, RoutedEventArgs e)
	{
		if (MessageBox.Show(this, "清除全部历史记录和翻译缓存？此操作不可撤销，术语表会保留。", "框译", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
		{
			return;
		}

		try
		{
			await App.Current.HistoryStore.ClearAsync(includeFavorites: true);
			var count = await App.Current.Translations.Cache.ClearAsync();
			ShowStatus($"已清除历史记录和 {count} 条缓存。");
			await RefreshStatsAsync();
		}
		catch (Exception ex)
		{
			ShowError("清理失败：" + ex.Message);
		}
	}

	private async void ClearAllLocalData_Click(object sender, RoutedEventArgs e)
	{
		if (MessageBox.Show(this, "清除历史、缓存和术语表？设置与 API Key 会保留。此操作不可撤销。", "框译", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
		{
			return;
		}

		try
		{
			await App.Current.HistoryStore.ClearAsync(includeFavorites: true);
			var count = await App.Current.Translations.Cache.ClearAsync();
			App.Current.Translations.Glossary.WriteRaw("# 框译术语表\n# 每行：源语言>目标语言 原文=译文\n");
			GlossaryStatusText.Text = "已加载 0 条术语";
			ShowStatus($"已清除历史、{count} 条缓存和术语表。");
			await RefreshStatsAsync();
		}
		catch (Exception ex)
		{
			ShowError("清理失败：" + ex.Message);
		}
	}

	private void ExportSettings_Click(object sender, RoutedEventArgs e)
	{
		var dialog = new Microsoft.Win32.SaveFileDialog
		{
			Title = "导出框译设置",
			Filter = "JSON 文件|*.json|所有文件|*.*",
			FileName = "kuangyi-settings.json",
			AddExtension = true,
			DefaultExt = ".json"
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}

		try
		{
			File.Copy(AppPaths.SettingsFile, dialog.FileName, overwrite: true);
			ShowStatus("设置已导出：" + dialog.FileName);
		}
		catch (Exception ex)
		{
			ShowError("导出失败：" + ex.Message);
		}
	}

	private void ExportDiagnostics_Click(object sender, RoutedEventArgs e)
	{
		var dialog = new Microsoft.Win32.SaveFileDialog
		{
			Title = "导出诊断包",
			Filter = "压缩包|*.zip|所有文件|*.*",
			FileName = "kuangyi-diagnostics-" + KuangYi.Core.BuildVersion.Number + "-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip",
			AddExtension = true,
			DefaultExt = ".zip"
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}

		try
		{
			DiagnosticsService.Create(dialog.FileName);
			ShowStatus("诊断包已导出：" + dialog.FileName);
		}
		catch (Exception ex)
		{
			AppLog.Error("export diagnostics failed", ex);
			ShowError("导出失败：" + ex.Message);
		}
	}

	private void ImportSettings_Click(object sender, RoutedEventArgs e)
	{		var dialog = new Microsoft.Win32.OpenFileDialog
		{
			Title = "导入框译设置",
			Filter = "JSON 文件|*.json|所有文件|*.*",
			CheckFileExists = true
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}

		try
		{
			var imported = new SettingsService(dialog.FileName).Load();
			App.Current.ApplySettings(imported);
			StartupService.SetEnabled(imported.StartWithWindows);
			Reload();
			ShowStatus("设置已导入并应用。");
		}
		catch (Exception ex)
		{
			ShowError("导入失败：" + ex.Message);
		}
	}

	private void BackupGlossary_Click(object sender, RoutedEventArgs e)
	{
		var dialog = new Microsoft.Win32.SaveFileDialog
		{
			Title = "备份术语表",
			Filter = "文本文件|*.txt|所有文件|*.*",
			FileName = "glossary-backup.txt",
			AddExtension = true,
			DefaultExt = ".txt"
		};
		if (dialog.ShowDialog(this) != true)
		{
			return;
		}

		try
		{
			File.Copy(App.Current.Translations.Glossary.FilePath, dialog.FileName, overwrite: true);
			ShowStatus("术语表已备份：" + dialog.FileName);
		}
		catch (Exception ex)
		{
			ShowError("备份失败：" + ex.Message);
		}
	}

	private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = AppPaths.Root,
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowError("无法打开目录：" + ex.Message);
		}
	}

	private void InstallOcrPack_Click(object sender, RoutedEventArgs e)
	{
		OpenLanguageSettings_Click(sender, e);
		ShowError("在“语言和区域”里给日语/韩语/俄语安装“光学字符识别”，装完重启框译。");
	}

	private void OpenDeepLTutorial_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = Path.Combine(AppContext.BaseDirectory, "DeepL注册及使用教程.txt");
			if (!File.Exists(text))
			{
				ShowError("未找到 DeepL 教程文件：" + text);
				return;
			}
			Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowError("无法打开 DeepL 教程：" + ex.Message);
		}
	}

	private void OpenLibreTutorial_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = Path.Combine(AppContext.BaseDirectory, "LibreTranslate自建教程.txt");
			if (!File.Exists(text))
			{
				ShowError("未找到 LibreTranslate 教程文件：" + text);
				return;
			}
			Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowError("无法打开 LibreTranslate 教程：" + ex.Message);
		}
	}

	private void OpenDisclaimer_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			string text = Path.Combine(AppContext.BaseDirectory, "免责声明.txt");
			if (!File.Exists(text))
			{
				ShowError("未找到免责声明文件：" + text);
				return;
			}
			Process.Start(new ProcessStartInfo(text)
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowError("无法打开免责声明：" + ex.Message);
		}
	}

	private void OpenLanguageSettings_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = "ms-settings:regionlanguage",
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			ShowError("无法打开系统语言设置：" + ex.Message);
		}
	}

	private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.ButtonState != MouseButtonState.Pressed || IsInteractiveSource(e.OriginalSource))
		{
			return;
		}
		try
		{
			DragMove();
		}
		catch (InvalidOperationException)
		{
		}
	}

	private static bool IsInteractiveSource(object? source)
	{
		DependencyObject dependencyObject = source as DependencyObject;
		while (dependencyObject != null && !(dependencyObject is Window))
		{
			if (dependencyObject is ButtonBase || dependencyObject is ComboBox || dependencyObject is TextBox)
			{
				return true;
			}
			dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
		}
		return false;
	}

	private void Cancel_Click(object sender, RoutedEventArgs e)
	{
		Hide();
	}

	private void OnClosing(object? sender, CancelEventArgs e)
	{
		if (!_forceClose)
		{
			e.Cancel = true;
			Hide();
		}
	}
}
