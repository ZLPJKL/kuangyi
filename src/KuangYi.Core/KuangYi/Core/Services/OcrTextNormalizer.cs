using System;
using System.Collections.Generic;
using System.Text;

namespace KuangYi.Core.Services;

/// <summary>
/// OCR 文本规整：脚本统计、中日韩空格清理与跨行拼接。
/// 这些逻辑原本私有在 <c>KuangYi.App.Services.OcrService</c> 中，与 WinRT 无关，
/// 提到 Core 后可以直接被 <c>tests/KuangYi.Tests</c> 覆盖。
/// </summary>
public static class OcrTextNormalizer
{
	public readonly record struct ScriptCounts(int Han, int Kana, int Hangul, int Cyrillic, int Latin, int Other)
	{
		public static ScriptCounts Analyze(string text)
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			int num6 = 0;
			foreach (char c in text)
			{
				if (!char.IsWhiteSpace(c) && !char.IsPunctuation(c) && !char.IsSymbol(c) && !char.IsDigit(c))
				{
					if (InRange(c, 19968, 40959) || InRange(c, 13312, 19903))
					{
						num++;
					}
					else if (InRange(c, 12352, 12543))
					{
						num2++;
					}
					else if (InRange(c, 44032, 55203) || InRange(c, 4352, 4607))
					{
						num3++;
					}
					else if (InRange(c, 1024, 1279))
					{
						num4++;
					}
					else if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || InRange(c, 192, 591))
					{
						num5++;
					}
					else
					{
						num6++;
					}
				}
			}
			return new ScriptCounts(num, num2, num3, num4, num5, num6);
		}

		private static bool InRange(char c, int from, int to)
		{
			if (c >= from)
			{
				return c <= to;
			}
			return false;
		}
	}

	/// <summary>
	/// 中日韩文本里的英文式空格是 OCR 的伪影，中文和日文需要去掉词间空格；其他语言保持原样。
	/// </summary>
	public static string CleanLine(string text, string code)
	{
		if (!(code == "ja") && !(code == "zh"))
		{
			return text;
		}
		return RemoveCjkSpaces(text);
	}

	public static string RemoveCjkSpaces(string text)
	{
		if (text.IndexOf(' ') < 0)
		{
			return text;
		}
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		for (int i = 0; i < text.Length; i++)
		{
			if (text[i] == ' ' && i > 0 && i + 1 < text.Length)
			{
				char c = text[i - 1];
				char c2 = text[i + 1];
				if (IsCjk(c) && IsCjk(c2))
				{
					continue;
				}
			}
			stringBuilder.Append(text[i]);
		}
		return stringBuilder.ToString();
	}

	/// <summary>
	/// 假名、CJK 扩展 A/基本区、CJK 标点与全角形式。
	/// </summary>
	public static bool IsCjk(char c)
	{
		return (c >= '\u3040' && c <= '\u30FF')
			|| (c >= '\u3400' && c <= '\u4DBF')
			|| (c >= '\u4E00' && c <= '\u9FFF')
			|| (c >= '\u3000' && c <= '\u303F')
			|| (c >= '\uFF00' && c <= '\uFFEF');
	}

	/// <summary>
	/// 把 OCR 的逐行结果合并成一段：两侧都是 ASCII 单词字符时补一个空格。
	/// </summary>
	public static string JoinLines(IReadOnlyList<string> lines)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string line in lines)
		{
			if (stringBuilder.Length > 0 && NeedsSpace(stringBuilder[stringBuilder.Length - 1], line[0]))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(line);
		}
		return stringBuilder.ToString();
	}

	public static bool NeedsSpace(char left, char right)
	{
		if (!IsAsciiWordChar(left))
		{
			return IsAsciiWordChar(right);
		}
		return true;
	}

	public static bool IsAsciiWordChar(char c)
	{
		return c is (>= '0' and <= '9') or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');
	}
}
