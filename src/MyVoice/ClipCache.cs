using System.Collections.Generic;

namespace MyVoice
{
    // Keep repeats quick without building a chat history. Nothing here gets saved.
    internal sealed class ClipCache
    {
        const int Capacity = 8;
        const int MaxClipBytes = 10 * Pcm.BytesPerSecond;
        readonly Queue<Clip> clips = new Queue<Clip>(Capacity);

        sealed class Clip
        {
            public string Voice;
            public int Speed;
            public string Text;
            public byte[] Samples;
        }

        public byte[] Find(string voice, int speed, string text)
        {
            foreach (var clip in clips)
            {
                if (clip.Speed == speed && clip.Voice == voice && clip.Text == text)
                    return clip.Samples;
            }
            return null;
        }

        public void Add(string voice, int speed, string text, byte[] samples)
        {
            if (samples.Length == 0 || samples.Length > MaxClipBytes) return;
            if (clips.Count == Capacity) clips.Dequeue();

            clips.Enqueue(new Clip { Voice = voice, Speed = speed, Text = text, Samples = samples });
        }
    }
}
