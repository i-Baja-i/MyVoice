using System;
using System.ComponentModel;

namespace MyVoice
{
    internal abstract class MenuOption : INotifyPropertyChanged
    {
        public readonly string Id, Name;
        string displayName;

        protected MenuOption(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string DisplayName
        {
            get { return displayName ?? Name; }
            set
            {
                if (displayName == value) return;
                displayName = value;
                var changed = PropertyChanged;
                if (changed != null) changed(this, new PropertyChangedEventArgs("DisplayName"));
            }
        }

        public override string ToString() { return DisplayName; }
    }

    internal sealed class AudioDevice : MenuOption
    {
        public const string WindowsDefault = "local-playback";
        public readonly string Adapter;
        public string RecordingName;

        public AudioDevice(string id, string name, string adapter = null) : base(id, name)
        {
            Adapter = adapter;
        }

        public bool IsDefault { get { return Id == WindowsDefault; } }
        public bool IsEndpoint { get { return Id.StartsWith(Cable.Prefix, StringComparison.Ordinal); } }
        public bool IsCable { get { return IsEndpoint && (Cable.IsCable(Adapter) || Cable.IsCable(Name)); } }
        public bool IsDriver { get { return !IsDefault && !IsEndpoint; } }
    }

    internal sealed class Voice : MenuOption
    {
        public const string DefaultId = "kokoro-2";
        public string Language = "en";
        public string ModelPath, SampleName, SpokenName, CustomConfig;
        public string PreviewPronunciation;
        public string GenderKey, AccentKey;
        public int SpeakerIndex;

        public Voice(string id, string name) : base(id, name)
        {
            SampleName = name.Split(' ')[0];
        }

        public string PreviewText { get { return Localization.Sample(Language, SpokenName ?? SampleName); } }

        public string PreviewSpeech
        {
            get
            {
                var text = PreviewPronunciation == null ? PreviewText : Localization.Sample(Language, PreviewPronunciation);
                // Natasha's English model drops the voiced "th" in both "this" and "the".
                return Id == "local-natasha" ? text.Replace("th", "d") : text;
            }
        }
    }
}
