using System;
using System.Windows.Interop;
using KuangYi.App.Interop;
using KuangYi.Core.Services;

namespace KuangYi.App.Services;

/// <summary>
/// 全局热键。框选翻译与「显示翻译结果」各占一个 id，共用一个隐藏窗口接收 WM_HOTKEY。
/// 两个热键互相独立：其中一个被别的程序占用，不影响另一个注册和触发。
/// </summary>
public sealed class HotkeyService : IDisposable
{
	private const int CaptureId = 19289;

	private const int ResultId = 19290;

	private HwndSource? _source;

	private bool _captureRegistered;

	private bool _resultRegistered;

	private bool _disposed;

	public string CurrentGesture { get; private set; } = "F2";

	public string? LastError { get; private set; }

	public bool IsRegistered => _captureRegistered;

	public string ResultGesture { get; private set; } = "Ctrl+Alt+R";

	public string? LastResultError { get; private set; }

	public bool IsResultRegistered => _resultRegistered;

	/// <summary>框选翻译。</summary>
	public event EventHandler? Pressed;

	/// <summary>显示翻译结果。</summary>
	public event EventHandler? ResultPressed;

	public bool Register(string gesture)
	{
		UnregisterCapture();
		if (!HotkeyGesture.TryParse(gesture, out ParsedHotkey parsed, out string? error))
		{
			LastError = error;
			return false;
		}
		EnsureSource();
		if (!NativeMethods.RegisterHotKey(_source!.Handle, CaptureId, parsed.Modifiers | 0x4000, parsed.VirtualKey))
		{
			LastError = "快捷键已被其他程序占用";
			AppLog.Warn("hotkey registration failed: " + gesture);
			return false;
		}
		_captureRegistered = true;
		CurrentGesture = gesture;
		LastError = null;
		return true;
	}

	public bool RegisterResult(string gesture)
	{
		UnregisterResult();
		if (!HotkeyGesture.TryParse(gesture, out ParsedHotkey parsed, out string? error))
		{
			LastResultError = error;
			return false;
		}
		EnsureSource();
		if (!NativeMethods.RegisterHotKey(_source!.Handle, ResultId, parsed.Modifiers | 0x4000, parsed.VirtualKey))
		{
			LastResultError = "快捷键已被其他程序占用";
			AppLog.Warn("result hotkey registration failed: " + gesture);
			return false;
		}
		_resultRegistered = true;
		ResultGesture = gesture;
		LastResultError = null;
		return true;
	}

	public void UnregisterCapture()
	{
		if (_captureRegistered && _source != null)
		{
			NativeMethods.UnregisterHotKey(_source.Handle, CaptureId);
		}
		_captureRegistered = false;
	}

	public void UnregisterResult()
	{
		if (_resultRegistered && _source != null)
		{
			NativeMethods.UnregisterHotKey(_source.Handle, ResultId);
		}
		_resultRegistered = false;
	}

	/// <summary>暂停时把两个热键一起释放。</summary>
	public void Unregister()
	{
		UnregisterCapture();
		UnregisterResult();
	}

	private void EnsureSource()
	{
		if (_source == null)
		{
			HwndSourceParameters hwndSourceParameters = new HwndSourceParameters("KuangYi.HotkeyWindow");
			hwndSourceParameters.Width = 0;
			hwndSourceParameters.Height = 0;
			hwndSourceParameters.PositionX = 0;
			hwndSourceParameters.PositionY = 0;
			hwndSourceParameters.WindowStyle = 0;
			hwndSourceParameters.ExtendedWindowStyle = 0;
			HwndSourceParameters parameters = hwndSourceParameters;
			_source = new HwndSource(parameters);
			_source.AddHook(WndProc);
		}
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == 786)
		{
			int id = ((IntPtr)wParam).ToInt32();
			if (id == CaptureId)
			{
				handled = true;
				Pressed?.Invoke(this, EventArgs.Empty);
			}
			else if (id == ResultId)
			{
				handled = true;
				ResultPressed?.Invoke(this, EventArgs.Empty);
			}
		}
		return IntPtr.Zero;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			Unregister();
			_source?.RemoveHook(WndProc);
			_source?.Dispose();
			_source = null;
		}
	}
}
