using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace MyVoice
{
    internal sealed partial class App
    {
        static readonly string[] OriginalPhrases = Localization.DefaultPhrases("en");
        string[] currentPhrases;
        readonly TextBox[] fields = new TextBox[Preferences.PresetCount];
        readonly PresetKeys shortcuts = new PresetKeys();
        readonly Button[] setKeys = new Button[Preferences.PresetCount], clearKeys = new Button[Preferences.PresetCount];
        readonly int[] edited = new int[Preferences.PresetCount];
        int capturing = -1;
        string keyWarning = "";

        void InitializePresets()
        {
            Window.SourceInitialized += delegate
            {
                shortcuts.Attach(HwndSource.FromHwnd(new WindowInteropHelper(Window).Handle), index =>
                {
                    if (Get<Grid>("Home").Visibility == Visibility.Visible)
                        Send(currentPhrases[index]);
                });
                RestoreShortcuts();
            };
            Window.Closing += delegate { shortcuts.Clear(); };
            Window.Deactivated += delegate { EndCapture(); };

            Click("Edit", () =>
            {
                Label("KeyNotice").Text = keyWarning;
                Get<CheckBox>("BackgroundKeys").IsChecked = prefs.BackgroundKeys;
                for (int i = 0; i < fields.Length; i++)
                {
                    fields[i].Text = currentPhrases[i];
                    edited[i] = prefs.Bindings[i];
                    UpdateBinding(i);
                }
                Page("Editor");
                fields[0].Focus();
                fields[0].SelectAll();
            });
            Click("Cancel", () => Page("Home"));
            Click("Save", SavePresets);

            for (int i = 0; i < fields.Length; i++)
            {
                int index = i;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6), Height = 36 };
                fields[i] = new TextBox { MaxLength = 200, FontSize = 15, Padding = new Thickness(8, 2, 8, 2), VerticalContentAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(fields[i], TextFor("Presets.Phrase") + " " + (i + 1));
                var clear = clearKeys[i] = new Button
                {
                    Content = TextFor("Presets.Clear"),
                    Width = 54,
                    Style = (Style)Window.Resources["Link"],
                    Padding = new Thickness(2),
                    Margin = new Thickness(4, 0, 0, 0)
                };
                DockPanel.SetDock(clear, Dock.Right);
                AutomationProperties.SetName(clear, String.Format(TextFor("Presets.ClearHint"), i + 1));
                clear.Click += delegate
                {
                    EndCapture();
                    edited[index] = 0;
                    UpdateBinding(index);
                    Label("KeyNotice").Text = "";
                };
                var assign = setKeys[i] = new Button
                {
                    Width = 134,
                    Margin = new Thickness(9, 0, 0, 0),
                    Padding = new Thickness(2),
                    FontSize = 13,
                    ToolTip = "Press Esc to cancel or Backspace to clear."
                };
                DockPanel.SetDock(assign, Dock.Right);
                assign.Click += delegate
                {
                    EndCapture();
                    assign.Focus();
                    capturing = index;
                    assign.Content = TextFor("Presets.Capture");
                    Label("KeyNotice").Text = TextFor("Presets.CaptureHint");
                };
                assign.LostKeyboardFocus += delegate { if (capturing == index) EndCapture(); };
                row.Children.Add(clear);
                row.Children.Add(assign);
                row.Children.Add(fields[i]);
                Get<Panel>("Fields").Children.Add(row);
            }
        }

        void ShowPhrases()
        {
            // A saved phrase is the user's wording. Only switch the built-in set.
            currentPhrases = prefs.Phrases.SequenceEqual(OriginalPhrases) && SelectedVoice != null
                ? Localization.DefaultPhrases(SelectedVoice.Language) : prefs.Phrases;

            var panel = Get<Panel>("Quick");
            panel.Children.Clear();
            for (int i = 0; i < currentPhrases.Length; i++)
            {
                string phrase = currentPhrases[i], shortcut = PresetKeys.Label(prefs.Bindings[i]);
                var contents = new StackPanel();
                contents.Children.Add(new TextBlock { Text = phrase, TextTrimming = TextTrimming.CharacterEllipsis });
                if (shortcut != "")
                {
                    var caption = new TextBlock { Text = shortcut, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
                    caption.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                    contents.Children.Add(caption);
                }
                var button = new Button
                {
                    Content = contents,
                    Height = 39,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(4),
                    Padding = new Thickness(12, 0, 12, 0),
                    ToolTip = shortcut == "" ? phrase : phrase + "  (" + shortcut + ")"
                };
                AutomationProperties.SetName(button, phrase);
                AutomationProperties.SetAcceleratorKey(button, shortcut);
                button.Click += delegate { Send(phrase); };
                panel.Children.Add(button);
            }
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
            bool assigned = edited[i] != 0;
            var button = setKeys[i];
            button.Content = assigned ? PresetKeys.Label(edited[i]) : TextFor("Presets.Assign");
            AutomationProperties.SetName(button, String.Format(TextFor("Presets.ShortcutHint"), i + 1, button.Content));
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
            if (key == Key.Escape) { EndCapture(); return; }
            int code = key == Key.Back || key == Key.Delete ? 0 : PresetKeys.Code(key, modifiers);
            string error = PresetKeys.Validate(code);
            if (error != null) error = TextFor(error);
            int other = Array.IndexOf(edited, code);
            if (code != 0 && other >= 0 && other != capturing)
                error = String.Format(TextFor("Presets.Duplicate"), other + 1);
            if (error != null) { Label("KeyNotice").Text = error; return; }
            edited[capturing] = code;
            EndCapture();
        }

        void SavePresets()
        {
            EndCapture();
            foreach (var field in fields)
            {
                if (!String.IsNullOrWhiteSpace(field.Text)) continue;
                Label("KeyNotice").Text = TextFor("Presets.EmptyPhrase");
                field.Focus();
                return;
            }
            bool background = Get<CheckBox>("BackgroundKeys").IsChecked == true;
            int failed = background ? shortcuts.Register(edited) : -1;
            if (failed >= 0)
            {
                Label("KeyNotice").Text = String.Format(TextFor("Presets.Conflict"), PresetKeys.Label(edited[failed]));
                setKeys[failed].Focus();
                return;
            }
            keyWarning = "";
            prefs.BackgroundKeys = background;
            prefs.Bindings = (int[])edited.Clone();
            var editedPhrases = fields.Select(field => field.Text.Trim()).ToArray();
            if (!editedPhrases.SequenceEqual(currentPhrases)) prefs.Phrases = editedPhrases;
            ShowPhrases();
            Page("Home", true);
            UpdateStatus();
        }
    }
}
