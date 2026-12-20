using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Controls;

namespace MyVoice
{
    internal sealed partial class App
    {
        ComboBox menuLanguage, voiceLanguage;

        string TextFor(string key)
        {
            return (string)Window.FindResource(key);
        }

        void LoadStrings(string code)
        {
            prefs.AppLanguage = Localization.MenuCodes.Contains(code) ? code : "en";
            foreach (var entry in Localization.Menu(prefs.AppLanguage))
                Window.Resources[entry.Key] = entry.Value;
            titleMenuWidth = 0;
            SetCompactMenu(false);
        }

        void InitializeLanguages()
        {
            menuLanguage = Get<ComboBox>("AppLanguage");
            voiceLanguage = Get<ComboBox>("VoiceLanguage");
            LoadStrings(prefs.AppLanguage);
            menuLanguage.ItemsSource = new Dictionary<string, string> {
                { "en", "English" }, { "ja", "日本語" }, { "ru", "Русский" }, { "es", "Español" }
            };
            menuLanguage.SelectedValue = prefs.AppLanguage;
            menuLanguage.SelectionChanged += delegate
            {
                if (menuLanguage.SelectedItem == null) return;
                LoadStrings(((KeyValuePair<string, string>)menuLanguage.SelectedItem).Key);
                UpdateLanguages();
                UpdatePin();
                UpdateLevels();
                UpdateRoute();
                UpdatePictureLabels(false);
                foreach (RadioButton swatch in Get<Panel>("Swatches").Children)
                    swatch.Content = TextFor("Themes." + ((Palette)swatch.DataContext).Name);
                foreach (Button button in clearKeys) button.Content = TextFor("Presets.Clear");
                ShowPacks();
                Label("PackNotice").Text = "";
            };
            voiceLanguage.SelectionChanged += delegate
            {
                if (refreshingDevices || voiceLanguage.SelectedItem == null) return;
                prefs.VoiceLanguage = ((KeyValuePair<string, string>)voiceLanguage.SelectedItem).Key;
                UpdateVoiceMenu();
                UpdateStatus();
            };
        }

        string LanguageName(string code)
        {
            switch (code)
            {
                case "en": return TextFor("Languages.English");
                case "ja": return TextFor("Languages.Japanese");
                case "ru": return TextFor("Languages.Russian");
                case "es": return TextFor("Languages.Spanish");
            }
            try { return CultureInfo.GetCultureInfo(code).NativeName; }
            catch (CultureNotFoundException) { return code; }
        }

        void UpdateLocalOption()
        {
            var local = speech.Outputs.Find(device => device.IsDefault);
            if (local != null) local.DisplayName = TextFor("Mic.LocalOption");
        }

        void UpdateLanguages()
        {
            bool wasRefreshing = refreshingDevices;
            refreshingDevices = true;
            try
            {
                UpdateLocalOption();
                var available = new Dictionary<string, string> { { "", TextFor("Languages.All") } };
                var codes = speech.Voices.Select(v => v.Language).Distinct().ToArray();
                foreach (string code in Localization.MenuCodes.Concat(codes).Distinct())
                    if (codes.Contains(code)) available.Add(code, LanguageName(code));
                if (prefs.VoiceLanguage == null || !available.ContainsKey(prefs.VoiceLanguage)) prefs.VoiceLanguage = "";

                voiceLanguage.ItemsSource = available;
                voiceLanguage.SelectedValue = prefs.VoiceLanguage;
                UpdateVoiceMenu();
            }
            finally { refreshingDevices = wasRefreshing; }
        }

        void UpdateVoiceMenu()
        {
            var voices = speech.Voices.Where(v => prefs.VoiceLanguage == "" ||
                v.Language == prefs.VoiceLanguage).ToArray();
            foreach (var item in voices)
            {
                if (item.GenderKey != null)
                    item.DisplayName = LanguageName(item.Language) + " · " + TextFor(item.GenderKey) + " · " + item.Name;
                else if (item.AccentKey != null)
                    item.DisplayName = item.Name + " · " + TextFor(item.AccentKey);
            }

            var selected = voices.FirstOrDefault(v => v.Id == prefs.Voice) ?? voices.FirstOrDefault();
            voice.ItemsSource = voices;
            voice.SelectedItem = selected;
            if (selected != null) prefs.Voice = selected.Id;
            ShowPhrases();
        }
    }
}
