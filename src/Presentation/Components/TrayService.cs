using System;
using System.Drawing;
using System.Windows.Forms;

// Bridges Windows system tray NotifyIcon using the approved Storage Watch monochrome tray icon.
// Strictly opt-in via Settings.EnableTrayIcon.
internal sealed class TrayService : IDisposable
{
	private NotifyIcon _icon;
	private ContextMenuStrip _menu;
	private Icon _drawingIcon;
	private readonly Action _openAction;
	private readonly Action _checkAction;
	private readonly Action _exitAction;

	internal TrayService(Action openAction, Action checkAction, Action exitAction)
	{
		_openAction = openAction;
		_checkAction = checkAction;
		_exitAction = exitAction;
	}

	internal void Configure(bool enabled, string tooltipText)
	{
		if (!enabled)
		{
			Dispose();
			return;
		}
		if (_icon == null)
		{
			_menu = new ContextMenuStrip();
			_menu.Items.Add("Open Storage Watch", null, delegate { if (_openAction != null) _openAction(); });
			_menu.Items.Add("Run free-space check", null, delegate { if (_checkAction != null) _checkAction(); });
			_menu.Items.Add(new ToolStripSeparator());
			_menu.Items.Add("Exit", null, delegate { if (_exitAction != null) _exitAction(); });

			_drawingIcon = BrandAssets.LoadTrayIcon(DesignTokens.IsDark);
			_icon = new NotifyIcon();
			_icon.Icon = _drawingIcon;
			_icon.ContextMenuStrip = _menu;
			_icon.DoubleClick += delegate { if (_openAction != null) _openAction(); };
			_icon.Visible = true;
		}
		else
		{
			UpdateThemeIcon();
		}

		string safeTip = string.IsNullOrEmpty(tooltipText) ? "Storage Watch" : tooltipText;
		if (safeTip.Length > 63) safeTip = safeTip.Substring(0, 63);
		_icon.Text = safeTip;
	}

	internal void UpdateThemeIcon()
	{
		if (_icon == null) return;
		Icon old = _drawingIcon;
		_drawingIcon = BrandAssets.LoadTrayIcon(DesignTokens.IsDark);
		_icon.Icon = _drawingIcon;
		if (old != null) old.Dispose();
	}

	public void Dispose()
	{
		if (_icon != null)
		{
			_icon.Visible = false;
			_icon.Dispose();
			_icon = null;
		}
		if (_menu != null)
		{
			_menu.Dispose();
			_menu = null;
		}
		if (_drawingIcon != null)
		{
			_drawingIcon.Dispose();
			_drawingIcon = null;
		}
	}
}
