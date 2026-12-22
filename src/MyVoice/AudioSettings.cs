using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MyVoice
{
    internal sealed partial class App
    {
        bool refreshingDevices;
        AudioDevice SelectedOutput { get { return output.SelectedItem as AudioDevice; } }
        AudioDevice SelectedPlayback { get { return playback.SelectedItem as AudioDevice; } }

        AudioDevice MonitorDevice
        {
            get { return prefs.HearMyself && prefs.PlaybackVolume > 0 && CanMonitor ? SelectedPlayback : null; }
        }

        bool CanMonitor
        {
            get { return SelectedOutput != null && SelectedPlayback != null && SelectedOutput.Id != SelectedPlayback.Id; }
        }

        Voice SelectedVoice { get { return voice.SelectedItem as Voice; } }

        void InitializeDevices()
        {
            Click("Setup", OpenMicSetup);
            Click("Done", () => Page("Home"));
            Click("Refresh", RefreshSetup);
            Click("CableAction", CableAction);
            Click("CableSite", () => Open(CableInstaller.Website, ""));
            Click("TestOutput", () => { if (timer.IsEnabled) Stop(); else Preview(true); });
            Click("Recording", () => Open(Path.Combine(Environment.SystemDirectory, "control.exe"), "mmsys.cpl,,1"));

            output.SelectionChanged += AudioSelectionChanged;
            playback.SelectionChanged += AudioSelectionChanged;
            voice.SelectionChanged += delegate
            {
                if (refreshingDevices || SelectedVoice == null) return;
                prefs.Voice = SelectedVoice.Id;
                ShowPhrases();
            };

            var hear = Get<CheckBox>("HearMyself");
            hear.Click += delegate { SetMonitor(hear.IsChecked == true); };
        }

        void SetMonitor(bool enabled)
        {
            prefs.HearMyself = enabled;
            Get<CheckBox>("HearMyself").IsChecked = enabled;
            UpdateStatus();
            draft.Focus();
        }

        void AudioSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (refreshingDevices) return;
            if (SelectedOutput != null) prefs.Output = SelectedOutput.Id;
            if (SelectedPlayback != null) prefs.Playback = SelectedPlayback.Id;
            UpdateRoute();
            ShowCableOptions();
        }

        void OpenMicSetup()
        {
            Page("Settings");
            RefreshSetup();
        }

        bool installingCable;
        bool cableInstalled;
        bool cableCheckFailed;
        bool multipleCables;
        AudioDevice suggestedCable;

        void RefreshSetup()
        {
            RefreshDevices(outputsOnly: true);
            suggestedCable = null;
            cableCheckFailed = output.ItemsSource == null || speech.CableError != null;
            if (!cableCheckFailed)
            {
                try
                {
                    var devices = speech.Outputs.Where(Cable.IsStandardCable).ToList();
                    var paired = devices.Where(d => d.RecordingName != null).ToList();
                    // Newer versions expose both CABLE Input and a separate 16-channel output.
                    var preferred = paired.Where(d => d.Name.StartsWith("CABLE Input (",
                        StringComparison.OrdinalIgnoreCase)).ToList();
                    suggestedCable = paired.Count == 1 ? paired[0] : preferred.Count == 1 ? preferred[0] : null;
                    multipleCables = paired.Count > 1 && suggestedCable == null;
                    cableInstalled = devices.Count != 0 || CableInstaller.Installed() ||
                        Cable.List(0, 2 | 8).Any(Cable.IsStandardCable) ||
                        Cable.List(1, 1 | 2 | 8).Any(Cable.IsStandardCable);
                }
                catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException ||
                    ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
                {
                    cableCheckFailed = true;
                }
            }
            ShowCableOptions();
        }

        void ShowCableOptions()
        {
            var action = Button("CableAction");
            bool selected = SelectedOutput != null && Cable.IsStandardCable(SelectedOutput) &&
                SelectedOutput.RecordingName != null;
            Get<Border>("CablePanel").Visibility = selected ? Visibility.Collapsed : Visibility.Visible;
            string hint;
            action.Visibility = Visibility.Collapsed;
            if (installingCable) hint = "Cable.Running";
            else if (cableCheckFailed) hint = "Cable.Refresh";
            else if (suggestedCable != null)
            {
                hint = "Cable.Existing";
                action.Content = TextFor("Cable.Use");
                action.Visibility = Visibility.Visible;
            }
            else if (multipleCables) hint = "Cable.Existing";
            else if (cableInstalled) hint = "Cable.Disabled";
            else if (CableInstaller.Bundled)
            {
                hint = "Cable.Optional";
                action.Content = TextFor("Cable.Install");
                action.Visibility = Visibility.Visible;
            }
            else hint = "Cable.Download";
            Label("CableNotice").Text = TextFor(hint);
        }

        async void CableAction()
        {
            if (installingCable || timer.IsEnabled || cableCheckFailed) return;
            var suggested = suggestedCable;
            RefreshSetup();
            if (cableCheckFailed) return;
            if (suggested != null)
            {
                if (suggestedCable != null && suggestedCable.Id == suggested.Id)
                    output.SelectedItem = suggestedCable;
                return;
            }
            if (cableInstalled || !CableInstaller.Bundled) return;

            if (MessageBox.Show(Window, TextFor("Cable.Confirm"), "VB-CABLE", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;

            RefreshSetup();
            if (cableInstalled || cableCheckFailed) return;
            installingCable = true;
            ShowCableOptions();
            UpdateStatus();
            try
            {
                bool launched = await CableInstaller.Launch();
                MessageBox.Show(Window, TextFor(launched ? "Cable.Restart" : "Cable.Damaged"), "VB-CABLE");
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // The user declined the Windows permission prompt.
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window, TextFor("Cable.Failed") + "\n\n" + ex.Message, "VB-CABLE");
            }
            finally
            {
                installingCable = false;
                RefreshSetup();
            }
        }

        void Open(string path, string args)
        {
            try { Process.Start(new ProcessStartInfo(path, args) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(Window, ex.Message, "MyVoice"); }
        }

        void RefreshDevices(bool outputsOnly = false)
        {
            refreshingDevices = true;
            try
            {
                if (speech == null) speech = new Speech();
                speech.RefreshOutputs();
                if (!outputsOnly || voice.ItemsSource == null)
                {
                    speech.RefreshVoices();
                    LoadPacks();
                    UpdateLanguages();
                }
                else UpdateLocalOption();
                output.ItemsSource = speech.Outputs.ToArray();
                playback.ItemsSource = speech.Outputs.ToArray();
                // Keep a missing device's ID so reconnecting it restores the right route.
                output.SelectedItem = String.IsNullOrEmpty(prefs.Output) ? speech.Outputs.FirstOrDefault() :
                    speech.Outputs.Find(d => d.Id == prefs.Output);
                playback.SelectedItem = speech.Outputs.Find(d => d.Id == prefs.Playback);
                if (SelectedOutput != null) prefs.Output = SelectedOutput.Id;
                UpdateRoute();
            }
            catch (Exception ex)
            {
                output.ItemsSource = null;
                playback.ItemsSource = null;
                voice.ItemsSource = null;
                UpdateRoute();
                Label("Advice").Text = TextFor("Errors.Speech") + " " + ex.Message;
            }
            finally { refreshingDevices = false; }
            UpdateLevels();
        }

        void UpdateRoute()
        {
            var device = SelectedOutput;
            var listener = SelectedPlayback;
            bool canMonitor = CanMonitor;
            bool localOutput = device != null && !device.IsCable;
            Label("TestInstructions").SetResourceReference(TextBlock.TextProperty, localOutput ? "Mic.PlaybackTest" : "Mic.TestInstructions");
            Label("PlaybackMissing").Visibility = listener == null ? Visibility.Visible : Visibility.Collapsed;

            var hear = Get<CheckBox>("HearMyself");
            hear.IsEnabled = canMonitor;
            hear.IsChecked = canMonitor && prefs.HearMyself;
            hear.ToolTip = KeyTip(hear, Preferences.HearKey, listener == null ? TextFor("Mic.PlaybackMissing") :
                canMonitor ? TextFor("Mic.MonitorEnabledHint") + " · " + listener.DisplayName : TextFor("Mic.MonitorDisabledHint"));
            Button("Preview").ToolTip = KeyTip(Button("Preview"), Preferences.PreviewKey, listener == null ? TextFor("Mic.PlaybackMissing") :
                TextFor("Home.PreviewHint") + " · " + listener.DisplayName);

            if (device == null)
            {
                ShowRoute(TextFor("Home.MicSetup"), TextFor("Mic.NoOutput"), TextFor("Mic.MissingTitle"),
                    TextFor("Mic.MissingHint"));
            }
            else if (device.IsDefault)
            {
                ShowRoute(TextFor("Mic.LocalPlayback"), TextFor("Mic.WindowsOutput"), TextFor("Mic.LocalTitle"), LocalPlaybackAdvice());
            }
            else if (localOutput)
            {
                ShowRoute(TextFor("Mic.Output"), device.Name, device.Name, TextFor("Mic.PlaybackHint"));
            }
            else if (device.RecordingName == null)
            {
                ShowRoute(TextFor("Mic.CableOutput"), device.Name, TextFor("Mic.CheckCable"),
                    TextFor("Mic.MissingInputHint"));
            }
            else
            {
                ShowRoute(TextFor("Mic.ChatInput"), device.RecordingName, device.RecordingName,
                    TextFor("Mic.ChatHint"));
            }

            UpdateStatus();
        }

        string LocalPlaybackAdvice()
        {
            var cable = speech.Outputs.Find(d => d.IsCable);
            if (cable != null)
                return String.Format(TextFor("Mic.SelectCableHint"), cable.Name);

            return speech.CableError ??
                TextFor("Mic.NoCableHint");
        }

        void ShowRoute(string caption, string route, string micName, string advice)
        {
            Label("RouteCaption").Text = caption;
            Label("Route").Text = route;
            Label("Route").ToolTip = route;
            Label("MicName").Text = micName;
            Label("Advice").Text = advice;
        }
    }
}
