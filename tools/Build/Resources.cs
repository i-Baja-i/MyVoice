using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Resources;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

namespace MyVoice.Build
{
    internal static class Resources
    {
        const string App = "src/MyVoice/";

        public static void Generate(string output)
        {
            Directory.CreateDirectory(output);
            var english = ReadStrings("Strings.en");
            WriteStrings(output, "Strings.en", english);
            foreach (string locale in new[] { "es", "ja", "ru" })
            {
                string name = "Strings." + locale;
                var strings = ReadStrings(name);
                foreach (string key in english.Keys.Union(strings.Keys))
                {
                    if (!english.ContainsKey(key) || !strings.ContainsKey(key))
                        throw new InvalidDataException($"Check {key} in {name}.resx against Strings.en.resx.");
                    if (!Arguments(english[key]).SequenceEqual(Arguments(strings[key])))
                        throw new InvalidDataException($"Check placeholders for {key} in {name}.resx.");
                }
                WriteStrings(output, name, strings);
            }

            var samples = ReadStrings("VoiceSamples");
            foreach (string key in new[] { "en", "es", "ja", "ru", "fallback" })
                if (!samples.ContainsKey(key)) throw new InvalidDataException("Missing preview for " + key);
            foreach (var pair in samples)
                if (!pair.Value.Contains("{0}") || Regex.IsMatch(pair.Value.Replace("{0}", ""), "[{}]"))
                    throw new InvalidDataException("Expected a voice name placeholder {0} for " + pair.Key);
            WriteStrings(output, "VoiceSamples", samples);
            RenderIcon(Path.Combine(output, "MyVoice.ico"));
        }

        static IEnumerable<string> Arguments(string text)
        {
            return Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(m => m.Value).OrderBy(s => s);
        }

        static Dictionary<string, string> ReadStrings(string name)
        {
            string path = App + "Localization/" + name + ".resx";
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var reader = XmlReader.Create(path))
            {
                // Translation files contain plain strings only. Never deserialize embedded objects.
                foreach (var item in XElement.Load(reader).Elements("data"))
                {
                    string key = (string)item.Attribute("name");
                    string value = (string)item.Element("value");
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value) || result.ContainsKey(key) ||
                        item.Attribute("type") != null || item.Attribute("mimetype") != null)
                        throw new InvalidDataException($"Invalid or duplicate string '{key}' in {path}.");
                    result.Add(key, value);
                }
            }
            return result;
        }

        static void WriteStrings(string output, string name, Dictionary<string, string> strings)
        {
            using (var writer = new ResourceWriter(Path.Combine(output, name + ".resources")))
                foreach (var pair in strings) writer.AddResource(pair.Key, pair.Value);
        }

        static void RenderIcon(string path)
        {
            var key = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
            var mark = XElement.Load(App + "Main.xaml").Descendants().Single(e => (string)e.Attribute(key) == "Logo");
            mark.Attribute(key).Remove();
            var logo = (DrawingImage)XamlReader.Parse(mark.ToString());
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            using (var writer = new BinaryWriter(File.Create(path)))
            using (var images = new MemoryStream())
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                foreach (int size in sizes)
                {
                    var visual = new DrawingVisual();
                    using (var context = visual.RenderOpen())
                        context.DrawImage(logo, new Rect(0, 0, size, size));
                    var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(visual);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(bitmap));
                    int offset = (int)images.Length;
                    png.Save(images);

                    // ICO stores 256 as zero. Each 16-byte entry points past the directory.
                    writer.Write((byte)(size % 256));
                    writer.Write((byte)(size % 256));
                    writer.Write((ushort)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write((int)images.Length - offset);
                    writer.Write(6 + 16 * sizes.Length + offset);
                }
                images.WriteTo(writer.BaseStream);
            }
        }
    }
}
