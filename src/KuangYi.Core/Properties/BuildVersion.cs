namespace KuangYi.Core;

/// <summary>
/// 版本号的唯一来源：改这里的两个常量，<c>KuangYi.App</c> 与 <c>KuangYi.Core</c>
/// 的 AssemblyVersion / AssemblyFileVersion / AssemblyInformationalVersion 会一起更新。
/// 发版时只改这一处，不再出现「一个程序集已经是新版、另一个还停在 1.0.0」的情况。
/// </summary>
public static class BuildVersion
{
	public const string Number = "1.3.0";

	public const string Number4 = "1.3.0.0";
}
