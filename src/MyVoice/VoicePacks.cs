using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Json = System.Collections.Generic.Dictionary<string, object>;

namespace MyVoice
{
    internal static class PiperPack
    {
        public static Voice[] Read(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || !Regex.IsMatch(path, @"^[A-Za-z]:\\") ||
                !path.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase) ||
                path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !File.Exists(path))
                throw new InvalidDataException("Select a local Piper .onnx model.");
            var config = new FileInfo(path + ".json");
            if (!config.Exists)
                throw new FileNotFoundException("Missing configuration", config.Name);
            if (config.Length > 2 * 1024 * 1024)
                throw new InvalidDataException("The configuration file is too large.");

            var serializer = new JavaScriptSerializer();
            var data = serializer.Deserialize<Json>(File.ReadAllText(config.FullName));
            if (data == null || !data.ContainsKey("espeak") || !data.ContainsKey("phoneme_id_map") ||
                (data.ContainsKey("phoneme_type") && (string)data["phoneme_type"] != "espeak"))
                throw new NotSupportedException();
            int count = Convert.ToInt32(data["num_speakers"]);
            if (count < 1 || count > 1024) throw new InvalidDataException("Invalid number of speakers.");

            var espeak = (Json)data["espeak"];
            string language = (string)espeak["voice"];
            if (String.IsNullOrEmpty(language)) throw new InvalidDataException("Missing eSpeak language.");
            string locale = data.ContainsKey("language") ? (string)((Json)data["language"])["code"] : language;
            string label = Path.GetFileNameWithoutExtension(path);
            if (label.StartsWith(locale + "-", StringComparison.OrdinalIgnoreCase)) label = label.Substring(locale.Length + 1);
            label = Regex.Replace(label, "-(x_low|low|medium|high)$", "").Replace('_', ' ');

            // Newer Piper voices can group sounds together. Our player reads one character at a time.
            var sounds = (Json)data["phoneme_id_map"];
            string[] groups = sounds.Keys.Where(key => key.Length > 1 && !Char.IsSurrogatePair(key, 0)).ToArray();
            foreach (string group in groups) sounds.Remove(group);
            string adjusted = groups.Length == 0 ? null : serializer.Serialize(data);

            var speakers = data.ContainsKey("speaker_id_map") ? data["speaker_id_map"] as Json : null;
            var names = new Dictionary<int, string>();
            if (speakers != null)
                foreach (var pair in speakers) names[Convert.ToInt32(pair.Value)] = pair.Key;
            var result = new Voice[count];
            for (int i = 0; i < count; i++)
            {
                string speaker;
                if (!names.TryGetValue(i, out speaker)) speaker = (i + 1).ToString(CultureInfo.InvariantCulture);
                string name = locale.Replace('_', '-') + " · " + label;
                if (count > 1) name += " · " + speaker;
                result[i] = new Voice("local-pack:" + i + ":" + path, name)
                {
                    Language = language.Split('-', '_')[0],
                    SpeakerIndex = i,
                    SpokenName = count > 1 ? label + " " + speaker : label,
                    ModelPath = path,
                    CustomConfig = adjusted
                };
            }
            return result;
        }
    }

    internal sealed partial class App
    {
        CancellationTokenSource checkingPack;

        void InitializePacks()
        {
            Click("Packs", () =>
            {
                Label("PackNotice").Text = "";
                ShowPacks();
                Page("PackManager");
            });
            Click("DonePacks", () => Page("Home"));
            Click("FindPacks", () => Open("https://rhasspy.github.io/piper-samples/", ""));
            Button("AddPack").Click += async delegate
            {
                var dialog = new OpenFileDialog
                {
                    Title = TextFor("Packs.FileDialog"),
                    Filter = "Piper model (*.onnx)|*.onnx"
                };
                if (dialog.ShowDialog(Window) == true) await AddPackAsync(dialog.FileName);
            };
            Window.Closing += delegate { CancelPackCheck(); };
        }

        void CancelPackCheck()
        {
            if (checkingPack != null) checkingPack.Cancel();
        }

        void LoadPacks()
        {
            prefs.VoicePacks = (prefs.VoicePacks ?? new string[0]).Where(p => !String.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (string path in prefs.VoicePacks)
            {
                try { speech.Voices.AddRange(PiperPack.Read(path)); }
                catch (Exception) { } // Keep a moved pack in the list so it can still be removed.
            }
        }

        internal async Task AddPackAsync(string path)
        {
            if (checkingPack != null) return;
            var notice = Label("PackNotice");
            if (prefs.VoicePacks.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                notice.Text = TextFor("Packs.Duplicate");
                return;
            }

            var check = checkingPack = new CancellationTokenSource();
            Button("AddPack").IsEnabled = Get<Panel>("PackList").IsEnabled = false;
            notice.Text = TextFor("Packs.Checking");
            try
            {
                var voices = await Task.Run(() =>
                {
                    var pack = PiperPack.Read(path);
                    speech.CheckPack(pack[0], check.Token);
                    return pack;
                });
                if (check.IsCancellationRequested) return;
                prefs.VoicePacks = prefs.VoicePacks.Concat(new[] { path }).ToArray();
                prefs.Voice = voices[0].Id;
                prefs.VoiceLanguage = voices[0].Language;
                RefreshDevices();
                ShowPacks();
                notice.Text = String.Format(TextFor("Packs.Added"), voices[0].Name);
            }
            catch (Exception ex)
            {
                if (!check.IsCancellationRequested)
                    notice.Text = ex is FileNotFoundException ? String.Format(TextFor("Packs.MissingConfig"), ((FileNotFoundException)ex).FileName) :
                        ex is NotSupportedException ? TextFor("Packs.Unsupported") : TextFor("Packs.InvalidModel");
            }
            finally
            {
                checkingPack = null;
                check.Dispose();
                Button("AddPack").IsEnabled = Get<Panel>("PackList").IsEnabled = true;
            }
        }

        void RemovePack(string path)
        {
            if (SelectedVoice != null && SelectedVoice.ModelPath == path)
            {
                prefs.Voice = Voice.DefaultId;
                prefs.VoiceLanguage = "";
            }
            prefs.VoicePacks = prefs.VoicePacks.Where(p => p != path).ToArray();
            speech.ReleasePack();
            RefreshDevices();
            ShowPacks();
            Label("PackNotice").Text = TextFor("Packs.Removed");
        }

        void ShowPacks()
        {
            var list = Get<Panel>("PackList");
            list.Children.Clear();
            Label("EmptyPacks").Visibility = prefs.VoicePacks.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (string path in prefs.VoicePacks)
            {
                var voices = speech.Voices.Where(v => v.ModelPath == path).ToList();
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 9) };
                var remove = new Button { Content = TextFor("Common.Remove"), Style = (Style)Window.Resources["Link"] };
                remove.Click += delegate { RemovePack(path); };
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                var details = new StackPanel { ToolTip = path };
                string title = voices.Count == 0 ? TextFor("Packs.Unavailable") : voices[0].Name;
                if (voices.Count > 1) title += "  (" + String.Format(TextFor("Packs.Speakers"), voices.Count) + ")";
                details.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                var location = new TextBlock { Text = path, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
                location.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                details.Children.Add(location);
                row.Children.Add(details);
                list.Children.Add(row);
            }
        }
    }
}
