using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static MyVoice.Build.Dependencies;

namespace MyVoice.Build
{
    internal static class SpeechTools
    {
        const string Sherpa = "sherpa-onnx-v2.0.4-win-x64-shared-MT-Release-lib";
        const string DataFiles = "tools/Build/espeak-files.txt";
        const string Runtime = "build/runtime";
        const string Piper = "build/native/piper";

        public static void Restore(string output, string cmake)
        {
            const string stamp = "build/runtime.version";
            var version = Hash(Manifest) + Hash(DataFiles);
            bool current = File.Exists(stamp) && File.ReadAllText(stamp) == version;
            if (!current || !File.Exists("build/sherpa/sherpa-onnx-c-api.lib") ||
                !Matches("c-api.h", "build/sherpa/c-api.h") || !File.Exists(Runtime + "/files.txt") ||
                File.ReadLines(Runtime + "/files.txt").Any(file => !File.Exists(Runtime + "/" + file)))
            {
                Console.WriteLine("Preparing speech engines and the 22 voice options...");
                if (!current || !File.Exists(Piper + "/piper.exe"))
                    BuildPiper(cmake);
                InstallVoices();
                File.WriteAllText(stamp, version);
            }

            foreach (var file in File.ReadLines("tools/Build/AppFiles.txt"))
                Program.Copy(file, output + "/" + file);
            foreach (var file in File.ReadLines(Runtime + "/files.txt"))
                Program.Copy(Runtime + "/" + file, output + "/" + file);
        }

        static void BuildPiper(string cmake)
        {
            if (!File.Exists(cmake)) cmake = "cmake.exe";
            string source = Path.GetFullPath("upstream");
            if (!File.Exists(source + "/piper/CMakeLists.txt"))
            {
                source = Path.GetFullPath("build/source");
                Sources(source);
            }
            string work = Path.GetFullPath("build/native");
            Extract("onnx-sdk.zip", work + "/onnx", 1);

            void Build(string name, params string[] options)
            {
                Console.WriteLine("Building " + name + "...");
                string obj = work + "/obj-" + name;
                var configure = new[] { "-S", source + "/" + name, "-B", obj, "-A", "x64",
                    "-DCMAKE_INSTALL_PREFIX=" + work + "/" + name };
                Program.Run(cmake, configure.Concat(options).ToArray());
                Program.Run(cmake, "--build", obj, "--config", "Release", "--target", "install", "--parallel", "1");
            }

            Build("espeak", "-DFETCHCONTENT_SOURCE_DIR_SONIC-GIT:PATH=" + source + "/sonic",
                "-DUSE_ASYNC=OFF", "-DBUILD_SHARED_LIBS=ON", "-DUSE_MBROLA=OFF", "-DUSE_LIBSONIC=OFF",
                "-DUSE_LIBPCAUDIO=OFF", "-DUSE_KLATT=OFF", "-DUSE_SPEECHPLAYER=OFF", "-DEXTRA_cmn=ON",
                "-DEXTRA_ru=ON", "-DCMAKE_C_FLAGS=-D_FILE_OFFSET_BITS=64");
            Build("phonemize", "-DESPEAK_NG_DIR:PATH=" + work + "/espeak", "-DONNXRUNTIME_DIR:PATH=" + work + "/onnx");
            Build("fmt", "-DFMT_TEST=OFF");
            Build("spdlog", "-DSPDLOG_BUILD_EXAMPLE=OFF");
            Build("piper", "-DFMT_DIR:PATH=" + work + "/fmt", "-DSPDLOG_DIR:PATH=" + work + "/spdlog",
                "-DPIPER_PHONEMIZE_DIR:PATH=" + work + "/phonemize");
        }

        static void InstallVoices()
        {
            const string voice = Runtime + "/voice";
            const string kokoro = voice + "/kokoro";
            Extract("mecab.zip", Runtime, 2, "lib/netstandard2.0/LibNMeCab.dll");
            Extract("ipadic.zip", voice, 1, "content/IpaDic");
            var files = new List<string> { "LibNMeCab.dll" };
            foreach (var file in new[] { "AUTHORS", "COPYING", "char.bin", "matrix.bin", "sys.dic", "unk.dic" })
                files.Add("voice/IpaDic/" + file);

            void Install(string input, string relative)
            {
                Program.Copy(input, voice + "/" + relative);
                files.Add("voice/" + relative);
            }
            foreach (var file in new[] { "piper.exe", "piper_phonemize.dll", "espeak-ng.dll", "libtashkeel_model.ort",
                                         "onnxruntime.dll", "onnxruntime_providers_shared.dll" })
                Install(Piper + "/" + file, file);
            foreach (var name in File.ReadLines(DataFiles))
                Install(Piper + "/espeak-ng-data/" + name, "espeak-ng-data/" + name);
            foreach (var name in Models)
                Install(Get(name), name);

            Extract("float.tar.bz2", kokoro, 1, "kokoro-multi-lang-v1_0/model.onnx");
            Extract("kokoro-int8-multi-lang-v1_0.tar.bz2", kokoro, 1,
                "kokoro-int8-multi-lang-v1_0/voices.bin", "kokoro-int8-multi-lang-v1_0/tokens.txt");
            files.AddRange(new[] { "voice/kokoro/model.onnx", "voice/kokoro/voices.bin", "voice/kokoro/tokens.txt" });

            Extract(Sherpa + ".tar.bz2", "build/sherpa", 2, Sherpa + "/lib/sherpa-onnx-c-api.lib",
                Sherpa + "/lib/sherpa-onnx-c-api.dll", Sherpa + "/lib/onnxruntime.dll",
                Sherpa + "/lib/onnxruntime_providers_shared.dll");
            File.Copy(Get("c-api.h"), "build/sherpa/c-api.h", true);
            foreach (var file in new[] { "sherpa-onnx-c-api.dll", "onnxruntime.dll", "onnxruntime_providers_shared.dll" })
                Install("build/sherpa/" + file, "kokoro/" + file);
            File.WriteAllLines(Runtime + "/files.txt", files);
        }
    }
}
