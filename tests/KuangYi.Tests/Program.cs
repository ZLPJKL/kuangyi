using System.Text;
using KuangYi.Core.Models;
using KuangYi.Core.Services;
using KuangYi.Core.Services.Translation;

var root = Path.Combine(Environment.CurrentDirectory, "artifacts", "selftest", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);

var failures = new List<string>();
var passed = 0;

void Check(string name, bool condition, string? details = null)
{
    if (condition)
    {
        passed++;
        Console.WriteLine($"  ok   {name}");
    }
    else
    {
        failures.Add(details is null ? name : $"{name} :: {details}");
        Console.WriteLine($"  FAIL {name} {details}");
    }
}

void Section(string name) => Console.WriteLine(Environment.NewLine + "[" + name + "]");

Section("LanguageDetector");
Check("中文", LanguageDetector.Detect("今天天气不错，我们去公园散步。").Language.Code == "zh");
Check("日语", LanguageDetector.Detect("これは日本語のテストです。").Language.Code == "ja");
Check("韩语", LanguageDetector.Detect("한국어 문장을 인식합니다.").Language.Code == "ko");
Check("俄语", LanguageDetector.Detect("Это тестовое предложение на русском.").Language.Code == "ru");
Check("英语", LanguageDetector.Detect("This is an English sentence for testing.").Language.Code == "en");
var kanjiOnly = LanguageDetector.Detect("東京都");
Check("纯汉字回落中文且低置信", kanjiOnly.Language.Code == "zh" && !kanjiOnly.IsConfident);
Check("含假名判为日语", LanguageDetector.Detect("東京で会議があります").Language.Code == "ja");
Check("空文本为未知", LanguageDetector.Detect("   ").Language.Code == Languages.Auto);

Section("SettingsService");
var settingsPath = Path.Combine(root, "settings.json");
var settingsService = new SettingsService(settingsPath);
var defaults = settingsService.Load();
Check("默认热键 F2", defaults.Hotkey == "F2");
Check("默认结果热键 Alt+Q（两键，单手可按）", defaults.ResultHotkey == "Alt+Q", defaults.ResultHotkey);
Check("默认纯白主题", defaults.Theme == "White");
Check("默认历史 50/30", defaults.HistoryLimit == 50 && defaults.HistoryDays == 30);
Check("收藏上限 50", defaults.FavoriteLimit == 50);
Check("在线默认关闭", !defaults.OnlineEnabled);

defaults.Hotkey = "Ctrl+Alt+T";
defaults.Theme = "Black";
defaults.OnlineEnabled = true;
settingsService.Save(defaults);
var reloaded = new SettingsService(settingsPath).Load();
Check("设置往返", reloaded.Hotkey == "Ctrl+Alt+T" && reloaded.Theme == "Black" && reloaded.OnlineEnabled);

var clamped = SettingsService.Normalize(new AppSettings { HistoryLimit = 99999, HistoryDays = 0, FavoriteLimit = 500 });
Check("历史上限夹取", clamped.HistoryLimit is >= 10 and <= 500);
Check("天数夹取", clamped.HistoryDays >= 1);
Check("收藏上限不超过 50", clamped.FavoriteLimit == 50);

// 旧默认值只迁移一次（按 schemaVersion），之后用户自己选的组合必须原样保留
var legacySettings = Path.Combine(root, "settings-legacy.json");
File.WriteAllText(legacySettings, "{\"schemaVersion\":1,\"resultHotkey\":\"Ctrl+Alt+R\"}");
Check("旧版本存档里的 Ctrl+Alt+R 迁移到 Alt+Q",
    new SettingsService(legacySettings).Load().ResultHotkey == "Alt+Q");

var customSettings = Path.Combine(root, "settings-custom.json");
File.WriteAllText(customSettings, "{\"schemaVersion\":2,\"resultHotkey\":\"Alt+R\"}");
Check("迁移过后的 Alt+R 不会被改回去",
    new SettingsService(customSettings).Load().ResultHotkey == "Alt+R");
Check("Normalize 不再篡改明确的组合",
    SettingsService.Normalize(new AppSettings { ResultHotkey = "Ctrl+Alt+R" }).ResultHotkey == "Ctrl+Alt+R");
Check("自定义结果热键保持不变",
    SettingsService.Normalize(new AppSettings { ResultHotkey = "Ctrl+Shift+F9" }).ResultHotkey == "Ctrl+Shift+F9");
Check("空结果热键回落 Alt+Q",
    SettingsService.Normalize(new AppSettings { ResultHotkey = "  " }).ResultHotkey == "Alt+Q");

var brokenPath = Path.Combine(root, "broken.json");
File.WriteAllText(brokenPath, "{ not json");
Check("损坏配置回落默认", new SettingsService(brokenPath).Load().Hotkey == "F2");

Section("HistoryService");
var history = new HistoryService(Path.Combine(root, "history.db"), Path.Combine(root, "thumbs"));
var options = new HistoryOptions(NonFavoriteLimit: 3, Days: 30, FavoriteLimit: 2);

for (var i = 0; i < 5; i++)
{
    await history.AddAsync(NewEntry($"text-{i}", DateTimeOffset.UtcNow.AddMinutes(i)), options);
}

var recent = await history.GetRecentAsync();
Check("超出上限淘汰最旧", recent.Count == 3 && recent[0].SourceText == "text-4", string.Join(",", recent.Select(e => e.SourceText)));

await history.AddAsync(NewEntry("stale", DateTimeOffset.UtcNow.AddDays(-31)), options);
recent = await history.GetRecentAsync();
Check("过期条目被清理", recent.All(e => e.SourceText != "stale"));

var keepId = await history.AddAsync(NewEntry("keep-me", DateTimeOffset.UtcNow.AddMinutes(10)), options);
Check("收藏成功", await history.ToggleFavoriteAsync(keepId, options) == FavoriteToggleResult.Ok);
for (var i = 0; i < 4; i++)
{
    await history.AddAsync(NewEntry($"plain-{i}", DateTimeOffset.UtcNow.AddMinutes(i)), options);
}

var favorites = await history.GetFavoritesAsync();
Check("收藏不受最近上限淘汰", favorites.Count == 1 && favorites[0].SourceText == "keep-me");

var favA = await history.AddAsync(NewEntry("fav-a", DateTimeOffset.UtcNow.AddMinutes(20)), options);
var favB = await history.AddAsync(NewEntry("fav-b", DateTimeOffset.UtcNow.AddMinutes(21)), options);
Check("收藏 A 成功", await history.ToggleFavoriteAsync(favA, options) == FavoriteToggleResult.Ok);
Check("收藏上限触发", await history.ToggleFavoriteAsync(favB, options) == FavoriteToggleResult.LimitReached);

await history.ToggleFavoriteAsync(keepId, options);
recent = await history.GetRecentAsync();
Check("取消收藏回到最近", recent.Any(e => e.SourceText == "keep-me"));

await history.AddAsync(new HistoryEntry
{
    SourceText = "good morning",
    TargetText = "早上好",
    SourceLang = "en",
    TargetLang = "zh",
    Provider = "selftest",
    CreatedAt = DateTimeOffset.UtcNow.AddMinutes(30),
}, options);
Check("按译文搜索", (await history.SearchAsync("早上", false)).Count == 1);
Check("按原文搜索（大小写不敏感）", (await history.SearchAsync("GOOD", false)).Count == 1);

var exportPath = Path.Combine(root, "export.csv");
var exported = await history.ExportCsvAsync(exportPath, favoritesOnly: false);
Check("导出 CSV", exported > 0 && File.ReadAllText(exportPath).Contains("good morning"));

var filteredPath = Path.Combine(root, "export-filtered.csv");
var filteredCount = await history.ExportCsvAsync(filteredPath, favoritesOnly: false, query: "早上");
var filteredText = File.ReadAllText(filteredPath);
Check("导出遵守搜索词", filteredCount == 1 && filteredText.Contains("good morning") && !filteredText.Contains("plain-"),
    $"count={filteredCount}");

await history.ClearAsync(includeFavorites: false);
var stats = await history.GetStatsAsync();
Check("清空最近保留收藏", stats.RecentCount == 0 && stats.FavoriteCount == 1, $"recent={stats.RecentCount} fav={stats.FavoriteCount}");
await history.ClearAsync(includeFavorites: true);
stats = await history.GetStatsAsync();
Check("清空全部", stats.Total == 0);

Section("History thumbnails");
var thumbDir = Path.Combine(root, "thumbs2");
var history2 = new HistoryService(Path.Combine(root, "history2.db"), thumbDir);
var tight = new HistoryOptions(NonFavoriteLimit: 1, Days: 30, FavoriteLimit: 50);
var thumbFile = Path.Combine(thumbDir, "thumb.png");
await File.WriteAllBytesAsync(thumbFile, new byte[] { 1, 2, 3 });
await history2.AddAsync(new HistoryEntry
{
    SourceText = "with-thumb",
    TargetText = "带图",
    SourceLang = "en",
    TargetLang = "zh",
    Provider = "selftest",
    ThumbPath = thumbFile,
    CreatedAt = DateTimeOffset.UtcNow,
}, tight);
await history2.AddAsync(NewEntry("newer", DateTimeOffset.UtcNow.AddMinutes(1)), tight);
Check("淘汰时删除缩略图文件", !File.Exists(thumbFile));

Section("TranslationPipeline");
var pipeline = new TranslationPipeline(new ITranslationProvider[]
{
    new FakeProvider("bad", "坏源", _ => throw new InvalidOperationException("boom")),
    new FakeProvider("good", "好源", _ => new TranslationResult("你好", "good", "好源", false)),
});
var outcome = await pipeline.TranslateAsync(new TranslationRequest("hello", "en", "zh"));
Check("失败后降级到下一源", outcome.Success && outcome.Result!.Text == "你好" && outcome.Attempts.Count == 2);
Check("首个来源记录为失败", !outcome.Attempts[0].Success);

var allBad = new TranslationPipeline(new ITranslationProvider[]
{
    new FakeProvider("a", "甲", _ => throw new InvalidOperationException("网络错误")),
    new FakeProvider("b", "乙", _ => null),
});
var failed = await allBad.TranslateAsync(new TranslationRequest("hello", "en", "zh"));
Check("全部失败给出汇总", !failed.Success && failed.SummaryError!.Contains("网络错误") && failed.SummaryError.Contains("未返回结果"));

var same = await new TranslationPipeline(Array.Empty<ITranslationProvider>())
    .TranslateAsync(new TranslationRequest("hello", "en", "en"));
Check("同语言直接返回", same.Success && same.Result!.Text == "hello");

var blank = await new TranslationPipeline(Array.Empty<ITranslationProvider>())
    .TranslateAsync(new TranslationRequest("   ", "en", "zh"));
Check("空文本拒绝", !blank.Success);

Section("TextChunker");
var longText = string.Concat(Enumerable.Repeat("这是一句用于测试的中文。", 60));
var chunks = TextChunker.SplitByUtf8Bytes(longText, 450);
Check("长文本分块", chunks.Count > 1);
Check("每块不超过 450 字节", chunks.All(c => Encoding.UTF8.GetByteCount(c) <= 450));
Check("分块后内容无损", string.Concat(chunks) == longText);

Section("Glossary");
var glossaryPath = Path.Combine(root, "glossary.txt");
File.WriteAllText(glossaryPath, """
    # test glossary
    en>zh Account=账户
    en>zh API=接口
    ja>zh 読書=阅读
    zh>en 账户=Account
    malformed line
    """, new UTF8Encoding(false));
var glossary = new GlossaryService(glossaryPath);
Check("术语表加载条数", glossary.Count == 4);

var glossaryApp = glossary.Prepare("CAPITAL account API", "en", "zh");
Check("英文单词边界不误替换 CAPITAL", glossaryApp.Text.Contains("CAPITAL"));
Check("英文术语匹配 account", glossaryApp.Text.Contains("[[G1]]"));
Check("英文术语匹配 API", glossaryApp.Text.Contains("[[G2]]"));
Check("术语表方向过滤", !glossary.Prepare("読書", "en", "zh").Text.Contains("[[G"));
Check("CJK 术语直接匹配", glossary.Prepare("账户余额", "zh", "en").Text.Contains("[[G1]]"));
Check("术语占位符还原", glossary.Restore("[[G1]] [[G2]]", glossaryApp.Replacements) == "账户 接口");

Section("TranslationCache");
var cachePath = Path.Combine(root, "translation-cache.db");
var cache = new TranslationCache(cachePath);
var cacheKey = TranslationCache.CreateKey("Account", "en", "zh", "offline", "v1");
var miss = await cache.TryGetAsync(cacheKey, CancellationToken.None);
Check("缓存初始未命中", miss == null);
await cache.StoreAsync(cacheKey, "Account", new TranslationResult("账户", "offline", "离线模型", true), CancellationToken.None);
var hit = await cache.TryGetAsync(cacheKey, CancellationToken.None);
Check("缓存命中并返回译文", hit?.Text == "账户" && hit.IsOffline);
Check("缓存计数", await cache.CountAsync() == 1);
Check("缓存键随服务模式变化", TranslationCache.CreateKey("Account", "en", "zh", "deepl", "v1") != cacheKey);
Check("缓存键随术语表版本变化", TranslationCache.CreateKey("Account", "en", "zh", "offline", "v2") != cacheKey);
Check("清空缓存", await cache.ClearAsync() == 1);
Check("清空后未命中", await cache.TryGetAsync(cacheKey, CancellationToken.None) == null);

var maxCache = new TranslationCache(Path.Combine(root, "translation-cache-max.db"))
{
    MaxEntries = 2
};
for (var i = 0; i < 3; i++)
{
    var key = TranslationCache.CreateKey($"max-{i}", "en", "zh", "offline", "v1");
    await maxCache.StoreAsync(key, $"max-{i}", new TranslationResult($"译文{i}", "offline", "离线模型", true), CancellationToken.None);
}
Check("缓存按上限淘汰", await maxCache.CountAsync() == 2);

var csvPath = Path.Combine(root, "glossary-export.csv");
glossary.ExportCsv(csvPath);
var importedGlossaryPath = Path.Combine(root, "glossary-imported.txt");
var importedGlossary = new GlossaryService(importedGlossaryPath);
importedGlossary.ImportCsv(csvPath);
Check("术语表 CSV 导入导出", importedGlossary.Count == 4);
Check("CSV 导入后仍可按方向匹配", importedGlossary.Prepare("This API works", "en", "zh").Text.Contains("[[G"));

Check("缓存指纹稳定", TranslationCache.ComputeFingerprint("1.0.3", Path.Combine(root, "no-models"))
    == TranslationCache.ComputeFingerprint("1.0.3", Path.Combine(root, "no-models")));
Check("缓存指纹随应用版本变化", TranslationCache.ComputeFingerprint("1.0.3", Path.Combine(root, "no-models"))
    != TranslationCache.ComputeFingerprint("1.0.4", Path.Combine(root, "no-models")));

Section("TextFormatter");
Check("中文 OCR 换行合并", TextFormatter.Reflow("这是第一行\n这是第二行", "zh") == "这是第一行这是第二行");
Check("英文换行合并带空格", TextFormatter.Reflow("Hello\nworld", "en") == "Hello world");
Check("俄语换行合并带空格", TextFormatter.Reflow("Привет\nмир", "ru") == "Привет мир");
Check("保留段落空行", TextFormatter.Reflow("第一段\n\n第二段", "zh") == "第一段\n\n第二段");
Check("保留列表行", TextFormatter.Reflow("• 第一项\n• 第二项", "zh").Contains('\n'));
Check("长文正文合并为连续段落",
    TextFormatter.Reflow("标题\n\n第一段被拆成了\n两行。\n\n第二段也继续\n往下写。", "zh")
    == "标题\n\n第一段被拆成了两行。第二段也继续往下写。");
Check("长文标题和正文分开",
    TextFormatter.Reflow("日本語\n\n題目：未来に向けた協力\n\n現代世界において、\n各国は特色を持つ。", "ja")
    == "日本語\n\n題目：未来に向けた協力\n\n現代世界において、各国は特色を持つ。");

Section("OcrTextNormalizer");
Check("中文去词间空格", OcrTextNormalizer.RemoveCjkSpaces("你 好 世 界") == "你好世界");
Check("中文标点前后不加空格", OcrTextNormalizer.RemoveCjkSpaces("框 选，翻 译。") == "框选，翻译。");
Check("英文空格保留", OcrTextNormalizer.RemoveCjkSpaces("Hello world") == "Hello world");
Check("中英混排只去汉字间空格", OcrTextNormalizer.RemoveCjkSpaces("你 好 Hello 世 界") == "你好 Hello 世界");
Check("CleanLine 对英文原样返回", OcrTextNormalizer.CleanLine("你 好", "en") == "你 好");
Check("CleanLine 中文生效", OcrTextNormalizer.CleanLine("你 好", "zh") == "你好");
Check("CleanLine 日文生效", OcrTextNormalizer.CleanLine("こ ん に ち は", "ja") == "こんにちは");
Check("JoinLines 英文补空格", OcrTextNormalizer.JoinLines(new[] { "Hello", "world" }) == "Hello world");
Check("JoinLines 中文不补空格", OcrTextNormalizer.JoinLines(new[] { "这是", "两行" }) == "这是两行");
Check("JoinLines 中文标点后不补空格", OcrTextNormalizer.JoinLines(new[] { "你好。", "再见" }) == "你好。再见");
Check("NeedsSpace 两侧都是字母", OcrTextNormalizer.NeedsSpace('a', 'b'));
Check("NeedsSpace 汉字之间不补", !OcrTextNormalizer.NeedsSpace('中', '文'));
Check("IsCjk 假名与汉字", OcrTextNormalizer.IsCjk('あ') && OcrTextNormalizer.IsCjk('中'));
Check("IsCjk 拉丁字母不算", !OcrTextNormalizer.IsCjk('A'));

var scriptCounts = OcrTextNormalizer.ScriptCounts.Analyze("中文abc Привет 123");
Check("脚本统计-汉字 2", scriptCounts.Han == 2, scriptCounts.ToString());
Check("脚本统计-拉丁 3", scriptCounts.Latin == 3, scriptCounts.ToString());
Check("脚本统计-西里尔 6", scriptCounts.Cyrillic == 6, scriptCounts.ToString());
Check("脚本统计-数字与空格不计入其他", scriptCounts.Other == 0, scriptCounts.ToString());

Console.WriteLine();
Console.WriteLine($"passed={passed} failed={failures.Count}");
if (failures.Count > 0)
{
    foreach (var failure in failures)
    {
        Console.WriteLine("FAILED: " + failure);
    }

    return 1;
}

return 0;

static HistoryEntry NewEntry(string text, DateTimeOffset createdAt) => new()
{
    SourceText = text,
    TargetText = "译-" + text,
    SourceLang = "en",
    TargetLang = "zh",
    Provider = "selftest",
    CreatedAt = createdAt,
};

internal sealed class FakeProvider : ITranslationProvider
{
    private readonly Func<TranslationRequest, TranslationResult?> _handler;

    public FakeProvider(string id, string name, Func<TranslationRequest, TranslationResult?> handler)
    {
        Id = id;
        Name = name;
        _handler = handler;
    }

    public string Id { get; }

    public string Name { get; }

    public Task<TranslationResult?> TranslateAsync(TranslationRequest request, CancellationToken ct)
        => Task.FromResult(_handler(request));
}
