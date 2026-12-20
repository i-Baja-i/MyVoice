using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace MyVoice.Build
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (!File.Exists("MyVoice.sln"))
                    throw new InvalidOperationException("Run the build tools from the MyVoice repository folder.");

                switch (args[0])
                {
                    case "resources":
                        Resources.Generate(args[1]);
                        break;
                    case "restore":
                        SpeechTools.Restore(args[1], args[2]);
                        break;
                    case "package":
                        Package.Create();
                        break;
                    default:
                        throw new ArgumentException("Unknown build step.");
                }
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("MyVoice build failed: " + error.GetBaseException().Message);
                return 1;
            }
        }

        public static void Run(string file, params string[] args)
        {
            var start = new ProcessStartInfo(file, string.Join(" ", args.Select(a => "\"" + a + "\"")))
            {
                UseShellExecute = false
            };
            using (var process = Process.Start(start))
            {
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new InvalidOperationException($"{file} failed with exit code {process.ExitCode}. See the output above.");
            }
        }

        public static void Copy(string source, string destination)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            var from = new FileInfo(source);
            var to = new FileInfo(destination);
            if (!to.Exists || to.Length != from.Length || to.LastWriteTimeUtc != from.LastWriteTimeUtc)
                File.Copy(source, destination, true);
        }
    }
}
