using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MyVoice
{
    internal class Speech : IDisposable
    {
        public readonly List<AudioDevice> Outputs = new List<AudioDevice>();
        public List<Voice> Voices { get; private set; }
        public string CableError;

        readonly string voiceFolder;
        readonly VoiceWorker worker;
        readonly object playback = new object();

        ClipCache clips = new ClipCache();
        SoundPlayer player;
        CancellationTokenSource cancellation;
        Task current;
        public volatile bool Playing;
        public volatile string MonitorWarning;

        public Speech(string folder = null)
        {
            voiceFolder = folder ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "voice");
            worker = new VoiceWorker(voiceFolder);
        }

        public void ReleasePack()
        {
            worker.Dispose();
            clips = new ClipCache();
        }

        internal void CheckPack(Voice voice, CancellationToken token)
        {
            using (var probe = new VoiceWorker(voiceFolder))
            {
                byte[] sample = probe.Generate(voice.PreviewText, voice, 0, token);
                if (sample.Length < 1000 || !Array.Exists(sample, b => b != 0))
                    throw new InvalidDataException("The model didn’t produce any audio. Check the matching configuration.");
            }
        }

        public void RefreshOutputs()
        {
            Outputs.Clear();
            string mic = Microphone.Find();
            if (mic != null) Outputs.Add(new AudioDevice(mic, "MyVoice microphone"));
            Outputs.Add(new AudioDevice(AudioDevice.WindowsDefault, "Windows default"));
            CableError = null;
            try
            {
                var playbackDevices = Cable.List(0);
                Outputs.AddRange(playbackDevices.OrderByDescending(d => d.IsCable).ThenBy(d => d.Name));
                var cables = playbackDevices.FindAll(d => d.IsCable);
                if (cables.Count == 0) return;

                var inputs = Cable.List(1).FindAll(d => d.IsCable);
                foreach (var cable in cables)
                    cable.RecordingName = Cable.Match(cable, inputs);
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                CableError = "Windows could not list audio devices. Refresh to retry. " + ex.Message;
            }
        }

        public void RefreshVoices()
        {
            Voices = VoiceCatalog.Load(worker);
        }

        static readonly char[] PhraseBreaks = { '.', '!', '?', ',', ';', '。', '、', '！', '？' };

        internal static IEnumerable<string> Split(string text, int maxLength = 170)
        {
            text = Regex.Replace(text, @"\s+", " ").Trim();
            int start = 0;

            // Start speaking before the rest of a long message is ready.
            while (text.Length - start > maxLength)
            {
                int end = start + maxLength - 1;
                int cut = text.LastIndexOfAny(PhraseBreaks, end, maxLength);
                if (cut < start + Math.Min(45, maxLength / 3)) cut = text.LastIndexOf(' ', end, maxLength);
                if (cut <= start) cut = end;
                if (Char.IsHighSurrogate(text[cut])) cut--;

                yield return text.Substring(start, cut - start + 1).TrimEnd();
                start = cut + 1;
                if (text[start] == ' ') start++;
            }
            if (start < text.Length) yield return text.Substring(start);
        }

        public byte[] Generate(string text, Voice voice, int speed, CancellationToken token)
        {
            if (VoiceWorker.IsOffline(voice.Id))
                return worker.Generate(text, voice, speed, token);
            worker.Dispose();
            using (var synth = new SpeechSynthesizer())
            using (var buffer = new MemoryStream())
            {
                synth.SelectVoice(voice.Id);
                synth.Rate = speed;
                synth.SetOutputToAudioStream(buffer, new SpeechAudioFormatInfo(Pcm.SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                synth.Speak(text);
                return buffer.ToArray();
            }
        }

        protected virtual void Play(byte[] pcm, AudioDevice output, CancellationToken token)
        {
            if (output.IsEndpoint)
            {
                Cable.Play(output.Id, pcm, token);
                return;
            }
            if (!output.IsDefault)
            {
                Microphone.Play(output.Id, pcm, token);
                return;
            }

            using (var stream = new MemoryStream(Pcm.ToWav(pcm)))
            using (var sound = new SoundPlayer(stream))
            {
                sound.Load();
                lock (playback) { token.ThrowIfCancellationRequested(); player = sound; }
                try { sound.PlaySync(); }
                finally { lock (playback) player = null; }
            }
        }

        protected virtual AudioDevice DefaultPlayback() { return Cable.DefaultPlayback(); }

        internal void PlayRoutes(byte[] samples, AudioDevice output, AudioDevice monitor, CancellationToken token,
            int volume = 100, int monitorVolume = 100)
        {
            byte[] pcm = volume > 0 ? Pcm.WithVolume(samples, volume) : null;
            if (monitor == null || monitorVolume == 0 || String.Equals(output.Id, monitor.Id, StringComparison.OrdinalIgnoreCase))
            {
                if (pcm != null) Play(pcm, output, token);
                return;
            }
            // Unplugging headphones shouldn't cut off a message in chat.
            using (var local = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                var listen = Task.Run(delegate
                {
                    try
                    {
                        local.Token.ThrowIfCancellationRequested();
                        // Windows can change the default between messages.
                        AudioDevice device = monitor.IsDefault ? DefaultPlayback() : monitor;
                        if (monitor.IsDefault && device.IsCable)
                        {
                            MonitorWarning = "Mic.DefaultWarning";
                            return;
                        }
                        string mainId = output.IsDefault ? DefaultPlayback().Id : output.Id;
                        if (String.Equals(device.Id, mainId, StringComparison.OrdinalIgnoreCase)) return;
                        // Start from the original samples so lowering one slider never quiets the other.
                        byte[] copy = monitorVolume == volume ? pcm : Pcm.WithVolume(samples, monitorVolume);
                        Play(copy, device, local.Token);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception) { MonitorWarning = "Mic.PlaybackMissing"; }
                });
                try { if (pcm != null) Play(pcm, output, token); }
                catch { local.Cancel(); throw; }
                finally { listen.GetAwaiter().GetResult(); }
            }
        }

        byte[] GetAudio(string text, Voice voice, int speed, bool preview, CancellationToken token)
        {
            var samples = clips.Find(voice.Id, speed, text);
            if (samples != null) return samples;

            if (preview && speed == 0 && voice.ModelPath == null && VoiceWorker.IsOffline(voice.Id))
            {
                string clip = worker.Sample(voice);
                if (File.Exists(clip)) samples = Pcm.ReadPreview(clip);
            }
            if (samples == null) samples = Generate(text, voice, speed, token);

            clips.Add(voice.Id, speed, text, samples);
            return samples;
        }

        public void Start(string text, Voice voice, AudioDevice output, int speed, int volume,
            bool preview = false, AudioDevice monitor = null, int monitorVolume = 100)
        {
            var previous = current;
            var old = cancellation;
            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;

            current = Task.Run(delegate
            {
                // Stop can return before the old voice has finished closing its pipe.
                if (previous != null)
                {
                    try { previous.Wait(); }
                    catch (AggregateException) { } // The previous message reports its own playback errors.
                    old.Dispose();
                }

                token.ThrowIfCancellationRequested();
                MonitorWarning = null;
                // One kanji can expand to several syllables.
                foreach (string segment in Split(text, voice.Language == "ja" ? 55 : 170))
                {
                    token.ThrowIfCancellationRequested();
                    byte[] samples = GetAudio(segment, voice, speed, preview, token);
                    token.ThrowIfCancellationRequested();
                    if (samples.Length == 0) continue;

                    Playing = true;
                    try { PlayRoutes(samples, output, preview ? null : monitor, token, volume, monitorVolume); }
                    finally { Playing = false; }
                }
            });
        }

        public bool Completed
        {
            get
            {
                if (current == null) return true;
                if (current.IsFaulted)
                {
                    Exception error = current.Exception.GetBaseException();
                    if (!(error is OperationCanceledException && cancellation.IsCancellationRequested)) throw error;
                }
                return current.IsCompleted;
            }
        }

        public void Stop()
        {
            if (cancellation != null) cancellation.Cancel();
            lock (playback) if (player != null) player.Stop();
        }

        public void Dispose()
        {
            Stop();
            worker.Dispose();
        }
    }
}
