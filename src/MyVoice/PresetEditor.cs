using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MyVoice
{
    internal sealed partial class App
    {
        static readonly string[] OriginalPhrases = Localization.DefaultPhrases("en");
        string[] currentPhrases;
        readonly TextBox[] fields = new TextBox[Preferences.PresetCount];

        string editorOrigin;
        TabItem keysTab;

        void InitializePresets()
        {
            keysTab = Get<TabItem>("Keybindings");
            Click("Edit", () => OpenEditor(false));
            Click("QuickKeys", () => OpenEditor(true));
            Click("OpenKeys", () => OpenEditor(true, "PackManager"));
            Click("Cancel", CancelEditor);
            Click("Save", SavePresets);
            Get<TabControl>("EditorTabs").SelectionChanged += (sender, e) =>
            {
                if (e.OriginalSource != sender) return;
                EndCapture();
                Label("KeyNotice").Text = "";
                Button("ClearKeys").Visibility = keysTab.IsSelected ? Visibility.Visible : Visibility.Collapsed;
                if (keysTab.IsSelected) RefreshPhraseLabels();
            };
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = new TextBox
                {
                    Height = 38, Margin = new Thickness(0, 0, 0, 8),
                    MaxLength = 200, FontSize = 15, Padding = new Thickness(8, 2, 8, 2),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                Get<Panel>("Fields").Children.Add(fields[i]);
            }
        }

        void OpenEditor(bool keys, string origin = "Home")
        {
            editorOrigin = origin;
            Page("Editor");
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].Text = currentPhrases[i];
                AutomationProperties.SetName(fields[i], TextFor("Presets.Phrase") + " " + (i + 1));
            }
            LoadKeyRows();
            Get<TabControl>("EditorTabs").SelectedItem = keys ? keysTab : Get<TabItem>("PhraseTab");
            Button("ClearKeys").Visibility = keys ? Visibility.Visible : Visibility.Collapsed;
            Label("KeyNotice").Text = keys ? keyWarning : "";
            if (keys) setKeys[Preferences.SpeakKey].Focus();
            else
            {
                fields[0].Focus();
                fields[0].SelectAll();
            }
        }

        void CancelEditor()
        {
            Page(editorOrigin);
            if (editorOrigin == "PackManager") Button("OpenKeys").Focus();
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

        void SavePresets()
        {
            EndCapture();
            foreach (var field in fields)
            {
                if (!String.IsNullOrWhiteSpace(field.Text)) continue;
                Get<TabItem>("PhraseTab").IsSelected = true;
                Label("KeyNotice").Text = TextFor("Presets.EmptyPhrase");
                field.Focus();
                return;
            }
            if (!SaveKeys()) return;
            var editedPhrases = fields.Select(field => field.Text.Trim()).ToArray();
            if (!editedPhrases.SequenceEqual(currentPhrases)) prefs.Phrases = editedPhrases;
            ShowPhrases();
            Page("Home", true);
            UpdateStatus();
        }
    }
}
