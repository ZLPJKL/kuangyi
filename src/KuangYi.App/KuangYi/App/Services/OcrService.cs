using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KuangYi.Core.Services;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace KuangYi.App.Services;

public sealed class OcrService
{

	public IReadOnlyList<string> AvailableLanguageTags => OcrEngine.AvailableRecognizerLanguages.Select((Language l) => l.LanguageTag).ToList();

	public bool HasAnyRecognizer => OcrEngine.AvailableRecognizerLanguages.Count > 0;

	public bool IsLanguageInstalled(string? code)
	{
		if (string.IsNullOrEmpty(code))
		{
			return false;
		}
		string tag = NormalizeTag(code);
		return OcrEngine.AvailableRecognizerLanguages.Any((Language l) => TagMatches(l.LanguageTag, tag));
	}

	public async Task<OcrOutput> RecognizeAsync(BitmapSource image, string? preferredLanguageCode, CancellationToken ct)
	{
		return await RecognizeAsync(image, preferredLanguageCode, "Balanced", ct);
	}

	public async Task<OcrOutput> RecognizeAsync(BitmapSource image, string? preferredLanguageCode, string? quality, CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		string preferred = (string.IsNullOrWhiteSpace(preferredLanguageCode) ? null : preferredLanguageCode);
		if (preferred != null && !IsLanguageInstalled(preferred))
		{
			throw new OcrLanguageUnavailableException(preferred);
		}

		string mode = (quality ?? "Balanced").Trim().ToLowerInvariant();
		bool fast = mode == "fast";
		bool high = mode == "high";
		BitmapSource bitmapSource = Prepare(image, high);
		List<BitmapSource> list = new List<BitmapSource> { bitmapSource };
		BitmapSource? inverted = null;
		if (NeedsInvertedCopy(bitmapSource))
		{
			inverted = Invert(bitmapSource);
			list.Add(inverted);
		}
		if (!fast && NeedsContrastVariant(bitmapSource))
		{
			BitmapSource enhanced = EnhanceContrast(inverted ?? bitmapSource);
			if (!ReferenceEquals(enhanced, bitmapSource))
			{
				list.Add(enhanced);
			}
			if (high && inverted != null)
			{
				BitmapSource enhancedNormal = EnhanceContrast(bitmapSource);
				if (!ReferenceEquals(enhancedNormal, bitmapSource)
					&& !ReferenceEquals(enhancedNormal, enhanced))
				{
					list.Add(enhancedNormal);
				}
			}
		}
		if (high)
		{
			list.Add(Binarize(inverted ?? bitmapSource));
			if (NeedsVerticalVariant(bitmapSource, preferred))
			{
				list.Add(Rotate(bitmapSource, 90));
				list.Add(Rotate(bitmapSource, 270));
			}
		}
		List<(OcrEngine Engine, string Tag)> engines = CreateEngines(preferred);
		OcrOutput best = null;
		double bestScore = double.NegativeInfinity;
		List<Candidate> currentCandidates = new List<Candidate>();
		List<Candidate>? bestCandidates = null;
		for (int variant = 0; variant < list.Count; variant++)
		{
			currentCandidates.Clear();
			bool improved = false;
			BitmapSource item = list[variant];
			using SoftwareBitmap softwareBitmap = ToSoftwareBitmap(item);
			IEnumerable<(OcrEngine Engine, string Tag)> variantEngines = ((variant == 0 || best == null) ? engines : engines.Where((e) => string.Equals(e.Tag, best.LanguageTag, StringComparison.OrdinalIgnoreCase)));
			foreach (var item2 in variantEngines)
			{
				var (ocrEngine, tag) = item2;
				ct.ThrowIfCancellationRequested();
				OcrResult ocrResult;
				try
				{
					ocrResult = await ocrEngine.RecognizeAsync(softwareBitmap);
				}
				catch (Exception)
				{
					continue;
				}
				string code = CodeOf(tag);
				List<string> lines = (from l in ocrResult.Lines
					select OcrTextNormalizer.CleanLine(l.Text.Trim(), code) into l
					where l.Length > 0
					select l).ToList();
				List<string> list2 = BuildParagraphs(ocrResult.Lines, code);
				string text = string.Join("\n\n", list2).Trim();
				if (text.Length != 0)
				{
					double score = Score(text, tag).Value;
					currentCandidates.Add(new Candidate(tag, BuildLineOptions(ocrResult, code), score));
					OcrOutput ocrOutput = new OcrOutput(text, tag, lines, list2, ConfidenceFromScore(score));
					if (score > bestScore)
					{
						bestScore = score;
						best = ocrOutput;
						improved = true;
					}
				}
			}
			if (improved)
			{
				bestCandidates = new List<Candidate>(currentCandidates);
			}
		}
		if (best == null)
		{
			return new OcrOutput(string.Empty, preferred ?? string.Empty, Array.Empty<string>());
		}
		if (bestCandidates != null)
		{
			OcrOutput? merged = MergeMixedScript(bestCandidates, best);
			if (merged != null)
			{
				return merged;
			}
		}
		return best;
	}

	private static SoftwareBitmap ToSoftwareBitmap(BitmapSource image)
	{
		BitmapSource source = image;
		if (source.Format != PixelFormats.Pbgra32)
		{
			source = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0.0);
		}
		int stride = source.PixelWidth * 4;
		byte[] pixels = new byte[stride * source.PixelHeight];
		source.CopyPixels(pixels, stride, 0);
		return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, source.PixelWidth, source.PixelHeight, BitmapAlphaMode.Premultiplied);
	}

	private static bool NeedsInvertedCopy(BitmapSource image)
	{
		try
		{
			FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
			int num = formatConvertedBitmap.PixelWidth * 4;
			byte[] array = new byte[num * formatConvertedBitmap.PixelHeight];
			formatConvertedBitmap.CopyPixels(array, num, 0);
			long num2 = 0L;
			long num3 = 0L;
			for (int i = 0; i + 3 < array.Length; i += 16)
			{
				byte b = array[i];
				byte b2 = array[i + 1];
				int num4 = (array[i + 2] * 299 + b2 * 587 + b * 114) / 1000;
				num3++;
				if (num4 < 110)
				{
					num2++;
				}
			}
			return num3 > 0 && num2 * 100 / num3 > 32;
		}
		catch
		{
			return false;
		}
	}

	private static bool NeedsContrastVariant(BitmapSource image)
	{
		try
		{
			FormatConvertedBitmap converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
			int stride = converted.PixelWidth * 4;
			byte[] pixels = new byte[stride * converted.PixelHeight];
			converted.CopyPixels(pixels, stride, 0);

			int min = 255;
			int max = 0;
			long sum = 0;
			long sumSquares = 0;
			long sampled = 0;
			for (int i = 0; i + 3 < pixels.Length; i += 16)
			{
				int luminance = (pixels[i + 2] * 299 + pixels[i + 1] * 587 + pixels[i] * 114) / 1000;
				min = Math.Min(min, luminance);
				max = Math.Max(max, luminance);
				sum += luminance;
				sumSquares += luminance * luminance;
				sampled++;
			}

			if (sampled == 0)
			{
				return false;
			}

			double mean = (double)sum / sampled;
			double variance = (double)sumSquares / sampled - mean * mean;
			return max - min < 90 || variance < 900;
		}
		catch
		{
			return false;
		}
	}

	private static BitmapSource EnhanceContrast(BitmapSource image)
	{
		FormatConvertedBitmap converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
		int stride = converted.PixelWidth * 4;
		byte[] pixels = new byte[stride * converted.PixelHeight];
		converted.CopyPixels(pixels, stride, 0);

		int min = 255;
		int max = 0;
		for (int i = 0; i + 3 < pixels.Length; i += 4)
		{
			int luminance = (pixels[i + 2] * 299 + pixels[i + 1] * 587 + pixels[i] * 114) / 1000;
			min = Math.Min(min, luminance);
			max = Math.Max(max, luminance);
		}

		if (max - min < 8)
		{
			return image;
		}

		double scale = 255.0 / (max - min);
		for (int i = 0; i + 3 < pixels.Length; i += 4)
		{
			int luminance = (pixels[i + 2] * 299 + pixels[i + 1] * 587 + pixels[i] * 114) / 1000;
			byte stretched = (byte)Math.Clamp((luminance - min) * scale, 0.0, 255.0);
			pixels[i] = stretched;
			pixels[i + 1] = stretched;
			pixels[i + 2] = stretched;
		}

		BitmapSource enhanced = BitmapSource.Create(
			converted.PixelWidth,
			converted.PixelHeight,
			converted.DpiX,
			converted.DpiY,
			PixelFormats.Bgra32,
			null,
			pixels,
			stride);
		enhanced.Freeze();
		return enhanced;
	}

	private static BitmapSource Invert(BitmapSource image)
	{
		FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
		int num = formatConvertedBitmap.PixelWidth * 4;
		byte[] array = new byte[num * formatConvertedBitmap.PixelHeight];
		formatConvertedBitmap.CopyPixels(array, num, 0);
		for (int i = 0; i + 3 < array.Length; i += 4)
		{
			array[i] = (byte)(255 - array[i]);
			array[i + 1] = (byte)(255 - array[i + 1]);
			array[i + 2] = (byte)(255 - array[i + 2]);
		}
		BitmapSource bitmapSource = BitmapSource.Create(formatConvertedBitmap.PixelWidth, formatConvertedBitmap.PixelHeight, formatConvertedBitmap.DpiX, formatConvertedBitmap.DpiY, PixelFormats.Bgra32, null, array, num);
		bitmapSource.Freeze();
		return bitmapSource;
	}

	private static BitmapSource CropBlankBorder(BitmapSource image)
	{
		try
		{
			if (image.PixelWidth < 40 || image.PixelHeight < 40)
			{
				return image;
			}

			var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
			int stride = converted.PixelWidth * 4;
			byte[] pixels = new byte[stride * converted.PixelHeight];
			converted.CopyPixels(pixels, stride, 0);
			int width = converted.PixelWidth;
			int height = converted.PixelHeight;

			int[] cornerLuminance =
			{
				Luminance(pixels, 0),
				Luminance(pixels, (width - 1) * 4),
				Luminance(pixels, (height - 1) * stride),
				Luminance(pixels, (height - 1) * stride + (width - 1) * 4)
			};
			int background = cornerLuminance.OrderBy(v => v).ElementAt(2);
			int minX = width;
			int minY = height;
			int maxX = -1;
			int maxY = -1;
			for (int y = 0; y < height; y += 2)
			{
				int row = y * stride;
				for (int x = 0; x < width; x += 2)
				{
					if (Math.Abs(Luminance(pixels, row + x * 4) - background) <= 20)
					{
						continue;
					}

					minX = Math.Min(minX, x);
					maxX = Math.Max(maxX, x);
					minY = Math.Min(minY, y);
					maxY = Math.Max(maxY, y);
				}
			}

			if (maxX < minX || maxY < minY)
			{
				return image;
			}

			minX = Math.Max(0, minX - 4);
			minY = Math.Max(0, minY - 4);
			maxX = Math.Min(width - 1, maxX + 4);
			maxY = Math.Min(height - 1, maxY + 4);
			if (minX == 0 && minY == 0 && maxX == width - 1 && maxY == height - 1)
			{
				return image;
			}

			var crop = new CroppedBitmap(converted, new System.Windows.Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
			crop.Freeze();
			return crop;
		}
		catch
		{
			return image;
		}
	}

	private static int Luminance(byte[] pixels, int offset)
	{
		if (offset < 0 || offset + 2 >= pixels.Length)
		{
			return 255;
		}

		return (pixels[offset + 2] * 299 + pixels[offset + 1] * 587 + pixels[offset] * 114) / 1000;
	}

	private static BitmapSource Binarize(BitmapSource image)
	{
		try
		{
			var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0.0);
			int stride = converted.PixelWidth * 4;
			byte[] pixels = new byte[stride * converted.PixelHeight];
			converted.CopyPixels(pixels, stride, 0);
			for (int i = 0; i + 3 < pixels.Length; i += 4)
			{
				int value = Luminance(pixels, i) >= 150 ? 255 : 0;
				pixels[i] = (byte)value;
				pixels[i + 1] = (byte)value;
				pixels[i + 2] = (byte)value;
			}

			BitmapSource result = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, converted.DpiX, converted.DpiY, PixelFormats.Bgra32, null, pixels, stride);
			result.Freeze();
			return result;
		}
		catch
		{
			return image;
		}
	}

	private static bool NeedsVerticalVariant(BitmapSource image, string? preferred)
	{
		bool japanese = string.Equals(preferred, "ja", StringComparison.OrdinalIgnoreCase);
		bool tall = image.PixelHeight > image.PixelWidth * 1.6;
		return japanese || tall;
	}

	private static BitmapSource Rotate(BitmapSource image, double angle)
	{
		var rotated = new TransformedBitmap(image, new RotateTransform(angle));
		rotated.Freeze();
		return rotated;
	}

	private static List<(OcrEngine Engine, string Tag)> CreateEngines(string? preferredLanguageCode)
	{
		List<(OcrEngine, string)> list = new List<(OcrEngine, string)>();
		IReadOnlyList<Language> availableRecognizerLanguages = OcrEngine.AvailableRecognizerLanguages;
		if (!string.IsNullOrEmpty(preferredLanguageCode))
		{
			Language language = availableRecognizerLanguages.FirstOrDefault((Language l) => IsPreferred(l.LanguageTag, preferredLanguageCode));
			if ((object)language != null)
			{
				OcrEngine ocrEngine = OcrEngine.TryCreateFromLanguage(language);
				if ((object)ocrEngine != null)
				{
					list.Add((ocrEngine, language.LanguageTag));
				}
			}
			return list;
		}
		OcrEngine ocrEngine2 = OcrEngine.TryCreateFromUserProfileLanguages();
		if ((object)ocrEngine2 != null)
		{
			string item = ocrEngine2.RecognizerLanguage?.LanguageTag ?? string.Empty;
			list.Add((ocrEngine2, item));
		}
		foreach (Language language2 in availableRecognizerLanguages)
		{
			if (!list.Any(((OcrEngine, string) e) => TagMatches(e.Item2, language2.LanguageTag)))
			{
				OcrEngine ocrEngine3 = OcrEngine.TryCreateFromLanguage(language2);
				if ((object)ocrEngine3 != null)
				{
					list.Add((ocrEngine3, language2.LanguageTag));
				}
			}
		}
		return list;
	}

	private static List<string> BuildParagraphs(IReadOnlyList<OcrLine> lines, string code)
	{
		List<(string, double, double)> list = new List<(string, double, double)>();
		foreach (OcrLine line in lines)
		{
			string text = OcrTextNormalizer.CleanLine(line.Text.Trim(), code);
			if (text.Length == 0)
			{
				continue;
			}
			double num = double.MaxValue;
			double num2 = double.MinValue;
			foreach (OcrWord word in line.Words)
			{
				Rect boundingRect = word.BoundingRect;
				if (!(boundingRect.Height <= 0.0))
				{
					num = Math.Min(num, boundingRect.Top);
					num2 = Math.Max(num2, boundingRect.Bottom);
				}
			}
			if (num == double.MaxValue)
			{
				num = (double)list.Count * 20.0;
				num2 = num + 14.0;
			}
			list.Add((text, num, num2));
		}
		if (list.Count == 0)
		{
			return new List<string>();
		}
		if (list.Count == 1)
		{
			return new List<string> { list[0].Item1 };
		}
		list.Sort(((string Text, double Top, double Bottom) a, (string Text, double Top, double Bottom) b) => a.Top.CompareTo(b.Top));
		List<double> list2 = (from h in list.Where(((string Text, double Top, double Bottom) e) => e.Bottom > e.Top).Select(((string Text, double Top, double Bottom) e) => e.Bottom - e.Top)
			orderby h
			select h).ToList();
		double num3 = ((list2.Count > 0) ? list2[list2.Count / 2] : 16.0);
		double num4 = Math.Max(5.0, num3 * 0.55);
		List<string> list3 = new List<string>();
		List<string> list4 = new List<string>();
		double num5 = list[0].Item2;
		foreach (var item in list)
		{
			if (list4.Count > 0 && item.Item2 - num5 > num4)
			{
				list3.Add(OcrTextNormalizer.JoinLines(list4));
				list4.Clear();
			}
			list4.Add(item.Item1);
			num5 = Math.Max(num5, item.Item3);
		}
		if (list4.Count > 0)
		{
			list3.Add(OcrTextNormalizer.JoinLines(list4));
		}
		return list3.Where((string p) => p.Length > 0).ToList();
	}


	private readonly record struct LineOption(string Text, double Top, double Bottom, double Left, double Right, double Coverage);

	private sealed record Candidate(string Tag, List<LineOption> Lines, double Score);

	/// <summary>
	/// 把整图识别结果拆成逐行候选，并计算「词框覆盖度」：一行里各词宽度之和 /
	/// 该行左右边界跨度。读对语言的引擎能把整行铺满，读错语言的引擎只能捞出零碎几段，
	/// 覆盖度因此天然偏低，这正是混排时逐行择优要用的判据。
	/// </summary>
	private static List<LineOption> BuildLineOptions(OcrResult result, string code)
	{
		List<LineOption> list = new List<LineOption>();
		foreach (OcrLine line in result.Lines)
		{
			string text = OcrTextNormalizer.CleanLine(line.Text.Trim(), code);
			if (text.Length == 0)
			{
				continue;
			}
			double left = double.MaxValue;
			double top = double.MaxValue;
			double right = double.MinValue;
			double bottom = double.MinValue;
			double covered = 0.0;
			foreach (OcrWord word in line.Words)
			{
				Rect boundingRect = word.BoundingRect;
				if (boundingRect.Width <= 0.0)
				{
					continue;
				}
				left = Math.Min(left, boundingRect.Left);
				top = Math.Min(top, boundingRect.Top);
				right = Math.Max(right, boundingRect.Right);
				bottom = Math.Max(bottom, boundingRect.Bottom);
				covered += boundingRect.Width;
			}
			if (left == double.MaxValue)
			{
				continue;
			}
			double width = right - left;
			double coverage = ((width > 0.0) ? Math.Min(2.0, covered / width) : 0.0);
			list.Add(new LineOption(text, top, bottom, left, right, coverage));
		}
		return list;
	}

	/// <summary>
	/// 行匹配度：纵向与横向的重叠比例各按较窄的那一侧算，取两者较小值。
	/// 不用交并比，因为读错语言的引擎往往只框住一行里的一小段，
	/// 小框落在大框里时交并比会很低，但那恰恰是同一行。
	/// </summary>
	private static double MatchScore(LineOption a, LineOption b)
	{
		double overlapY = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
		if (overlapY <= 0.0)
		{
			return 0.0;
		}
		double heightA = a.Bottom - a.Top;
		double heightB = b.Bottom - b.Top;
		if (heightA <= 0.0 || heightB <= 0.0)
		{
			return 0.0;
		}
		double vertical = overlapY / Math.Min(heightA, heightB);
		if (vertical < 0.5)
		{
			return 0.0;
		}
		double overlapX = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
		if (overlapX <= 0.0)
		{
			return 0.0;
		}
		double widthA = a.Right - a.Left;
		double widthB = b.Right - b.Left;
		if (widthA <= 0.0 || widthB <= 0.0)
		{
			return 0.0;
		}
		double horizontal = overlapX / Math.Min(widthA, widthB);
		return Math.Min(vertical, horizontal);
	}

	/// <summary>
	/// 中英混排时整图只会保留单一语言引擎的结果，另一半会变成乱码。
	/// 这里对同一张图多个引擎的逐行结果做合并：以得分最高的引擎为骨架，
	/// 每一行若另一个引擎的对应行覆盖度明显更高，就改用那一行。
	/// 一行都没换掉时返回 null，保证纯语言图片走原路径、结果完全不变。
	/// </summary>
	private static OcrOutput? MergeMixedScript(List<Candidate> candidates, OcrOutput fallback)
	{
		List<Candidate> usable = candidates.Where((Candidate c) => c.Lines.Count > 0).OrderByDescending((Candidate c) => c.Score).ToList();
		if (usable.Count < 2 || usable.Select((Candidate c) => c.Tag).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() < 2)
		{
			return null;
		}

		Candidate primary = usable[0];
		List<Candidate> others = usable.Skip(1).Take(2).ToList();
		List<(string Text, double Top, double Bottom)> picked = new List<(string, double, double)>();
		bool swapped = false;
		foreach (LineOption line in primary.Lines)
		{
			LineOption chosen = line;
			foreach (Candidate other in others)
			{
				LineOption best = default(LineOption);
				double bestOverlap = 0.0;
				bool found = false;
				foreach (LineOption option in other.Lines)
				{
					double overlap = MatchScore(line, option);
					if (overlap > bestOverlap)
					{
						bestOverlap = overlap;
						best = option;
						found = true;
					}
				}
				if (found && bestOverlap >= 0.5 && best.Coverage > chosen.Coverage * 1.25 && best.Text.Length >= 2)
				{
					chosen = best;
					swapped = true;
				}
			}
			picked.Add((chosen.Text, line.Top, line.Bottom));
		}

		if (!swapped)
		{
			return null;
		}

		List<string> paragraphs = GroupBoxes(picked);
		string text = string.Join("\n\n", paragraphs).Trim();
		if (text.Length == 0)
		{
			return null;
		}
		return new OcrOutput(text, fallback.LanguageTag, picked.Select(((string Text, double Top, double Bottom) p) => p.Text).ToList(), paragraphs, fallback.Confidence);
	}

	private static List<string> GroupBoxes(List<(string Text, double Top, double Bottom)> items)
	{
		if (items.Count == 0)
		{
			return new List<string>();
		}
		if (items.Count == 1)
		{
			return new List<string> { items[0].Text };
		}
		items.Sort(((string Text, double Top, double Bottom) a, (string Text, double Top, double Bottom) b) => a.Top.CompareTo(b.Top));
		List<double> list = (from h in items.Where(((string Text, double Top, double Bottom) e) => e.Bottom > e.Top).Select(((string Text, double Top, double Bottom) e) => e.Bottom - e.Top)
			orderby h
			select h).ToList();
		double num = ((list.Count > 0) ? list[list.Count / 2] : 16.0);
		double num2 = Math.Max(5.0, num * 0.55);
		List<string> list2 = new List<string>();
		List<string> list3 = new List<string>();
		double num3 = items[0].Top;
		foreach (var item in items)
		{
			if (list3.Count > 0 && item.Top - num3 > num2)
			{
				list2.Add(OcrTextNormalizer.JoinLines(list3));
				list3.Clear();
			}
			list3.Add(item.Text);
			num3 = Math.Max(num3, item.Bottom);
		}
		if (list3.Count > 0)
		{
			list2.Add(OcrTextNormalizer.JoinLines(list3));
		}
		return list2.Where((string p) => p.Length > 0).ToList();
	}

	private static (double Value, bool Confident) Score(string text, string availableTag)
	{
		OcrTextNormalizer.ScriptCounts scriptCounts = OcrTextNormalizer.ScriptCounts.Analyze(text);
		int num = scriptCounts.Han + scriptCounts.Kana + scriptCounts.Hangul + scriptCounts.Cyrillic + scriptCounts.Latin;
		if (num == 0)
		{
			return (-1.0, false);
		}
		string text2 = CodeOf(availableTag);
		double num2 = text2 switch
		{
			"zh" => scriptCounts.Han, 
			"ja" => (double)scriptCounts.Kana + (double)scriptCounts.Han * 0.3, 
			"ko" => scriptCounts.Hangul, 
			"ru" => scriptCounts.Cyrillic, 
			_ => scriptCounts.Latin, 
		} / (double)num;
		double num3 = (double)scriptCounts.Other / ((double)(num + scriptCounts.Other) + 1.0);
		double num4 = Math.Min(1.0, (double)num / 80.0) * 0.35;
		double num5 = ((num < 12) ? 0.35 : 0.0);
		DetectionResult detectionResult = LanguageDetector.Detect(text);
		bool sameLanguage = detectionResult.IsConfident && string.Equals(detectionResult.Language.Code, text2, StringComparison.OrdinalIgnoreCase);
		double num6 = (detectionResult.IsConfident ? (sameLanguage ? 0.35 : (-0.3)) : 0.0);
		double num7 = ((!string.Equals(text2, "en", StringComparison.OrdinalIgnoreCase) && num2 >= 0.55) ? 0.3 : 0.0);
		bool flag = scriptCounts.Kana >= 1 && scriptCounts.Latin <= 20 && scriptCounts.Kana + scriptCounts.Han >= 4 && text.Length <= 1200;
		if (string.Equals(text2, "ja", StringComparison.OrdinalIgnoreCase) & flag)
		{
			num7 += 0.9;
		}
		else if (string.Equals(text2, "zh", StringComparison.OrdinalIgnoreCase) && scriptCounts.Kana >= 1 && text.Length <= 1200)
		{
			num7 -= 0.6;
		}
		if (string.Equals(text2, "ko", StringComparison.OrdinalIgnoreCase) && scriptCounts.Hangul >= 5 && scriptCounts.Latin <= 40 && text.Length <= 1200)
		{
			num7 += 0.8;
		}
		if (string.Equals(text2, "ru", StringComparison.OrdinalIgnoreCase) && scriptCounts.Cyrillic >= 2)
		{
			num7 += 0.5;
		}
		bool confident = sameLanguage && num2 >= 0.9 && num >= 20;
		return (num2 + num4 + num6 + num7 - num3 - num5, confident);
	}

	private static double ConfidenceFromScore(double score)
	{
		return Math.Round(Math.Clamp((score + 0.25) / 2.35, 0.35, 0.99), 2);
	}

	private static string CodeOf(string tag)
	{
		if (tag.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
		{
			return "zh";
		}
		if (tag.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
		{
			return "ja";
		}
		if (tag.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
		{
			return "ko";
		}
		if (tag.StartsWith("ru", StringComparison.OrdinalIgnoreCase))
		{
			return "ru";
		}
		return "en";
	}

	private static BitmapSource Prepare(BitmapSource image, bool highQuality)
	{
		image = CropBlankBorder(image);
		uint maxImageDimension = OcrEngine.MaxImageDimension;
		double num = 1.0;
		if (image.PixelWidth < 450 || image.PixelHeight < 280)
		{
			num = 2.0;
		}
		else if (image.PixelWidth < 700)
		{
			num = 1.6;
		}
		else if (image.PixelWidth < 1200)
		{
			num = 1.25;
		}
		if (highQuality && num < 1.25)
		{
			num = 1.25;
		}
		if ((double)image.PixelWidth * num > (double)maxImageDimension || (double)image.PixelHeight * num > (double)maxImageDimension)
		{
			num = Math.Min((double)maxImageDimension / (double)image.PixelWidth, (double)maxImageDimension / (double)image.PixelHeight);
		}
		if (Math.Abs(num - 1.0) < 0.01)
		{
			return image;
		}
		TransformedBitmap transformedBitmap = new TransformedBitmap(image, new ScaleTransform(num, num));
		transformedBitmap.Freeze();
		return transformedBitmap;
	}

	private static string NormalizeTag(string code)
	{
		return code switch
		{
			"zh" => "zh-Hans", 
			"en" => "en", 
			"ja" => "ja", 
			"ko" => "ko", 
			"ru" => "ru", 
			_ => code, 
		};
	}

	private static bool IsPreferred(string availableTag, string requested)
	{
		return TagMatches(availableTag, NormalizeTag(requested));
	}

	private static bool TagMatches(string a, string b)
	{
		if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b))
		{
			if (!a.Equals(b, StringComparison.OrdinalIgnoreCase) && !a.StartsWith(b + "-", StringComparison.OrdinalIgnoreCase))
			{
				return b.StartsWith(a + "-", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}
}
