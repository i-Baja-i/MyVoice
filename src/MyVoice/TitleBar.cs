using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Shell;

namespace MyVoice
{
    internal sealed partial class App
    {
        const int ResizeEdge = 5;
        Button maximize;
        Image appIcon;
        Panel titleBar;
        double titleMenuWidth;
        bool overMaximize;

        void InitializeTitleBar()
        {
            maximize = Button("Maximize");
            appIcon = Get<Image>("AppIcon");
            titleBar = Get<Panel>("TitleBar");
            WindowChrome.SetWindowChrome(Window, new WindowChrome
            {
                CaptionHeight = Get<Grid>("Layout").RowDefinitions[0].Height.Value - ResizeEdge,
                ResizeBorderThickness = new Thickness(ResizeEdge),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
            Window.SourceInitialized += delegate
            {
                var source = HwndSource.FromHwnd(new WindowInteropHelper(Window).Handle);
                source.AddHook(CaptionHitTest);
            };
            Window.StateChanged += delegate
            {
                bool full = Window.WindowState == WindowState.Maximized;
                Get<Grid>("Layout").Margin = full ? MaximizedInset() : new Thickness(0);
                maximize.Content = full ? "\uE923" : "\uE922";
                maximize.SetResourceReference(Control.ToolTipProperty, full ? "Header.Restore" : "Header.Maximize");
            };
            Click("Minimize", () => SystemCommands.MinimizeWindow(Window));
            Click("Maximize", () =>
            {
                if (Window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(Window);
                else SystemCommands.MaximizeWindow(Window);
            });
            Click("Close", () => SystemCommands.CloseWindow(Window));
            Click("Pin", TogglePin);

            // Use the width of the actual translated menu, including the Settings icon.
            var slot = Get<Grid>("MenuSlot");
            Get<Panel>("TitleMenu").SizeChanged += (sender, e) =>
            {
                if (Button("Themes").ContentTemplate != null || e.NewSize.Width == 0) return;
                titleMenuWidth = e.NewSize.Width;
                SetCompactMenu(slot.ActualWidth < titleMenuWidth);
            };
            slot.SizeChanged += (sender, e) => SetCompactMenu(e.NewSize.Width < titleMenuWidth);
        }

        void SetCompactMenu(bool compact)
        {
            var icons = (DataTemplate)Window.Resources["TitleGlyph"];
            Button("Themes").ContentTemplate = Button("Words").ContentTemplate = compact ? icons : null;
            Button("Packs").ContentTemplate = compact ? icons : (DataTemplate)Window.Resources["SettingsLabel"];
        }

        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int index);

        Thickness MaximizedInset()
        {
            // A maximized window extends past the work area by its resize border.
            const int SM_CXSIZEFRAME = 32, SM_CXPADDEDBORDER = 92;
            int frame = GetSystemMetrics(SM_CXSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
            return new Thickness(frame / System.Windows.Media.VisualTreeHelper.GetDpi(Window).DpiScaleX);
        }

        void TogglePin()
        {
            prefs.Pin = !prefs.Pin;
            UpdatePin();
        }

        void UpdatePin()
        {
            Window.Topmost = prefs.Pin;
            var pin = Button("Pin");
            AutomationProperties.SetName(pin, TextFor(prefs.Pin ? "Header.Unpin" : "Header.Pin"));
            pin.ToolTip = KeyTip(pin, Preferences.PinKey, TextFor(prefs.Pin ? "Header.Unpin" : "Header.PinHint"));
            pin.SetResourceReference(Control.ForegroundProperty, prefs.Pin ? "Accent" : "Ink");
            Label("PinIcon").Text = prefs.Pin ? "\uE77A" : "\uE718";
        }

        // Windows needs to know where the maximize button is to show Snap Layouts.
        IntPtr CaptionHitTest(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_NCHITTEST = 0x84, WM_NCMOUSEMOVE = 0xA0, WM_NCMOUSELEAVE = 0x2A2, WM_MOUSEMOVE = 0x200;
            const int HTMAXBUTTON = 9, HTSYSMENU = 3, HTTOP = 12, HTRIGHT = 11, HTTOPRIGHT = 14;
            if (message == WM_NCMOUSEMOVE || message == WM_NCMOUSELEAVE || message == WM_MOUSEMOVE)
            {
                bool hover = message == WM_NCMOUSEMOVE && wParam == (IntPtr)HTMAXBUTTON;
                if (hover == overMaximize) return IntPtr.Zero;
                overMaximize = hover;
                if (hover) maximize.SetResourceReference(Control.BackgroundProperty, "HoverBrush");
                else maximize.ClearValue(Control.BackgroundProperty);
            }
            if (message != WM_NCHITTEST || !maximize.IsLoaded) return IntPtr.Zero;

            int packed = unchecked((int)lParam.ToInt64());
            var screen = new Point((short)packed, (short)(packed >> 16));
            var point = titleBar.PointFromScreen(screen);
            if (point.Y > titleBar.ActualHeight) return IntPtr.Zero;
            if (Window.WindowState == WindowState.Normal && point.X >= titleBar.ActualWidth - 3 * maximize.ActualWidth)
            {
                // The outer edges of the caption buttons still resize the window.
                bool right = point.X >= titleBar.ActualWidth - ResizeEdge;
                if (point.Y < ResizeEdge || right)
                {
                    handled = true;
                    return (IntPtr)(point.Y >= ResizeEdge ? HTRIGHT : right ? HTTOPRIGHT : HTTOP);
                }
            }
            if (new Rect(maximize.RenderSize).Contains(maximize.PointFromScreen(screen)))
            {
                handled = true;
                return (IntPtr)HTMAXBUTTON;
            }
            if (new Rect(appIcon.RenderSize).Contains(appIcon.PointFromScreen(screen)))
            {
                handled = true;
                return (IntPtr)HTSYSMENU;
            }
            return IntPtr.Zero;
        }
    }
}
