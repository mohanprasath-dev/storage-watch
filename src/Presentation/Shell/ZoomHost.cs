using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

// Keep fixed-height controls and their labels at the same scale. Only allow
// outer scrolling when the scaled layout no longer fits the window.
internal sealed class ZoomHost : ScrollViewer
{
    private readonly Window window;
    private readonly FrameworkElement root;
    private readonly WindowChrome chrome;
    private int percent = 100;

    internal ZoomHost(Window window, FrameworkElement root)
    {
        this.window = window;
        this.root = root;
        chrome = WindowChrome.GetWindowChrome(window);
        Focusable = false;
        BorderThickness = new Thickness(0);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;
        window.PreviewKeyDown += OnKey;
        ZoomHost parent = window.Owner == null ? null : window.Owner.Content as ZoomHost;
        Apply(parent == null ? 100 : parent.percent);
    }

    internal static int Step(Key key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.Control)
        {
            if (key == Key.OemMinus || key == Key.Subtract) return -10;
            if (key == Key.OemPlus || key == Key.Add) return 10;
        }
        // The main keyboard's plus sign often requires Shift.
        if (key == Key.OemPlus && modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            return 10;
        return 0;
    }

    internal static int Clamp(int value)
    {
        return Math.Max(80, Math.Min(150, value));
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        int delta = Step(e.Key, Keyboard.Modifiers);
        if (delta == 0) return;
        e.Handled = true;
        int next = Clamp(percent + delta);
        if (next == percent) return;
        Apply(next);
        ZoomHost parent = window.Owner == null ? null : window.Owner.Content as ZoomHost;
        if (parent != null) parent.Apply(next);
    }

    private void Apply(int value)
    {
        percent = value;
        double scale = value / 100.0;
        root.LayoutTransform = new ScaleTransform(scale, scale);
        if (chrome != null)
        {
            chrome.CaptionHeight = DesignTokens.TitleBarHeight * scale;
            root.MinWidth = window.MinWidth;
            root.MinHeight = window.MinHeight;
        }
        else
        {
            // Keep confirmation actions reachable on smaller displays.
            Rect work = SystemParameters.WorkArea;
            root.Width = root.MinWidth = 560;
            window.MaxWidth = work.Width;
            window.MaxHeight = work.Height;
            window.Width = Math.Min(work.Width, root.MinWidth * scale);
        }
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size available)
    {
        double scale = percent / 100.0;
        bool horizontal = available.Width < root.MinWidth * scale;
        bool vertical = chrome == null || available.Height < root.MinHeight * scale;
        if (vertical && available.Width < root.MinWidth * scale + SystemParameters.VerticalScrollBarWidth)
            horizontal = true;
        if (horizontal && available.Height < root.MinHeight * scale + SystemParameters.HorizontalScrollBarHeight)
            vertical = true;
        if (chrome != null)
        {
            root.Width = horizontal ? root.MinWidth : double.NaN;
            root.Height = vertical ? root.MinHeight : double.NaN;
        }
        HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        return base.MeasureOverride(available);
    }
}

