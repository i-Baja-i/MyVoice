using System;
using System.Collections.Generic;
using System.Linq;
#if !LINUX
using System.Speech.Synthesis;
#endif

namespace MyVoice
{
    internal static class VoiceCatalog
    {
        public static List<Voice> Load(VoiceWorker worker)
        {
            var voices = Bundled(worker);
#if !LINUX
            AddWindowsVoices(voices);
#endif
            return voices;
        }

        // The preview generator only needs the voices we ship.
        public static List<Voice> Bundled(VoiceWorker worker)
        {
            var voices = new List<Voice>();
            bool kokoro = worker.HasKokoro;
            if (kokoro)
            {
                voices.AddRange(new[]
                {
                    new Voice(Voice.DefaultId, "Bella · US"),
                    new Voice("kokoro-3", "Heart · US"),
                    new Voice("kokoro-7", "Nova · US"),
                    new Voice("kokoro-10", "Sky · US"),
                    new Voice("kokoro-9", "Sarah · US"),
                    new Voice("kokoro-21", "Emma · UK"),
                    new Voice("kokoro-1", "Aoede · US") { PreviewPronunciation = "A E D" },
                    new Voice("kokoro-4", "Jessica · US"),
                    new Voice("kokoro-5", "Kore · US") { PreviewPronunciation = "Corey" },
                    new Voice("kokoro-22", "Isabella · UK") { PreviewPronunciation = "Iz-uh-bella" },
                    new Voice("kokoro-37", "Alpha") { AccentKey = "Languages.JapaneseAccent" },
                    new Voice("kokoro-40", "Tebukuro") { AccentKey = "Languages.JapaneseAccent", PreviewPronunciation = "Teh-boo-koo-roh" },
                    new Voice("kokoro-39", "Nezumi") { AccentKey = "Languages.JapaneseAccent", PreviewPronunciation = "Neh-zoo-mee" },
                    new Voice("kokoro-38", "Gongitsune") { AccentKey = "Languages.JapaneseAccent", PreviewPronunciation = "Gon-ghee-tsoo-neh" }
                });
            }

            var piper = new[]
            {
                new Voice("local-natasha", "Natasha") { AccentKey = "Languages.RussianAccent" },
                new Voice("local-lj", "LJ · Light (US)") { PreviewPronunciation = "L J" },
                new Voice("local-ru-natasha", "Natasha") { GenderKey = "Languages.Female", Language = "ru", SampleName = "Natasha-RU", SpokenName = "Наташи" },
                new Voice("local-ru-denis", "Denis") { GenderKey = "Languages.Male", Language = "ru", SampleName = "Denis-RU", SpokenName = "Дениса" }
            };
            voices.AddRange(piper.Where(v => worker.HasPiper(v.Id)));

            if (kokoro)
            {
                if (worker.HasJapanese)
                {
                    voices.Add(new Voice("kokoro-ja-37", "Alpha") { GenderKey = "Languages.Female", Language = "ja", SampleName = "Alpha-JP", SpokenName = "アルファ" });
                    voices.Add(new Voice("kokoro-ja-41", "Kumo") { GenderKey = "Languages.Male", Language = "ja", SampleName = "Kumo-JP", SpokenName = "クモ" });
                }
                voices.Add(new Voice("kokoro-28", "Dora") { GenderKey = "Languages.Female", Language = "es", SampleName = "Dora-ES", SpokenName = "Dora" });
                voices.Add(new Voice("kokoro-29", "Alex") { GenderKey = "Languages.Male", Language = "es", SampleName = "Alex-ES", SpokenName = "Álex" });
            }

            return voices;
        }

#if !LINUX
        static void AddWindowsVoices(List<Voice> voices)
        {
            try
            {
                using (var synth = new SpeechSynthesizer())
                {
                    var installed = synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo);
                    foreach (var info in installed.OrderByDescending(v => v.Gender == VoiceGender.Female))
                    {
                        string label = info.Name.Replace("Microsoft ", "").Replace(" Desktop", "");
                        voices.Add(new Voice(info.Name, label)
                        {
                            Language = info.Culture.TwoLetterISOLanguageName,
                            SpokenName = label
                        });
                    }
                }
            }
            catch (Exception) { } // Bundled voices still work if Windows speech is unavailable.
        }
#endif
    }
}
