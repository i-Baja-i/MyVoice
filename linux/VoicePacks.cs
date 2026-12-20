using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MyVoice;

internal static class VoicePacks
{
    public static void AddTo(List<Voice> voices)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "MyVoice", "voices");
        if (!Directory.Exists(folder)) return;

        foreach (string model in Directory.EnumerateFiles(folder, "*.onnx").Order())
        {
            try
            {
                var file = new FileInfo(model + ".json");
                if (!file.Exists || file.Length > 2 * 1024 * 1024) continue;
                var config = JsonNode.Parse(File.ReadAllText(file.FullName));
                if (config?["espeak"]?["voice"]?.GetValue<string>() is not string language ||
                    config["phoneme_id_map"] is not JsonObject sounds ||
                    config["phoneme_type"]?.GetValue<string>() is not (null or "espeak")) continue;

                int count = config["num_speakers"]?.GetValue<int>() ?? 1;
                if (count is < 1 or > 1024) continue;
                // This Piper version expects one Unicode character per phoneme.
                var groups = sounds.Select(pair => pair.Key).Where(key => key.EnumerateRunes().Count() > 1).ToArray();
                foreach (var group in groups) sounds.Remove(group);
                string adjusted = groups.Length == 0 ? null : config.ToJsonString();
                string label = Path.GetFileNameWithoutExtension(model);
                for (int i = 0; i < count; i++)
                {
                    string name = count > 1 ? $"{label} · {i + 1}" : label;
                    voices.Add(new Voice($"local-pack:{i}:{model}", name)
                    {
                        Language = language.Split('-', '_')[0], SpeakerIndex = i,
                        ModelPath = model, CustomConfig = adjusted, SpokenName = label
                    });
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
            {
                Console.Error.WriteLine($"Skipped {Path.GetFileName(model)}: {e.Message}");
            }
        }
    }
}
