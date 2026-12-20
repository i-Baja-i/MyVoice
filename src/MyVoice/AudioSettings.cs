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
            Click("Refresh", () => RefreshDevices(outputsOnly: true));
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
            hear.Click += delegate
            {
                prefs.HearMyself = hear.IsChecked == true;
                UpdateStatus();
                draft.Focus();
            };
        }

        void AudioSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (refreshingDevices) return;
            if (SelectedOutput != null) prefs.Output = SelectedOutput.Id;
            if (SelectedPlayback != null) prefs.Playback = SelectedPlayback.Id;
            UpdateRoute();
        }

        void OpenMicSetup()
        {
            RefreshDevices(outputsOnly: true);
            Page("Settings");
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
                playback.ItemsSource = speech.Outputs.Where(d => !d.IsDriver).ToArray();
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
            bool installed = speech != null && speech.Outputs.Any(d => d.IsDriver);
            bool localOutput = device != null && !device.IsDriver && !device.IsCable;
            Label("TestInstructions").SetResourceReference(TextBlock.TextProperty, localOutput ? "Mic.PlaybackTest" : "Mic.TestInstructions");
            Label("PlaybackMissing").Visibility = listener == null ? Visibility.Visible : Visibility.Collapsed;

            var hear = Get<CheckBox>("HearMyself");
            hear.IsEnabled = canMonitor;
            hear.IsChecked = canMonitor && prefs.HearMyself;
            hear.ToolTip = listener == null ? TextFor("Mic.PlaybackMissing") :
                canMonitor ? TextFor("Mic.MonitorEnabledHint") + " · " + listener.DisplayName : TextFor("Mic.MonitorDisabledHint");
            Button("Preview").ToolTip = listener == null ? TextFor("Mic.PlaybackMissing") :
                TextFor("Home.PreviewHint") + " · " + listener.DisplayName;

            if (device == null)
            {
                ShowRoute(TextFor("Home.MicSetup"), TextFor("Mic.NoOutput"), TextFor("Mic.MissingTitle"),
                    TextFor("Mic.MissingHint"));
            }
            else if (device.IsDefault)
            {
                ShowRoute(TextFor("Mic.LocalPlayback"), TextFor("Mic.WindowsOutput"), TextFor("Mic.LocalTitle"), LocalPlaybackAdvice(installed));
            }
            else if (localOutput)
            {
                ShowRoute(TextFor("Mic.Output"), device.Name, device.Name, TextFor("Mic.PlaybackHint"));
            }
            else if (device.IsCable && device.RecordingName == null)
            {
                ShowRoute(TextFor("Mic.CableOutput"), device.Name, TextFor("Mic.CheckCable"),
                    TextFor("Mic.MissingInputHint"));
            }
            else
            {
                string micName = device.IsCable ? device.RecordingName : "Microphone (MyVoice)";
                ShowRoute(TextFor("Mic.ChatInput"), micName, micName,
                    TextFor("Mic.ChatHint"));
            }

            UpdateStatus();
        }

        string LocalPlaybackAdvice(bool installed)
        {
            var cable = speech.Outputs.Find(d => d.IsCable);
            if (cable != null)
                return String.Format(TextFor("Mic.SelectCableHint"), cable.Name);
            if (installed)
                return TextFor("Mic.SelectDriverHint");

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
