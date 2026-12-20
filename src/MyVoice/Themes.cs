using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MyVoice
{
    internal sealed partial class App
    {
        sealed class Palette
        {
            public readonly string Name, Canvas, Surface, Ink, Muted, Line, Accent, Tint;
            public string Sample { get; private set; }
            public bool IsLight { get { return Name == "Light"; } }
            public Brush CheckColor { get { return IsLight ? Brushes.DarkSlateGray : Brushes.White; } }
            public Palette(string name, string canvas, string surface, string ink, string muted,
                           string line, string accent, string tint, string sample)
            {
                Name = name;
                Canvas = canvas;
                Surface = surface;
                Ink = ink;
                Muted = muted;
                Line = line;
                Accent = accent;
                Tint = tint;
                Sample = "#" + sample;
            }
        }

        static readonly Palette[] Palettes = {
            //                     Canvas    Surface   Text      Muted     Border    Accent    Tint      Swatch
            new Palette("Dark",   "191E27", "262E3A", "E7ECF3", "B0BFCE", "475D69", "83D9CA", "293F46", "303B4D"),
            new Palette("Red",    "21191D", "312329", "F2E5E5", "C9ADB0", "744950", "F08E8B", "462B31", "D25356"),
            new Palette("Green",  "141F1C", "202F2A", "E0EEE7", "A9C3B7", "406554", "84CFA4", "254337", "39875A"),
            new Palette("Blue",   "151D2A", "202E40", "E2EBF6", "A6BBD4", "405F84", "88B9F3", "263F60", "497EC3"),
            new Palette("Pink",   "221923", "332535", "F2E4EF", "CBAEC5", "754964", "EFA0C8", "482C42", "CF6394"),
            new Palette("Purple", "1B1828", "29253B", "EBE6F6", "BDB2D5", "605080", "BCA1F4", "3B2E57", "8660BD"),
            new Palette("Light",  "F6F8F9", "FFFFFF", "192F39", "526874", "D3DEE2", "006E68", "E3F2EF", "DDE6EE")
        };

        Palette palette;
        ImageBrush wallpaper;
        bool hasBackground;
        static SolidColorBrush Paint(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex));
            brush.Freeze();
            return brush;
        }

        void InitializeThemes()
        {
            var choices = Get<Panel>("Swatches");
            var selected = Array.Find(Palettes, p => p.Name == prefs.Theme) ?? Palettes[0];
            foreach (var option in Palettes)
            {
                var choice = new RadioButton
                {
                    DataContext = option,
                    Content = TextFor("Themes." + option.Name),
                    Style = (Style)Window.Resources["Swatch"]
                };
                choice.Checked += delegate { ApplyPalette(option); };
                choices.Children.Add(choice);
                choice.IsChecked = option == selected;
            }

            Window.SourceInitialized += delegate { StyleWindow(); };
            Click("Themes", () => Page("Appearance"));
            Click("DoneThemes", () => Page("Home"));
            Click("ChoosePicture", () =>
            {
                var dialog = new OpenFileDialog
                {
                    Title = TextFor("Themes.FileDialog"),
                    Filter = "Images (*.png, *.jpg, *.jpeg, *.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
                };
                if (dialog.ShowDialog(Window) == true) SetWallpaper(dialog.FileName);
            });
            Click("RemovePicture", () => SetWallpaper(""));
            var strength = Get<Slider>("Strength");
            strength.Value = Math.Max(0, Math.Min(100, prefs.ImageStrength));
            strength.ValueChanged += delegate { UpdateWallpaper(); };
            SetWallpaper(prefs.BackgroundImage);
        }

        void ApplyPalette(Palette theme)
        {
            palette = theme;
            prefs.Theme = theme.Name;
            bool light = theme.IsLight;
            var resources = Window.Resources;
            resources["CanvasBrush"] = Paint(theme.Canvas);
            resources["Surface"] = Paint(theme.Surface);
            resources["Ink"] = Paint(theme.Ink);
            resources["ButtonInk"] = light ? Paint("233E4A") : resources["Ink"];
            resources["Muted"] = Paint(theme.Muted);
            resources["Line"] = Paint(theme.Line);
            resources["TrackBrush"] = light ? Paint("CFDBE0") : resources["Line"];
            resources["Accent"] = Paint(theme.Accent);
            resources["OnAccent"] = light ? Brushes.White : resources["CanvasBrush"];
            resources["GlowNear"] = Paint("20" + theme.Accent);
            resources["GlowMid"] = Paint("13" + theme.Accent);
            resources["GlowSoft"] = Paint("0A" + theme.Accent);
            resources["GlowEdge"] = Paint("05" + theme.Accent);
            resources["Tint"] = Paint(theme.Tint);
            resources["HoverBrush"] = Paint("19" + theme.Accent);
            resources["PressedBrush"] = Paint("30" + theme.Accent);
            resources["FocusBrush"] = light ? Paint("2793C5") : resources["Ink"];
            resources["StopBrush"] = Paint(light ? "B44D42" : "FF9987");
            resources["ReadyFill"] = light ? Paint("DFF3EB") : resources["Tint"];
            resources["ReadyInk"] = light ? Paint("09685B") : resources["Accent"];
            resources["WarningFill"] = Paint(light ? "FFEBCE" : "4E3829");
            resources["WarningInk"] = Paint(light ? "8D4807" : "FFD599");
            UpdatePanels();
            StyleWindow();
        }

        void UpdatePanels()
        {
            // Keep labels legible even at full image strength.
            hasBackground = wallpaper != null && prefs.ImageStrength > 0;
            Window.Resources["PanelFill"] = hasBackground ? Paint("DC" + palette.Canvas) : Brushes.Transparent;
            Window.Resources["EditorFill"] = hasBackground ? Paint("BE" + palette.Surface) : Window.Resources["Surface"];
            Window.Resources["HintBrush"] = hasBackground ? Window.Resources["Ink"] : Paint(palette.IsLight ? "6A7C86" : palette.Muted);
            var home = Get<Grid>("Home").Resources;
            if (hasBackground) home["Muted"] = Window.Resources["Ink"];
            else home.Remove("Muted");
        }

        static ImageBrush ReadWallpaper(string path)
        {
            using (var file = File.OpenRead(path))
            {
                // No need to keep a full-size photo in memory for a small window.
                var frame = BitmapFrame.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                int width = frame.PixelWidth, height = frame.PixelHeight;
                if ((long)width * height > 80000000) throw new InvalidDataException();
                file.Position = 0;
                var source = new BitmapImage();
                source.BeginInit();
                source.CacheOption = BitmapCacheOption.OnLoad;
                source.StreamSource = file;
                if (width >= height && width > 1920) source.DecodePixelWidth = 1920;
                if (height > width && height > 1920) source.DecodePixelHeight = 1920;
                source.EndInit();
                source.Freeze();
                return new ImageBrush(source) { Stretch = Stretch.UniformToFill };
            }
        }

        internal void SetWallpaper(string path)
        {
            bool failed = false;
            try
            {
                wallpaper = String.IsNullOrEmpty(path) ? null : ReadWallpaper(path);
                prefs.BackgroundImage = path ?? "";
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException ||
                      ex is ArgumentException || ex is FormatException || ex is InvalidDataException ||
                      ex is InvalidOperationException || ex is COMException)) throw;
                failed = true;
            }
            Get<Border>("Wallpaper").Background = Get<Border>("WallpaperPreview").Background = wallpaper;
            UpdatePictureLabels(failed);
            UpdateWallpaper();
        }

        void UpdatePictureLabels(bool failed)
        {
            var name = Label("PictureName");
            name.Text = wallpaper == null ? TextFor("Themes.NoImage") : Path.GetFileName(prefs.BackgroundImage);
            name.ToolTip = wallpaper == null ? null : prefs.BackgroundImage;
            Button("RemovePicture").IsEnabled = !String.IsNullOrEmpty(prefs.BackgroundImage);
            Get<Slider>("Strength").IsEnabled = wallpaper != null;
            Label("PictureNotice").Text = failed
                ? TextFor("Themes.InvalidImage")
                : TextFor("Themes.LocationHint");
        }

        void UpdateWallpaper()
        {
            prefs.ImageStrength = (int)Get<Slider>("Strength").Value;
            Label("StrengthLabel").Text = prefs.ImageStrength + "%";
            if (wallpaper != null) wallpaper.Opacity = prefs.ImageStrength / 100.0;
            if (hasBackground != (wallpaper != null && prefs.ImageStrength > 0)) UpdatePanels();
        }

        enum WindowAttribute
        {
            DarkMode = 20,
            CornerPreference = 33,
            CaptionColor = 35,
            TextColor = 36
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, WindowAttribute attribute, ref int value, int size);

        void StyleWindow()
        {
            var handle = new WindowInteropHelper(Window).Handle;
            if (handle == IntPtr.Zero) return;
            // Let Windows draw the frame so snapping and resizing still work.
            int round = 2, dark = palette.IsLight ? 0 : 1;
            int caption = ColorRef("CanvasBrush"), text = ColorRef("Ink");
            DwmSetWindowAttribute(handle, WindowAttribute.CornerPreference, ref round, sizeof(int));
            DwmSetWindowAttribute(handle, WindowAttribute.DarkMode, ref dark, sizeof(int));
            DwmSetWindowAttribute(handle, WindowAttribute.CaptionColor, ref caption, sizeof(int));
            DwmSetWindowAttribute(handle, WindowAttribute.TextColor, ref text, sizeof(int));
        }

        int ColorRef(string resource)
        {
            var c = ((SolidColorBrush)Window.Resources[resource]).Color;
            return c.R | (c.G << 8) | (c.B << 16);
        }
    }
}
