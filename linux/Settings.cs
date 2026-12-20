using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using System;
using System.Linq;

namespace MyVoice;

public partial class MainWindow
{
    static readonly string[] ThemeNames = { "Dark", "Red", "Green", "Blue", "Pink", "Purple", "Light" };
    static readonly string[] Accents = { "#7544D9", "#BD3D50", "#167858", "#295FBF", "#AB377A", "#9138CF", "#6834C3" };

    void RenderSettings()
    {
        foreach (var pair in Localization.Menu(profile.Language)) Resources[pair.Key] = pair.Value;
        int index = Math.Clamp(profile.Theme, 0, ThemeNames.Length - 1);
        bool light = ThemeNames[index] == "Light";
        RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        var accent = Color.Parse(Accents[index]);
        Resources["Canvas"] = Brush.Parse(light ? "#F5F4FB" : "#101019");
        Resources["Card"] = Brush.Parse(light ? "#FFFFFF" : "#1B1B29");
        Resources["Ink"] = Brush.Parse(light ? "#19172B" : "#F6F5FF");
        Resources["Accent"] = new SolidColorBrush(accent);
        Resources["Edge"] = new SolidColorBrush(accent, 0.58);

        var names = new[] { "English", "Japanese", "Russian", "Spanish" };
        foreach (var voice in catalog)
        {
            int code = Array.IndexOf(Localization.MenuCodes, voice.Language);
            string locale = voice.AccentKey != null ? TextFor(voice.AccentKey) :
                code < 0 ? voice.Language : TextFor("Languages." + names[code]);
            voice.DisplayName = $"{voice.Name}  ·  {locale}";
        }
        Voices.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Voice>(
            (voice, _) => new TextBlock { Text = voice.DisplayName, TextTrimming = TextTrimming.CharacterEllipsis });
        var labels = profile.Phrases ?? Localization.DefaultPhrases(profile.Language);
        Presets.Children.Clear();
        for (int i = 0; i < labels.Length; i++)
        {
            string phrase = labels[i];
            var button = new Button
            {
                Content = new TextBlock { Text = phrase, TextTrimming = TextTrimming.CharacterEllipsis },
                HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(3)
            };
            ToolTip.SetTip(button, phrase + "  " + profile.Shortcuts[i]);
            button.Click += (_, _) => Enqueue(phrase);
            Presets.Children.Add(button);
        }
        ShowLevels();
        ShowRoute();
    }

    void CreateEditors()
    {
        InterfaceLanguage.ItemsSource = new[] { "English", "日本語", "Русский", "Español" };
        for (int i = 0; i < 6; i++)
        {
            int slot = i;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,155"), ColumnSpacing = 10 };
            phrases[i] = new TextBox { MaxLength = 300 };
            keys[i] = new Button { HorizontalAlignment = HorizontalAlignment.Stretch };
            keys[i].Click += (_, _) =>
            {
                capturing = slot;
                ShowKeys();
                Status.Text = TextFor("Presets.CaptureHint");
            };
            Grid.SetColumn(keys[i], 1);
            row.Children.Add(phrases[i]);
            row.Children.Add(keys[i]);
            Editors.Children.Add(row);
        }
    }

    void ShowKeys()
    {
        for (int i = 0; i < 6; i++)
            keys[i].Content = capturing == i ? TextFor("Presets.Capture") : bindings[i] ?? TextFor("Presets.Assign");
    }

    void EditSettings()
    {
        if (Options.IsVisible) { CloseSettings(); return; }
        InterfaceLanguage.SelectedIndex = Array.IndexOf(Localization.MenuCodes, profile.Language);
        Palette.ItemsSource = ThemeNames.Select(name => TextFor("Themes." + name)).ToList();
        Palette.SelectedIndex = profile.Theme;
        Rules.Text = profile.Rules;
        var labels = profile.Phrases ?? Localization.DefaultPhrases(profile.Language);
        for (int i = 0; i < 6; i++) phrases[i].Text = labels[i];
        profile.Shortcuts.CopyTo(bindings, 0);
        ShowKeys();
        Home.IsVisible = false;
        Options.IsVisible = true;
        SettingsButton.Content = TextFor("Common.Cancel");
    }

    void ApplySettings()
    {
        var labels = phrases.Select(box => box.Text?.Trim()).ToArray();
        if (labels.Any(string.IsNullOrWhiteSpace)) { Error("Presets.EmptyPhrase"); return; }
        try { pronunciation = new PronunciationRules(Rules.Text); }
        catch (FormatException) { Error("Pronunciation.InvalidRule"); return; }

        profile.Phrases = labels.SequenceEqual(Localization.DefaultPhrases(profile.Language)) ? null : labels;
        profile.Rules = Rules.Text;
        bindings.CopyTo(profile.Shortcuts, 0);
        profile.Language = Localization.MenuCodes[Math.Max(0, InterfaceLanguage.SelectedIndex)];
        profile.Theme = Palette.SelectedIndex;
        RenderSettings();
        CloseSettings();
        Save();
    }

    void CloseSettings()
    {
        capturing = -1;
        Options.IsVisible = false;
        Home.IsVisible = true;
        SettingsButton.Content = TextFor("Header.Settings");
        Status.Text = TextFor(audio.Connected ? "Status.Ready" : "Status.CheckMic");
        Draft.Focus();
    }

    void HandleKeys(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift) return;
        string binding = new KeyGesture(e.Key, e.KeyModifiers).ToString();
        if (capturing >= 0)
        {
            e.Handled = true;
            if (e.Key == Key.Back) bindings[capturing] = null;
            else if (e.Key != Key.Escape)
            {
                if (e.Key is Key.Enter or Key.Tab || e.Key == Key.R && e.KeyModifiers == KeyModifiers.Control)
                { Error("Presets.ReservedKey"); return; }
                if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0 &&
                    e.Key is not (>= Key.F1 and <= Key.F12) and not (>= Key.NumPad0 and <= Key.NumPad9))
                { Error("Presets.ModifierRequired"); return; }
                int other = Array.IndexOf(bindings, binding);
                if (other >= 0 && other != capturing)
                { Status.Text = string.Format(TextFor("Presets.Duplicate"), other + 1); return; }
                bindings[capturing] = binding;
            }
            capturing = -1;
            ShowKeys();
            Status.Text = TextFor("Header.Settings");
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (Options.IsVisible) CloseSettings();
            else Cancel();
        }
        else if (Options.IsVisible) return;
        else if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && Draft.IsFocused) Submit();
        else if (e.Key == Key.R && e.KeyModifiers == KeyModifiers.Control) Enqueue(last);
        else
        {
            int slot = Array.IndexOf(profile.Shortcuts, binding);
            if (slot < 0) return;
            Enqueue((profile.Phrases ?? Localization.DefaultPhrases(profile.Language))[slot]);
        }
        e.Handled = true;
    }
}
