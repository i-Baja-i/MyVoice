using System;
using System.IO;
using System.Text;

namespace MyVoice
{
    // All voices reach playback as 16-bit mono samples.
    internal static class Pcm
    {
        public const int SampleRate = 22050;
        public const int BytesPerSecond = SampleRate * sizeof(short);
        public const int HeaderSize = 44;

        public static byte[] Resample(byte[] pcm, int rate)
        {
            if (rate == SampleRate || pcm.Length == 0) return pcm;
            int count = pcm.Length / 2;
            int length = (int)((long)count * SampleRate / rate);
            var result = new byte[length * 2];
            for (int i = 0; i < length; i++)
            {
                long pos = (long)i * rate;
                int index = (int)(pos / SampleRate);
                int a = BitConverter.ToInt16(pcm, index * 2);
                int b = BitConverter.ToInt16(pcm, Math.Min(index + 1, count - 1) * 2);
                int sample = a + (int)((b - a) * (pos % SampleRate) / SampleRate);
                result[2 * i] = (byte)sample;
                result[2 * i + 1] = (byte)(sample >> 8);
            }
            return result;
        }

        public static byte[] WithVolume(byte[] samples, int volume)
        {
            if (volume == 100) return samples;

            // Keep the cached copy at full volume for the next time we use it.
            var result = new byte[samples.Length];
            for (int i = 0; i < samples.Length; i += 2)
            {
                short sample = (short)(samples[i] | (samples[i + 1] << 8));
                int scaled = sample * volume / 100;
                result[i] = (byte)scaled;
                result[i + 1] = (byte)(scaled >> 8);
            }
            return result;
        }

        public static byte[] ToWav(byte[] samples)
        {
            var wav = new byte[HeaderSize + samples.Length];
            using (var writer = new BinaryWriter(new MemoryStream(wav)))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(wav.Length - 8);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(SampleRate);
                writer.Write(BytesPerSecond);
                writer.Write((short)sizeof(short));
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(samples.Length);
                writer.Write(samples);
            }
            return wav;
        }

        // We write these samples ourselves, so the audio always starts at byte 44.
        public static byte[] ReadPreview(string path)
        {
            using (var file = File.OpenRead(path))
            using (var reader = new BinaryReader(file))
            {
                file.Position = HeaderSize;
                return reader.ReadBytes(checked((int)file.Length - HeaderSize));
            }
        }
    }
}
