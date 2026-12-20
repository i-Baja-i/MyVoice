using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MyVoice
{
    internal static class CableInstaller
    {
        internal const string Website = "https://vb-audio.com/Cable/index.htm";
        const string Setup = "VBCABLE_Setup_x64.exe";
        static readonly string Archive;
        static readonly string ExpectedHash;

        static CableInstaller()
        {
            // Use the same pinned version as the packager, even when the ZIP sits beside the app.
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("dependencies.csv")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (!line.StartsWith("Cable,", StringComparison.Ordinal)) continue;
                    var fields = line.Split(',');
                    Archive = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "extras", fields[1]);
                    ExpectedHash = fields[2];
                    break;
                }
            }
        }

        internal static bool Bundled => File.Exists(Archive);

        internal static bool Installed()
        {
            // The driver service remains registered when both endpoints are disabled.
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\VBAudioVACMME"))
                return key != null;
        }

        internal static bool Extract(string archive, string folder)
        {
            using (var file = File.OpenRead(archive))
            using (var sha = SHA256.Create())
            {
                if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") != ExpectedHash) return false;
                file.Position = 0;
                using (var zip = new ZipArchive(file, ZipArchiveMode.Read))
                    zip.ExtractToDirectory(folder);
            }
            return true;
        }

        internal static async Task<bool> Launch()
        {
            string folder = Path.Combine(Path.GetTempPath(), "MyVoice-" + Guid.NewGuid().ToString("N"));
            try
            {
                if (!Extract(Archive, folder)) return false;
                var start = new ProcessStartInfo(Path.Combine(folder, Setup))
                {
                    WorkingDirectory = folder,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                // Only VB-Audio's interactive setup requests elevation. It handles consent and installation.
                using (var process = Process.Start(start))
                    await Task.Run(() => process.WaitForExit());
                return true;
            }
            finally
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
