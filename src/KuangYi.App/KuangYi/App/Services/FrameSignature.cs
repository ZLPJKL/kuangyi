using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KuangYi.App.Services;

/// <summary>
/// 截帧签名：按若干条等距横带取像素算 FNV-1a 哈希。
/// 实时翻译每次刷新先比签名，画面没变就直接跳过整次 OCR。
/// 取横带而不是整图，是为了让单次计算落在亚毫秒级；一条变化横带足以改变哈希。
/// </summary>
internal static class FrameSignature
{
	private const int BandSamples = 16;
	private const int HorizontalStride = 4;

	public static ulong Compute(BitmapSource image)
	{
		if (image.PixelWidth <= 0 || image.PixelHeight <= 0)
		{
			return 0UL;
		}

		BitmapSource source = image;
		if (source.Format != PixelFormats.Bgra32)
		{
			source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0.0);
		}

		int width = source.PixelWidth;
		int height = source.PixelHeight;
		int stride = width * 4;
		int bands = Math.Min(BandSamples, height);
		byte[] buffer = new byte[stride];
		ulong hash = 14695981039346656037UL;

		for (int i = 0; i < bands; i++)
		{
			int y = bands == 1 ? 0 : (int)((long)i * (height - 1) / (bands - 1));
			source.CopyPixels(new Int32Rect(0, y, width, 1), buffer, stride, 0);
			for (int x = 0; x < stride; x += HorizontalStride)
			{
				// BGRA 四个字节里 B、G、R 都要算。只取 B 通道的话，黑底红字这种
				// 蓝色恒为 0 的画面无论怎么变，签名都不会动。
				hash = (hash ^ buffer[x]) * 1099511628211UL;
				hash = (hash ^ buffer[x + 1]) * 1099511628211UL;
				hash = (hash ^ buffer[x + 2]) * 1099511628211UL;
			}
		}

		return hash;
	}
}
