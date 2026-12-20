using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MyVoice
{
    // We only need one voice engine at a time. Each ships its own version of ONNX Runtime.
    internal sealed class VoiceWorker : IDisposable
    {
#if LINUX
        const string Piper = "piper", Host = "VoiceHost", Espeak = "libespeak-ng.so.1";
        const string Sherpa = "libsherpa-onnx-c-api.so", Onnx = "libonnxruntime.so";
#else
        const string Piper = "piper.exe", Host = "VoiceHost.exe", Espeak = "espeak-ng.dll";
        const string Sherpa = "sherpa-onnx-c-api.dll", Onnx = "onnxruntime.dll";
#endif
        const int MaxAudioBytes = 16000000;
        const int TimeoutMs = 60000;
        const string KokoroPrefix = "kokoro-";

        readonly object gate = new object();
        readonly string folder;
        Process child;
        BufferedStream audio;
        int rate;
        string activeModel;
        string tempConfig;
        Japanese japanese;
        public bool HasJapanese { get { return File.Exists(Path.Combine(folder, "IpaDic", "sys.dic")); } }

        public VoiceWorker(string path)
        {
            folder = path;
        }

        public static bool IsOffline(string id)
        {
            return id.StartsWith(KokoroPrefix, StringComparison.Ordinal) || id.StartsWith("local-", StringComparison.Ordinal);
        }

        static string PiperModel(string id)
        {
            switch (id)
            {
                case "local-lj": return "en_US-ljspeech-high.onnx";
                case "local-natasha":
                case "local-ru-natasha": return "ru_RU-natasha-medium.onnx";
                case "local-ru-denis": return "ru_RU-denis-medium.onnx";
                default: throw new ArgumentException("Unknown Piper voice.");
            }
        }

        public bool HasPiper(string id)
        {
            var model = Path.Combine(folder, PiperModel(id));
            return File.Exists(Path.Combine(folder, Piper)) && File.Exists(model) &&
                File.Exists(model + (id == "local-ru-natasha" ? ".ru.json" : ".json"));
        }

        public bool HasKokoro
        {
            get
            {
                return Environment.Is64BitOperatingSystem && File.Exists(Path.Combine(folder, Espeak)) &&
                    new[] { Host, "model.onnx", "voices.bin", "tokens.txt", Sherpa, Onnx }
                    .All(f => File.Exists(Path.Combine(folder, "kokoro", f)));
            }
        }

        public string Sample(Voice voice)
        {
            return Path.Combine(folder, "samples", voice.SampleName + ".wav");
        }

        public byte[] Generate(string text, Voice voice, int speed, CancellationToken token)
        {
            string id = voice.Id;
            bool kokoro = id.StartsWith(KokoroPrefix, StringComparison.Ordinal);
            lock (gate)
            {
                token.ThrowIfCancellationRequested();
                EnsureStarted(kokoro, voice, speed);
                if (voice.Language == "ja" && kokoro)
                {
                    if (japanese == null) japanese = new Japanese(folder);
                    text = japanese.Pronounce(text);
                    if (String.IsNullOrWhiteSpace(text)) throw new FormatException("Try a phrase in Japanese.");
                }
            }

            using (token.Register(Interrupt))
            using (var timeout = new Timer(delegate { Interrupt(); }, null, TimeoutMs, Timeout.Infinite))
            {
                try
                {
                    WriteRequest(text, kokoro, id, speed);
                    return kokoro ? ReadKokoroAudio() : ReadPiperAudio();
                }
                catch
                {
                    // A half-read reply would end up in the next message.
                    Interrupt();
                    token.ThrowIfCancellationRequested();
                    throw;
                }
            }
        }

        void EnsureStarted(bool kokoro, Voice voice, int speed)
        {
            // Piper takes the speed at startup. Kokoro takes it with each line.
            string model = kokoro ? "kokoro" : voice.Id;
            if (child != null && !child.HasExited && activeModel == model && (kokoro || rate == speed))
                return;

            Close();
            string directory = kokoro ? Path.Combine(folder, "kokoro") : folder;
            var info = new ProcessStartInfo(Path.Combine(directory, kokoro ? Host : Piper))
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            if (!kokoro)
            {
                string scale = Math.Pow(1.08, -speed).ToString("0.000", CultureInfo.InvariantCulture);
                string path = voice.ModelPath ?? PiperModel(voice.Id);
                string config = path + (voice.Id == "local-ru-natasha" ? ".ru.json" : ".json");
                if (voice.CustomConfig != null)
                {
                    tempConfig = Path.GetTempFileName();
                    File.WriteAllText(tempConfig, voice.CustomConfig, new UTF8Encoding(false));
                    config = tempConfig;
                }
#if LINUX
                foreach (var arg in new[] { "-m", path, "-c", config, "-s", voice.SpeakerIndex.ToString(CultureInfo.InvariantCulture),
                    "-f", "-", "--quiet", "--sentence_silence", "0.09", "--length_scale", scale })
                    info.ArgumentList.Add(arg);
#else
                info.Arguments = "-m \"" + path + "\" -c \"" + config + "\" -s " + voice.SpeakerIndex +
                    " -f - --quiet --sentence_silence 0.09 --length_scale " + scale;
#endif
            }

#if LINUX
            // Each engine has its own ONNX runtime.
            info.Environment["LD_LIBRARY_PATH"] = directory;
#endif
            child = Process.Start(info);
            child.BeginErrorReadLine();
            audio = new BufferedStream(child.StandardOutput.BaseStream, 16384);
            activeModel = model;
            rate = speed;
        }

        void WriteRequest(string text, bool kokoro, string id, int speed)
        {
            text = Regex.Replace(text, @"\s+", " ").Trim();
            if (kokoro)
            {
                string speaker = id.Substring(KokoroPrefix.Length);
                int percent = (int)Math.Round(97 * Math.Pow(1.08, speed));
                text = speaker + " " + percent.ToString(CultureInfo.InvariantCulture) + " " + text;
            }
            byte[] line = Encoding.UTF8.GetBytes(text + "\n");
            var input = child.StandardInput.BaseStream;
            input.Write(line, 0, line.Length);
            input.Flush();
        }

        byte[] ReadKokoroAudio()
        {
            using (var reader = new BinaryReader(audio, Encoding.UTF8, true))
            {
                int length = reader.ReadInt32();
                if (length <= 0 || length > MaxAudioBytes || length % 2 != 0)
                    throw new InvalidDataException("This voice couldn't read the message. Try a different spelling.");

                byte[] pcm = reader.ReadBytes(length);
                if (pcm.Length != length) throw new EndOfStreamException("Voice playback was interrupted.");
                return pcm;
            }
        }

        byte[] ReadPiperAudio()
        {
            byte[] header = ReadPiperBytes(Pcm.HeaderSize);
            int length = BitConverter.ToInt32(header, 40);
            int rate = BitConverter.ToInt32(header, 24);
            if (Encoding.ASCII.GetString(header, 0, 4) != "RIFF" || rate < 8000 || rate > 48000 ||
                BitConverter.ToInt16(header, 22) != 1 || BitConverter.ToInt16(header, 34) != 16 ||
                length < 0 || length > MaxAudioBytes || length % 2 != 0)
                throw new InvalidDataException("Unexpected format from the offline voice.");

            return Pcm.Resample(ReadPiperBytes(length), rate);
        }

#if LINUX
        byte[] ReadPiperBytes(int count)
        {
            var bytes = new byte[count];
            audio.ReadExactly(bytes);
            return bytes;
        }
#else
        int ReadByte()
        {
            int b = audio.ReadByte();
            if (b < 0) throw new IOException("The offline voice stopped. Check the voice folder or select a Windows voice.");
            return b;
        }

        byte[] ReadPiperBytes(int count)
        {
            // This build of Piper turns LF into CRLF, even inside the WAV header.
            // Only undo those pairs. A CR on its own is part of the audio.
            var bytes = new byte[count];
            for (int i = 0; i < count; i++)
            {
                int b = ReadByte();
                while (b == 13)
                {
                    b = ReadByte();
                    if (b == 10) break;
                    bytes[i++] = 13;
                    if (i >= count) throw new InvalidDataException("Unexpected WAV boundary.");
                }
                bytes[i] = (byte)b;
            }
            return bytes;
        }
#endif

        void Interrupt()
        {
            lock (gate)
            {
                try { if (child != null && !child.HasExited) child.Kill(); }
                catch (InvalidOperationException) { }
            }
        }

        void Close()
        {
            if (japanese != null)
            {
                japanese.Dispose();
                japanese = null;
            }
            if (child != null)
            {
                Interrupt();
                child.Dispose();
                child = null;
            }
            if (tempConfig != null)
            {
                try { File.Delete(tempConfig); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                tempConfig = null;
            }
        }

        public void Dispose()
        {
            lock (gate) Close();
        }
    }
}
