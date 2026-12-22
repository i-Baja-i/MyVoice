using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace MyVoice
{
    internal sealed partial class App
    {
        readonly PresetKeys shortcuts = new PresetKeys();
        readonly Button[] setKeys = new Button[Preferences.BindingCount], clearKeys = new Button[Preferences.BindingCount];
        readonly TextBlock[] bindingLabels = new TextBlock[Preferences.BindingCount];
        readonly int[] edited = new int[Preferences.BindingCount];
        int capturing = -1;
        string keyWarning = "";

        void InitializeKeybindings()
        {
            Window.SourceInitialized += delegate
            {
                shortcuts.Attach(HwndSource.FromHwnd(new WindowInteropHelper(Window).Handle), index =>
                {
                    if (Get<Grid>("Home").Visibility == Visibility.Visible)
                        RunBinding(index);
                });
                RestoreShortcuts();
            };
            Window.Closing += delegate { shortcuts.Clear(); };
            Window.Deactivated += delegate { EndCapture(); };

            Click("ClearKeys", () =>
            {
                EndCapture();
                Array.Clear(edited, 0, edited.Length);
                Get<CheckBox>("BackgroundKeys").IsChecked = false;
                for (int i = 0; i < edited.Length; i++) UpdateBinding(i);
                Label("KeyNotice").Text = "";
            });
            UpdateKeyHints();
        }

        void RunBinding(int index)
        {
            switch (index)
            {
                case Preferences.SpeakKey: Submit(); break;
                case Preferences.StopKey: if (timer.IsEnabled) Stop(); break;
                case Preferences.RepeatKey: if (last != "") Send(last); break;
                case Preferences.PreviewKey: Preview(false); break;
                case Preferences.HearKey: if (CanMonitor) SetMonitor(!prefs.HearMyself); break;
                case Preferences.PinKey: TogglePin(); break;
                default: Send(currentPhrases[index]); break;
            }
        }

        string BindingName(int index)
        {
            switch (index)
            {
                case Preferences.SpeakKey: return TextFor("Home.Speak");
                case Preferences.StopKey: return TextFor("Home.Stop");
                case Preferences.RepeatKey: return TextFor("Home.Repeat");
                case Preferences.PreviewKey: return TextFor("Home.Preview");
                case Preferences.HearKey: return TextFor("Home.HearMyself");
                case Preferences.PinKey: return TextFor("Header.Pin");
                default: return (index + 1) + "   " + fields[index].Text.Trim();
            }
        }

        string ShortcutHelp()
        {
            if (keyWarning != "") return keyWarning;
            string key = PresetKeys.Label(prefs.Bindings[Preferences.SpeakKey]);
            return key == "" ? TextFor("Keys.Hint") : String.Format(TextFor("Keys.SpeakHint"), key);
        }

        string KeyTip(Control control, int index, string text)
        {
            string key = PresetKeys.Label(prefs.Bindings[index]);
            AutomationProperties.SetAcceleratorKey(control, key);
            return key == "" ? text : text + "  (" + key + ")";
        }

        void UpdateKeyHints()
        {
            Button("Speak").ToolTip = KeyTip(Button("Speak"), Preferences.SpeakKey, TextFor("Home.SpeakHint"));
            Button("Stop").ToolTip = KeyTip(Button("Stop"), Preferences.StopKey, TextFor("Home.StopHint"));
            Button("Repeat").ToolTip = KeyTip(Button("Repeat"), Preferences.RepeatKey, TextFor("Home.RepeatHint"));
        }

        void RefreshPhraseLabels()
        {
            for (int i = 0; i < Preferences.PresetCount; i++) UpdateBinding(i);
        }

        void LoadKeyRows()
        {
            Get<CheckBox>("BackgroundKeys").IsChecked = prefs.BackgroundKeys;
            Array.Copy(prefs.Bindings, edited, edited.Length);
            var actions = Get<Panel>("KeyActions");
            var phrases = Get<Panel>("KeyPhrases");
            actions.Children.Clear();
            phrases.Children.Clear();
            for (int i = 0; i < edited.Length; i++)
            {
                int index = i;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4), Height = 27 };
                var clear = clearKeys[i] = new Button
                {
                    Content = TextFor("Presets.Clear"),
                    Width = 78,
                    Style = (Style)Window.Resources["Link"],
                    Padding = new Thickness(2),
                    Margin = new Thickness(4, 0, 0, 0)
                };
                DockPanel.SetDock(clear, Dock.Right);
                clear.Click += delegate
                {
                    EndCapture();
                    edited[index] = 0;
                    UpdateBinding(index);
                    Label("KeyNotice").Text = "";
                };
                var assign = setKeys[i] = new Button
                {
                    Width = 158,
                    Margin = new Thickness(9, 0, 0, 0),
                    Padding = new Thickness(2),
                    FontSize = 13,
                    ToolTip = TextFor("Presets.CaptureHint")
                };
                DockPanel.SetDock(assign, Dock.Right);
                assign.Click += delegate
                {
                    EndCapture();
                    assign.Focus();
                    capturing = index;
                    assign.SetResourceReference(Control.ForegroundProperty, "Accent");
                    assign.Content = TextFor("Presets.Capture");
                    Label("KeyNotice").Text = TextFor("Presets.CaptureHint");
                };
                assign.LostKeyboardFocus += delegate { if (capturing == index) EndCapture(); };
                row.Children.Add(clear);
                row.Children.Add(assign);
                row.Children.Add(bindingLabels[i] = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                (i < Preferences.PresetCount ? phrases : actions).Children.Add(row);
                UpdateBinding(i);
            }
            Get<ScrollViewer>("KeyScroll").ScrollToTop();
        }

        void RestoreShortcuts()
        {
            keyWarning = "";
            if (!prefs.BackgroundKeys) return;
            int failed = shortcuts.Register(prefs.Bindings);
            if (failed >= 0)
            {
                keyWarning = String.Format(TextFor("Presets.AppOnly"), PresetKeys.Label(prefs.Bindings[failed]));
                Label("Help").Text = keyWarning;
            }
        }

        void UpdateBinding(int i)
        {
            string name = BindingName(i);
            bindingLabels[i].ToolTip = bindingLabels[i].Text = name;
            AutomationProperties.SetName(clearKeys[i], String.Format(TextFor("Presets.ClearHint"), name));
            bool assigned = edited[i] != 0;
            var button = setKeys[i];
            button.Content = assigned ? PresetKeys.Label(edited[i]) : TextFor("Presets.Assign");
            button.SetResourceReference(Control.ForegroundProperty, assigned ? "ButtonInk" : "Muted");
            AutomationProperties.SetName(button, String.Format(TextFor("Presets.ShortcutHint"), name, button.Content));
            clearKeys[i].IsEnabled = assigned;
        }

        void EndCapture()
        {
            if (capturing < 0) return;
            UpdateBinding(capturing);
            capturing = -1;
            Label("KeyNotice").Text = "";
        }

        internal void CaptureKey(Key key, ModifierKeys modifiers)
        {
            if (capturing < 0 || PresetKeys.Modifier(key)) return;
            if (key == Key.Tab) { EndCapture(); return; }
            int code = key == Key.Back || key == Key.Delete ? 0 : PresetKeys.Code(key, modifiers);
            if (code == 0 && key != Key.Back && key != Key.Delete) return;
            string error = PresetKeys.Validate(code);
            if (error != null) error = TextFor(error);
            int other = Array.IndexOf(edited, code);
            if (code != 0 && other >= 0 && other != capturing)
            {
                string name = other < Preferences.PresetCount ? TextFor("Presets.Phrase") + " " + (other + 1) : BindingName(other);
                error = String.Format(TextFor("Presets.Duplicate"), name);
            }
            if (error != null) { Label("KeyNotice").Text = error; return; }
            edited[capturing] = code;
            EndCapture();
        }

        bool SaveKeys()
        {
            bool background = Get<CheckBox>("BackgroundKeys").IsChecked == true;
            int failed = background ? shortcuts.Register(edited) : -1;
            if (failed >= 0)
            {
                keysTab.IsSelected = true;
                Label("KeyNotice").Text = String.Format(TextFor("Presets.Conflict"), PresetKeys.Label(edited[failed]));
                setKeys[failed].Focus();
                return false;
            }
            keyWarning = "";
            prefs.BackgroundKeys = background;
            prefs.Bindings = (int[])edited.Clone();
            UpdateKeyHints();
            UpdatePin();
            UpdateRoute();
            return true;
        }
    }
}
