using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KuangYi.Launcher
{
	/// <summary>
	/// 发布包根目录的启动器：「框译.exe」只负责转交给 bin\KuangYi.exe。
	/// 单独放在根目录是为了让用户有一眼能认出的入口，程序本体连同运行库都在 bin 里；
	/// 所以不要把 bin\KuangYi.exe 单独挪走，也不要改 bin 的名字。
	/// </summary>
	internal static class Program
	{
		[STAThread]
		private static int Main(string[] args)
		{
			try
			{
				string root = Path.GetDirectoryName(Application.ExecutablePath);
				if (string.IsNullOrEmpty(root))
				{
					ShowError("无法确定程序所在目录。");
					return 1;
				}

				string binDirectory = Path.Combine(root, "bin");
				string target = Path.Combine(binDirectory, "KuangYi.exe");
				if (!File.Exists(target))
				{
					ShowError("找不到 bin\\KuangYi.exe。\r\n\r\n请确认压缩包已完整解压，且 bin 文件夹与「框译.exe」在同一层。");
					return 1;
				}

				ProcessStartInfo startInfo = new ProcessStartInfo(target);
				startInfo.WorkingDirectory = binDirectory;
				startInfo.UseShellExecute = true;
				startInfo.Arguments = BuildArguments(args);
				Process.Start(startInfo);
				return 0;
			}
			catch (Exception ex)
			{
				ShowError("启动失败：" + ex.Message);
				return 1;
			}
		}

		private static string BuildArguments(string[] args)
		{
			if (args == null || args.Length == 0)
			{
				return string.Empty;
			}

			StringBuilder builder = new StringBuilder();
			foreach (string arg in args)
			{
				if (builder.Length > 0)
				{
					builder.Append(' ');
				}
				builder.Append(Quote(arg));
			}
			return builder.ToString();
		}

		private static string Quote(string value)
		{
			if (value == null)
			{
				return "\"\"";
			}
			if (value.Length > 0 && value.IndexOfAny(new char[] { ' ', '\t', '"' }) < 0)
			{
				return value;
			}

			StringBuilder builder = new StringBuilder();
			builder.Append('"');
			for (int i = 0; i < value.Length; i++)
			{
				if (value[i] == '"')
				{
					// 反斜杠数量翻倍后转义引号，避免路径里的尾随反斜杠把引号吃掉
					int backslashes = 0;
					while (i + 1 < value.Length && value[i + 1] == '\\')
					{
						backslashes++;
						i++;
					}
					builder.Append('\\', backslashes * 2 + 1);
					builder.Append('"');
					continue;
				}
				builder.Append(value[i]);
			}
			builder.Append('"');
			return builder.ToString();
		}

		private static void ShowError(string message)
		{
			MessageBox.Show(message, "框译", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}
}
