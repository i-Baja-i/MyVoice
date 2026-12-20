using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MyVoice.Build
{
    internal static class Package
    {
        const string Output = "build/release";
        const string App = "build/bin/Release";

        public static void Create()
        {
            Directory.CreateDirectory(Output);

            // Only the reviewable inputs and known runtime files belong in the archives.
            var common = File.ReadAllLines("tools/Build/AppFiles.txt");
            var windows = common.Concat(File.ReadLines("build/runtime/files.txt"))
                .Concat(new[] { "MyVoice.exe", "voice/kokoro/VoiceHost.exe" })
                .Concat(File.ReadLines(App + "/previews.txt")).ToArray();
            if (windows.Count(f => f.StartsWith("voice/samples/", StringComparison.Ordinal)) != 22)
                throw new InvalidDataException("Missing voice previews.");

            string binaryZip = Output + "/MyVoice-Windows.zip";
            string sourceZip = Output + "/MyVoice-Source.zip";
            string cable = Dependencies.Get(Dependencies.CableArchive);
            using (var zip = NewZip(binaryZip))
            {
                foreach (string file in windows) Add(zip, App, file);
                zip.CreateEntryFromFile(cable, "extras/" + Dependencies.CableArchive, CompressionLevel.NoCompression);
            }
            WriteSourceArchive(sourceZip, common);

            File.WriteAllLines(Output + "/SHA256SUMS.txt", new[] { binaryZip, sourceZip }.Select(path =>
                Dependencies.Hash(path).ToLowerInvariant() + "  " + Path.GetFileName(path)));
            Console.WriteLine("Release files are in " + Path.GetFullPath(Output));
        }

        static void WriteSourceArchive(string path, string[] common)
        {
            // Start fresh so local edits and leftovers from older dependencies can't leak into a release.
            string staging = Path.Combine("build", Path.GetRandomFileName());
            Directory.CreateDirectory(staging);
            try
            {
                string upstream = Path.Combine(staging, "upstream");
                Dependencies.Sources(upstream);
                using (var zip = NewZip(path))
                {
                    foreach (string file in common.Concat(ProjectFiles())) Add(zip, ".", file);
                    foreach (string file in Directory.EnumerateFiles(upstream, "*", SearchOption.AllDirectories))
                        Add(zip, staging, file.Substring(staging.Length + 1).Replace('\\', '/'));
                }
            }
            finally
            {
                Directory.Delete(staging, true);
            }
        }

        static ZipArchive NewZip(string path)
        {
            return new ZipArchive(File.Create(path), ZipArchiveMode.Create);
        }

        static void Add(ZipArchive archive, string root, string name)
        {
            if (Path.IsPathRooted(name) || name.Contains("..") || name.Contains(":") || name.Contains("\\"))
                throw new InvalidDataException("Unexpected archive path: " + name);
            archive.CreateEntryFromFile(Path.Combine(root, name), name, CompressionLevel.Optimal);
        }

        static IEnumerable<string> ProjectFiles()
        {
            foreach (var name in new[] { ".gitattributes", ".gitignore", ".github/workflows/windows.yml",
                "MyVoice.sln", "Release.proj", "README.md", "BUILDING.md", "src/Directory.Build.props",
                "tools/Build/AppFiles.txt", "tools/Build/dependencies.csv", "tools/Build/espeak-files.txt" })
                yield return name;

            var types = new HashSet<string> { ".cs", ".cpp", ".csproj", ".vcxproj", ".xaml", ".resx", ".md" };
            foreach (var folder in new[] { "src/MyVoice", "src/MyVoice/Localization", "src/VoiceHost",
                                            "tools/Build", "tools/Release" })
                foreach (var file in Directory.EnumerateFiles(folder).Where(f => types.Contains(Path.GetExtension(f))))
                    yield return file.Replace('\\', '/');
        }
    }
}
