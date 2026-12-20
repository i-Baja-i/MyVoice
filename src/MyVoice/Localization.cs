using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Resources;

namespace MyVoice
{
    internal static class Localization
    {
        public static readonly string[] MenuCodes = { "en", "ja", "ru", "es" };
        static readonly string[] PhraseKeys = {
            "Quick.Yes", "Quick.No", "Quick.Wait", "Quick.Thanks", "Quick.Typing", "Quick.Repeat"
        };

        static readonly Dictionary<string, string> Samples = Read("VoiceSamples");
        static readonly Dictionary<string, Dictionary<string, string>> Menus =
            MenuCodes.ToDictionary(code => code, code => Read("Strings." + code));

        static Dictionary<string, string> Read(string name)
        {
            var strings = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".resources"))
            using (var reader = new ResourceReader(stream))
            {
                foreach (DictionaryEntry entry in reader)
                    strings.Add((string)entry.Key, (string)entry.Value);
            }
            return strings;
        }

        public static Dictionary<string, string> Menu(string code)
        {
            return Menus[MenuCodes.Contains(code) ? code : "en"];
        }

        public static string[] DefaultPhrases(string code)
        {
            var strings = Menu(code);
            return PhraseKeys.Select(key => strings[key]).ToArray();
        }

        public static string Sample(string code, string name)
        {
            string template;
            if (!Samples.TryGetValue(code ?? "en", out template)) template = Samples["fallback"];
            return String.Format(template, name);
        }
    }
}
