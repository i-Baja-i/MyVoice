using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace MyVoice
{
    public sealed class Preferences
    {
        public const int PresetCount = 6;
        public const string DefaultRules = "weirbo = weir beau";

        public string Output, Playback = AudioDevice.WindowsDefault, Voice;
        public string[] VoicePacks = new string[0];
        public string AppLanguage = "en", VoiceLanguage = "";
        public int Speed, Volume = 100;
        // Older profiles used one volume for both devices.
        public int PlaybackVolume = -1;
        public bool Pin, HearMyself;
        public string Theme = "Dark", BackgroundImage = "";
        public int ImageStrength = 65;
        public string Rules = DefaultRules;
        public string[] Phrases = Localization.DefaultPhrases("en");
        public int[] Bindings = new int[PresetCount];
        public bool BackgroundKeys;

        static readonly string PathName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyVoice", "settings.xml");

        public static Preferences Load()
        {
            try
            {
                using (var file = File.OpenRead(PathName))
                {
                    var data = (Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(file);
                    if (data.Phrases == null || data.Phrases.Length != PresetCount || data.Phrases.Any(String.IsNullOrWhiteSpace))
                        data.Phrases = new Preferences().Phrases;
                    if (data.Bindings == null || data.Bindings.Length != data.Phrases.Length)
                        data.Bindings = new int[data.Phrases.Length];
                    for (int i = 0; i < data.Bindings.Length; i++)
                    {
                        int code = data.Bindings[i];
                        if (PresetKeys.Validate(code) != null || Array.IndexOf(data.Bindings, code) != i)
                            data.Bindings[i] = 0;
                    }
                    return data;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
            return new Preferences();
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));
            using (var file = File.Create(PathName))
                new XmlSerializer(typeof(Preferences)).Serialize(file, this);
        }
    }
}
