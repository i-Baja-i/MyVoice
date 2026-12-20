using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;

namespace MyVoice
{
    internal sealed partial class App
    {
        [STAThread]
        public static void Main()
        {
            var application = new Application();
            try { application.Run(new App(Preferences.Load()).Window); }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "MyVoice"); }
        }

        public readonly Window Window;
        readonly Preferences prefs;
        PronunciationRules pronunciations;
        Speech speech;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
        readonly Queue<string> queue = new Queue<string>();
        readonly TextBox draft;
        readonly ComboBox output, playback, voice;
        readonly Slider speed, volume, playbackVolume;
        string last = "", active = "";
        bool previewing;
        const int QueueLimit = 20;

        T Get<T>(string name) where T : class { return (T)Window.FindName(name); }
        Button Button(string name) { return Get<Button>(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }
        void Click(string name, Action action) { Button(name).Click += delegate { action(); }; }

        public App(Preferences settings, Speech engine = null)
        {
            prefs = settings;
            speech = engine;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window = (Window)XamlReader.Load(stream);
            draft = Get<TextBox>("Draft");
            output = Get<ComboBox>("Output");
            playback = Get<ComboBox>("Playback");
            voice = Get<ComboBox>("Voice");
            speed = Get<Slider>("Speed");
            volume = Get<Slider>("Volume");
            playbackVolume = Get<Slider>("PlaybackVolume");

            InitializeLanguages();
            InitializeTitleBar();
            InitializeControls();
            InitializeThemes();
            InitializePresets();
            InitializeDevices();
            InitializePacks();
            timer.Tick += CheckPlayback;
            Window.PreviewKeyDown += KeyDown;
            Window.ContentRendered += delegate { draft.Focus(); };
            Window.Closed += OnClosed;

            ShowPhrases();
            UpdatePin();
            RefreshDevices();
        }

        void OnClosed(object sender, EventArgs e)
        {
            Stop();
            if (speech != null) speech.Dispose();

            try
            {
                prefs.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show(TextFor("Errors.Save") + " " + ex.Message, "MyVoice");
            }
        }

        void InitializeControls()
        {
            speed.Value = prefs.Speed;
            volume.Value = prefs.Volume;
            playbackVolume.Value = prefs.PlaybackVolume < 0 ? prefs.Volume : prefs.PlaybackVolume;
            speed.ValueChanged += delegate { UpdateLevels(); };
            volume.ValueChanged += delegate { UpdateLevels(); };
            playbackVolume.ValueChanged += delegate { UpdateLevels(); };
            draft.TextChanged += delegate
            {
                Label("Hint").Visibility = draft.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                Label("Count").Text = draft.Text.Length + " / " + draft.MaxLength;
            };
            Click("Speak", Submit);
            Click("Stop", Stop);
            Click("Repeat", () => Send(last));
            Click("Preview", () => Preview(false));

            Click("Words", () =>
            {
                var rules = Get<TextBox>("Rules");
                rules.Text = prefs.Rules;
                Page("Dictionary");
                rules.Focus();
            });
            Click("CancelRules", () => Page("Home"));
            Click("SaveRules", SaveRules);
            Label("ProductVersion").Text = "MyVoice " + ProductInfo.Version;
            Click("About", () =>
            {
                Page("Licenses");
                ShowNotice("THIRD_PARTY_NOTICES.md");
            });
            Click("ShowCredits", () => ShowNotice("THIRD_PARTY_NOTICES.md"));
            Click("ShowLicense", () => ShowNotice("LICENSE"));
            Click("LicenseFolder", () => Open(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"voice\licenses"), ""));
            Click("DoneLicenses", () => Page("PackManager"));
        }

        void ShowNotice(string file)
        {
            var text = Get<TextBox>("NoticeText");
            try { text.Text = File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, file)); }
            catch (IOException ex) { text.Text = ex.Message; }
            catch (UnauthorizedAccessException ex) { text.Text = ex.Message; }
            text.ScrollToHome();
        }

        void SaveRules()
        {
            string rules = Get<TextBox>("Rules").Text;
            try
            {
                pronunciations = new PronunciationRules(rules);
            }
            catch (FormatException)
            {
                MessageBox.Show(Window, TextFor("Pronunciation.InvalidRule"), "MyVoice");
                return;
            }

            prefs.Rules = rules;
            Page("Home");
        }

        void Page(string name, bool keysReady = false)
        {
            if (name != "PackManager") CancelPackCheck();
            EndCapture();
            if (name != "Home") shortcuts.Clear();
            else if (!keysReady) RestoreShortcuts();
            foreach (string page in new[] { "Home", "Settings", "Editor", "Dictionary", "Appearance", "PackManager", "Licenses" })
                Get<Grid>(page).Visibility = name == page ? Visibility.Visible : Visibility.Collapsed;
            UpdateNavigation();
            if (name == "Home") draft.Focus();
            if (name == "Settings") output.Focus();
        }

        void KeyDown(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (capturing >= 0)
            {
                e.Handled = true;
                if (!e.IsRepeat) CaptureKey(key, Keyboard.Modifiers);
                return;
            }
            if (e.Key == Key.Escape)
            {
                if (voice.IsDropDownOpen || output.IsDropDownOpen || playback.IsDropDownOpen ||
                    menuLanguage.IsDropDownOpen || voiceLanguage.IsDropDownOpen) return;
                if (timer.IsEnabled) Stop();
                else Page("Home");
                e.Handled = true;
                return;
            }
            if (Get<Grid>("Home").Visibility != Visibility.Visible) return;
            Action action = null;
            int code = PresetKeys.Code(key, Keyboard.Modifiers);
            int index = code == 0 ? -1 : Array.IndexOf(prefs.Bindings, code);
            if (index >= 0 && !shortcuts.Active(index))
                action = () => Send(currentPhrases[index]);
            else if (key == Key.R && Keyboard.Modifiers == ModifierKeys.Control)
                action = () => Send(last);
            else if (key == Key.Return && draft.IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.None)
                action = Submit;
            if (action == null) return;
            e.Handled = true;
            if (!e.IsRepeat) action();
        }

        void UpdateLevels()
        {
            prefs.Speed = (int)speed.Value;
            prefs.Volume = (int)volume.Value;
            prefs.PlaybackVolume = (int)playbackVolume.Value;
            Label("SpeedLabel").Text = prefs.Speed == 0 ? TextFor("Home.NormalSpeed") : prefs.Speed.ToString("+0;-0");
            Label("VolumeLabel").Text = prefs.Volume + "%";
            Label("PlaybackVolumeLabel").Text = prefs.PlaybackVolume + "%";
            UpdateStatus();
        }

        void CheckPlayback(object sender, EventArgs e)
        {
            try
            {
                if (!speech.Completed)
                {
                    Label("Status").Text = PlaybackStatus();
                    return;
                }

                timer.Stop();
                active = "";
                previewing = false;
                string warning = speech.MonitorWarning;
                PlayNext();
                if (active == "" && warning != null) Label("Help").Text = TextFor(warning);
            }
            catch (Exception ex)
            {
                PlaybackError(ex);
            }
        }

        string PlaybackStatus()
        {
            string state = "Status.Preparing";
            if (speech.Playing) state = previewing ? "Home.Preview" : "Status.Speaking";
            state = TextFor(state);
            if (queue.Count > 0) state += " · " + queue.Count + " " + TextFor("Home.Queued");
            return state;
        }

        string IdleStatus()
        {
            if (SelectedVoice == null) return TextFor("Status.NoVoice");
            if (SelectedOutput == null) return TextFor("Status.SetupNeeded");
            if (volume.Value == 0) return MonitorDevice == null ? TextFor("Status.Muted") : TextFor("Status.PlaybackOnly");
            if (SelectedOutput.IsDefault) return TextFor("Status.LocalOnly");
            if (SelectedOutput.IsCable && SelectedOutput.RecordingName == null) return TextFor("Status.CheckMic");
            return TextFor("Status.Ready");
        }

        void UpdateStatus()
        {
            bool busy = active != "";
            bool ready = SelectedVoice != null && SelectedOutput != null && (volume.Value > 0 || MonitorDevice != null);
            Label("Status").Text = busy ? PlaybackStatus() : IdleStatus();
            Label("Status").SetResourceReference(TextBlock.ForegroundProperty, ready ? "ReadyInk" : "WarningInk");
            Get<Border>("StatusBox").SetResourceReference(Border.BackgroundProperty, ready ? "ReadyFill" : "WarningFill");
            Label("SpeakLabel").Text = TextFor(busy ? "Home.Enqueue" : "Home.Speak");
            Label("Help").Text = busy ? TextFor("Home.Current") + " · " + active.Replace('\r', ' ').Replace('\n', ' ') : TextFor("Home.EnterHint");
            Button("Stop").IsEnabled = busy;
            Button("Repeat").IsEnabled = last != "";
            Button("Preview").IsEnabled = !busy && SelectedVoice != null && SelectedPlayback != null && playbackVolume.Value > 0;
            Button("Setup").IsEnabled = !busy;
            Button("TestOutput").IsEnabled = busy || (SelectedVoice != null && SelectedOutput != null && volume.Value > 0);
            Button("TestOutput").Content = TextFor(busy ? "Home.Stop" : "Mic.TestOutput");
            Button("CableAction").IsEnabled = !busy && !installingCable;
            Button("Refresh").IsEnabled = !busy && !installingCable;
            output.IsEnabled = playback.IsEnabled = !busy;
            UpdateNavigation();
            volume.IsEnabled = !busy;
            playbackVolume.IsEnabled = !busy;
            Button("Edit").IsEnabled = !busy;
        }

        void UpdateNavigation()
        {
            var visible = Get<Grid>("Home").Visibility == Visibility.Visible && active == "";
            Get<Panel>("TitleMenu").Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        void Preview(bool testOutput)
        {
            var device = testOutput ? SelectedOutput : SelectedPlayback;
            int level = testOutput ? prefs.Volume : prefs.PlaybackVolume;
            if (active != "" || SelectedVoice == null || device == null || level <= 0) return;
            previewing = true;
            active = SelectedVoice.PreviewText;
            try
            {
                speech.Start(SelectedVoice.PreviewSpeech, SelectedVoice, device, prefs.Speed, level, preview: true);
                timer.Start();
                UpdateStatus();
            }
            catch (Exception ex) { PlaybackError(ex); }
        }

        void Submit()
        {
            string message = draft.Text.Trim();
            if (Send(message)) draft.Clear();
        }

        bool Send(string message)
        {
            draft.Focus();
            if (String.IsNullOrWhiteSpace(message)) return false;
            if (SelectedOutput == null || SelectedVoice == null)
            {
                OpenMicSetup();
                return false;
            }
            if (volume.Value == 0 && MonitorDevice == null)
            {
                volume.Focus();
                return false;
            }
            if (queue.Count >= QueueLimit)
            {
                Label("Help").Text = TextFor("Home.QueueFull");
                return false;
            }
            queue.Enqueue(message);
            if (!timer.IsEnabled) return PlayNext();

            UpdateStatus();
            return true;
        }

        bool PlayNext()
        {
            if (queue.Count == 0)
            {
                UpdateStatus();
                return true;
            }
            try
            {
                active = queue.Dequeue();
                if (pronunciations == null) pronunciations = new PronunciationRules(prefs.Rules);
                speech.Start(pronunciations.Apply(active), SelectedVoice, SelectedOutput, prefs.Speed, prefs.Volume,
                    monitor: MonitorDevice, monitorVolume: prefs.PlaybackVolume);
                last = active;
                timer.Start();
                UpdateStatus();
                return true;
            }
            catch (Exception ex) { PlaybackError(ex); return false; }
        }

        void PlaybackError(Exception ex)
        {
            if (!previewing && draft.Text.Length == 0) draft.Text = active;
            Stop();
            MessageBox.Show(Window, TextFor("Errors.Playback") + "\n\n" + ex.Message, "MyVoice");
        }

        void Stop()
        {
            bool playing = active != "";
            timer.Stop();
            queue.Clear();
            active = "";
            previewing = false;
            if (playing)
            {
                try { speech.Stop(); }
                catch (Exception)
                {
                    speech.Dispose();
                    speech = null;
                    RefreshDevices();
                }
            }
            UpdateStatus();
            draft.Focus();
        }
    }
}
