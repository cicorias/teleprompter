using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;

namespace Teleprompter;

public sealed partial class MainWindow : Window
{
    private const double GuideFraction = 0.30; // reading line at 30% from the top of the prompt area

    private readonly Settings _settings = Settings.Load();
    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc; // keep delegate alive
    private readonly Stopwatch _clock = new();

    private bool _presenting;
    private bool _playing;
    private double _position;     // logical scroll offset (fractional)
    private double _lastSet = -1; // offset we last applied, to detect manual scrolling
    private TimeSpan _lastTick;
    private bool _loaded;

    private enum HotKey { PlayPause = 1, Faster, Slower, Back, Forward, Top, ShowHide }

    public MainWindow()
    {
        InitializeComponent();

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

        // Custom title bar: whole top strip is draggable.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;

        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true;
            p.IsMaximizable = false;
        }

        PlaceWindow();

        // Restore settings into UI.
        Editor.Text = _settings.Markdown;
        SpeedSlider.Value = _settings.Speed;
        FontSlider.Value = _settings.FontSize;
        OpacitySlider.Value = _settings.Opacity;
        CaptureToggle.IsChecked = _settings.HideFromCapture;
        ApplyCaptureExclusion();
        ApplyOpacity();
        _loaded = true;

        // Global hotkeys so you can drive it while Teams / PowerPoint has focus.
        _subclassProc = WndProc;
        Native.SetWindowSubclass(_hwnd, _subclassProc, 1, 0);
        RegisterHotKeys();

        Closed += OnClosed;

        SetPresenting(!string.IsNullOrWhiteSpace(_settings.Markdown));
    }

    // ───────────────────────── window setup ─────────────────────────

    private void PlaceWindow()
    {
        if (_settings is { X: int x, Y: int y, Width: int w, Height: int h } && w > 200 && h > 120)
        {
            var rect = new RectInt32(x, y, w, h);
            if (DisplayArea.GetFromRect(rect, DisplayAreaFallback.None) is not null)
            {
                AppWindow.MoveAndResize(rect);
                return;
            }
        }

        // Default: wide strip, top-center of the primary display, close to the webcam.
        var work = DisplayArea.Primary.WorkArea;
        double scale = Content?.XamlRoot?.RasterizationScale ?? GetDpiScale();
        int width = Math.Min((int)(900 * scale), work.Width - 40);
        int height = (int)(340 * scale);
        AppWindow.MoveAndResize(new RectInt32(work.X + (work.Width - width) / 2, work.Y + 8, width, height));
    }

    private double GetDpiScale()
    {
        uint dpi = GetDpiForWindow(_hwnd);
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    private void ApplyCaptureExclusion()
    {
        bool hide = CaptureToggle.IsChecked == true;
        Native.SetWindowDisplayAffinity(_hwnd, hide ? Native.WDA_EXCLUDEFROMCAPTURE : Native.WDA_NONE);
        TitleText.Text = hide ? "Easy Teleprompter  ·  hidden from screen share" : "Easy Teleprompter  ·  VISIBLE in screen share";
        TitleText.Foreground = hide
            ? (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
            : new SolidColorBrush(Colors.OrangeRed);
    }

    private void ApplyOpacity()
    {
        var style = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        if ((style & (nint)Native.WS_EX_LAYERED) == 0)
            Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, style | (nint)Native.WS_EX_LAYERED);
        byte alpha = (byte)Math.Clamp(OpacitySlider.Value / 100.0 * 255.0, 40, 255);
        Native.SetLayeredWindowAttributes(_hwnd, 0, alpha, Native.LWA_ALPHA);
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        StopPlayback();
        foreach (HotKey k in Enum.GetValues<HotKey>()) Native.UnregisterHotKey(_hwnd, (int)k);
        Native.RemoveWindowSubclass(_hwnd, _subclassProc, 1);

        _settings.Markdown = Editor.Text;
        _settings.Speed = SpeedSlider.Value;
        _settings.FontSize = FontSlider.Value;
        _settings.Opacity = OpacitySlider.Value;
        _settings.HideFromCapture = CaptureToggle.IsChecked == true;
        _settings.X = AppWindow.Position.X;
        _settings.Y = AppWindow.Position.Y;
        _settings.Width = AppWindow.Size.Width;
        _settings.Height = AppWindow.Size.Height;
        _settings.Save();
    }

    // ───────────────────────── global hotkeys ─────────────────────────

    private void RegisterHotKeys()
    {
        const uint mods = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
        Native.RegisterHotKey(_hwnd, (int)HotKey.PlayPause, mods, (uint)VirtualKey.Space);
        Native.RegisterHotKey(_hwnd, (int)HotKey.Faster, Native.MOD_CONTROL | Native.MOD_ALT, (uint)VirtualKey.Up);
        Native.RegisterHotKey(_hwnd, (int)HotKey.Slower, Native.MOD_CONTROL | Native.MOD_ALT, (uint)VirtualKey.Down);
        Native.RegisterHotKey(_hwnd, (int)HotKey.Back, Native.MOD_CONTROL | Native.MOD_ALT, (uint)VirtualKey.PageUp);
        Native.RegisterHotKey(_hwnd, (int)HotKey.Forward, Native.MOD_CONTROL | Native.MOD_ALT, (uint)VirtualKey.PageDown);
        Native.RegisterHotKey(_hwnd, (int)HotKey.Top, mods, (uint)VirtualKey.Home);
        Native.RegisterHotKey(_hwnd, (int)HotKey.ShowHide, mods, (uint)VirtualKey.T);
    }

    private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam, nuint id, nint refData)
    {
        if (msg == Native.WM_HOTKEY)
        {
            switch ((HotKey)(int)wParam)
            {
                case HotKey.PlayPause:
                    if (!_presenting) SetPresenting(true);
                    TogglePlay();
                    break;
                case HotKey.Faster: NudgeSpeed(+5); break;
                case HotKey.Slower: NudgeSpeed(-5); break;
                case HotKey.Back: Jump(-1); break;
                case HotKey.Forward: Jump(+1); break;
                case HotKey.Top: ScrollToTop(); break;
                case HotKey.ShowHide:
                    if (AppWindow.IsVisible) AppWindow.Hide();
                    else { AppWindow.Show(); Native.SetForegroundWindow(_hwnd); }
                    break;
            }
            return 0;
        }
        return Native.DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    // ───────────────────────── modes ─────────────────────────

    private void SetPresenting(bool presenting)
    {
        _presenting = presenting;
        EditorPanel.Visibility = presenting ? Visibility.Collapsed : Visibility.Visible;
        PromptPanel.Visibility = presenting ? Visibility.Visible : Visibility.Collapsed;
        ModeText.Text = presenting ? "Edit" : "Present";
        ModeIcon.Glyph = presenting ? "" : "";

        if (presenting)
        {
            _settings.Markdown = Editor.Text;
            _settings.Save();
            RenderScript();
            ScrollToTop();
            Scroller.Focus(FocusState.Programmatic);
        }
        else
        {
            StopPlayback();
            Editor.Focus(FocusState.Programmatic);
        }
    }

    private void RenderScript() => MarkdownRenderer.Render(Script, Editor.Text, FontSlider.Value);

    private void ModeButton_Click(object sender, RoutedEventArgs e) => SetPresenting(!_presenting);

    // ───────────────────────── scrolling ─────────────────────────

    private void TogglePlay()
    {
        if (_playing) StopPlayback(); else StartPlayback();
    }

    private void StartPlayback()
    {
        if (!_presenting || _playing) return;
        _playing = true;
        _position = Scroller.VerticalOffset;
        _lastSet = _position;
        _clock.Restart();
        _lastTick = TimeSpan.Zero;
        CompositionTarget.Rendering += OnRendering;
        PlayIcon.Glyph = ""; // pause
    }

    private void StopPlayback()
    {
        if (!_playing) return;
        _playing = false;
        CompositionTarget.Rendering -= OnRendering;
        _clock.Stop();
        PlayIcon.Glyph = ""; // play
    }

    private void OnRendering(object? sender, object e)
    {
        var now = _clock.Elapsed;
        double dt = (now - _lastTick).TotalSeconds;
        _lastTick = now;
        if (dt <= 0 || dt > 0.25) return; // skip hitches

        // If the user scrolled with the wheel / keyboard, continue from there.
        if (Math.Abs(Scroller.VerticalOffset - _lastSet) > 3)
            _position = Scroller.VerticalOffset;

        _position += SpeedSlider.Value * dt;
        if (_position >= Scroller.ScrollableHeight)
        {
            _position = Scroller.ScrollableHeight;
            StopPlayback();
        }
        Scroller.ChangeView(null, _position, null, true);
        _lastSet = _position;
    }

    private void ScrollToTop()
    {
        _position = 0;
        _lastSet = 0;
        Scroller.ChangeView(null, 0, null, true);
    }

    private void Jump(int direction)
    {
        double step = PromptPanel.ActualHeight * 0.4 * direction;
        _position = Math.Clamp(Scroller.VerticalOffset + step, 0, Scroller.ScrollableHeight);
        _lastSet = _position;
        Scroller.ChangeView(null, _position, null, false);
    }

    private void NudgeSpeed(double delta) =>
        SpeedSlider.Value = Math.Clamp(SpeedSlider.Value + delta, SpeedSlider.Minimum, SpeedSlider.Maximum);

    private void PromptPanel_SizeChanged(object sender, SizeChangedEventArgs e) => LayoutGuide();

    private void LayoutGuide()
    {
        double h = PromptPanel.ActualHeight;
        if (h <= 0) return;
        double guideY = h * GuideFraction;
        double lineHeight = FontSlider.Value * 1.35;
        Guide.Margin = new Thickness(0, guideY - 8, 0, 0);
        Guide.Height = 16;
        // First line of text starts centered on the guide; last line can scroll up to it.
        TopSpacer.Height = Math.Max(0, guideY - lineHeight / 2);
        BottomSpacer.Height = Math.Max(0, h - guideY - lineHeight / 2);
    }

    // ───────────────────────── toolbar ─────────────────────────

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_presenting) SetPresenting(true);
        TogglePlay();
        Scroller.Focus(FocusState.Programmatic);
    }

    private void Top_Click(object sender, RoutedEventArgs e) => ScrollToTop();

    private void SpeedSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loaded) _settings.Speed = e.NewValue;
    }

    private void FontSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!_loaded) return;
        _settings.FontSize = e.NewValue;
        if (_presenting)
        {
            // Keep roughly the same place in the script after reflow.
            double ratio = Scroller.ScrollableHeight > 0 ? Scroller.VerticalOffset / Scroller.ScrollableHeight : 0;
            RenderScript();
            LayoutGuide();
            Script.UpdateLayout();
            Scroller.UpdateLayout();
            _position = ratio * Scroller.ScrollableHeight;
            _lastSet = _position;
            Scroller.ChangeView(null, _position, null, true);
        }
        else
        {
            LayoutGuide();
        }
    }

    private void OpacitySlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_loaded) ApplyOpacity();
    }

    private void CaptureToggle_Click(object sender, RoutedEventArgs e) => ApplyCaptureExclusion();

    // ───────────────────────── keyboard (window focused) ─────────────────────────

    private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (e.Key == VirtualKey.F5) { SetPresenting(!_presenting); e.Handled = true; return; }

        if (ctrl && (e.Key is VirtualKey.Add or (VirtualKey)187)) { FontSlider.Value += 2; e.Handled = true; return; }
        if (ctrl && (e.Key is VirtualKey.Subtract or (VirtualKey)189)) { FontSlider.Value -= 2; e.Handled = true; return; }

        if (!_presenting) return; // let the editor have every other key

        switch (e.Key)
        {
            case VirtualKey.Space: TogglePlay(); break;
            case VirtualKey.Escape: SetPresenting(false); break;
            case VirtualKey.Up: NudgeSpeed(+5); break;
            case VirtualKey.Down: NudgeSpeed(-5); break;
            case VirtualKey.PageUp: Jump(-1); break;
            case VirtualKey.PageDown: Jump(+1); break;
            case VirtualKey.Home: ScrollToTop(); break;
            default: return;
        }
        e.Handled = true;
    }
}
