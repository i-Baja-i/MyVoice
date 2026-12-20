using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MyVoice.Build
{
    internal static class Dependencies
    {
        public const string Manifest = "tools/Build/dependencies.csv";
        static readonly Dictionary<string, string[]> packages = File.ReadLines(Manifest)
            .Skip(1).Select(line => line.Split(new[] { ',' }, 4)).ToDictionary(row => row[1]);

        public static string CableArchive => packages.Values.Single(row => row[0] == "Cable")[1];
        public static IEnumerable<string> Models => packages.Keys.Where(name => name.EndsWith(".onnx", StringComparison.Ordinal));

        public static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        }

        public static bool Matches(string name, string path)
        {
            return File.Exists(path) && Hash(path) == packages[name][2];
        }

        public static string Get(string name)
        {
            var row = packages[name];
            if (!Regex.IsMatch(name, @"^[\w.-]+$") || !Regex.IsMatch(row[2], @"^[\dA-F]{64}$") ||
                !Uri.TryCreate(row[3], UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("Check the dependency entry for " + name);

            Directory.CreateDirectory("build/downloads");
            string path = Path.GetFullPath(Path.Combine("build/downloads", name));
            bool cached = File.Exists(path);
            string input = cached ? path : path + ".part";
            if (!cached)
            {
                Console.WriteLine("Downloading " + name);
                Program.Run(Path.Combine(Environment.SystemDirectory, "curl.exe"), "--disable", "--fail", "--location", "--silent", "--show-error",
                    "--proto", "=https", "--retry", "3", "--output", input, url.AbsoluteUri);
            }

            if (!Matches(name, input))
                throw new InvalidDataException($"Checksum mismatch for {input}. Verify the upstream file before retrying.");
            if (!cached) File.Move(input, path);
            return path;
        }

        public static void Extract(string name, string folder, int strip, params string[] entries)
        {
            var archive = Get(name);
            Directory.CreateDirectory(folder);
            var options = new[] { "-xf", archive, "-C", folder, "--strip-components", strip.ToString() };
            Program.Run(Path.Combine(Environment.SystemDirectory, "tar.exe"), options.Concat(entries).ToArray());
        }

        public static void Sources(string folder)
        {
            const string piper = "piper-2023.11.14-2/";
            Extract("piper-source.zip", folder + "/piper", 1, piper + "CMakeLists.txt", piper + "VERSION",
                piper + "LICENSE.md", piper + "src/cpp", piper + ".github/workflows/main.yml", piper + "README.md");
            foreach (var name in new[] { "phonemize", "mecab", "fmt", "spdlog", "sonic" })
                Extract(name + "-source.zip", folder + "/" + name, 1);

            // Windows tar may be unable to create the Unix compatibility symlink.
            Extract("espeak-source.zip", folder + "/espeak", 1, "--exclude", "*/src/include/espeak/speak_lib.h");
            string include = folder + "/espeak/src/include/";
            Program.Copy(include + "espeak-ng/speak_lib.h", include + "espeak/speak_lib.h");
            Program.Copy(Get("sherpa-source.zip"), folder + "/sherpa-source.zip");
        }
    }
}
