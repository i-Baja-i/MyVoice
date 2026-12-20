using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace MyVoice
{
    internal static class GenerateSamples
    {
        static int Main()
        {
            try
            {
                var directory = Directory.CreateDirectory("voice/samples");
                using (var worker = new VoiceWorker(Path.GetFullPath("voice")))
                {
                    var voices = VoiceCatalog.Bundled(worker);
                    if (voices.Count != 22)
                        throw new InvalidOperationException("Missing voice files. Rebuild the solution to restore them.");

                    foreach (var voice in voices)
                    {
                        byte[] samples = worker.Generate(voice.PreviewSpeech, voice, 0, CancellationToken.None);
                        if (samples.Length < 4000 || !Array.Exists(samples, b => b != 0))
                            throw new InvalidDataException("Empty preview for " + voice.Name);

                        string file = Path.Combine(directory.FullName, voice.SampleName + ".wav");
                        File.WriteAllBytes(file, Pcm.ToWav(samples));
                    }
                    File.WriteAllLines("previews.txt", voices.Select(v => "voice/samples/" + v.SampleName + ".wav"));
                }
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }
    }
}
