# Building MyVoice for Windows

## Requirements

Use Windows x64 with `curl.exe`, `tar.exe` and the [Visual C++ x64 runtime](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist). Visual Studio uses the built-in Windows PowerShell 5.1. If it is unavailable, the projects look for PowerShell 7 (`pwsh.exe`) on PATH.

In [Visual Studio Installer](https://learn.microsoft.com/cpp/build/vscpp-step-0-installation), select Visual Studio 2022 or later and include these components.

- **.NET desktop development** with the **.NET Framework 4.8 targeting pack** for the WPF app.
- **Desktop development with C++** with the MSVC x64/x86 tools, C++ CMake tools for Windows and a Windows SDK for the speech helper.

For a command-line setup, Visual Studio Build Tools with MSBuild and the same compilers, targeting pack, CMake and SDK are enough.

## Build the app

Clone the repo or extract the source ZIP to a short local path such as `C:\MyVoice`. The first build downloads about 880 MB, verifies the [dependency checksums](scripts/dependencies.csv) and sets up the voices. Later builds reuse the local files.

### Visual Studio

1. Open [MyVoice.sln](MyVoice.sln) and select **Release | x64**.
2. Choose **Build → Build Solution**. The solution builds VoiceHost before MyVoice.
3. Run `MyVoice.exe` from the repository folder. For debugging, select **Debug | x64** and start **MyVoice** with **F5**.

### Command line

From the repository folder, run this command to build the same solution in Release mode with Windows PowerShell 5.1.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
```

If you use [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/install-powershell-on-windows), run `.\build.ps1` in that shell. The script passes the same PowerShell executable to both projects. The build uses `RemoteSigned` for its child processes only. It leaves your Windows execution policy unchanged.

Both methods write `MyVoice.exe` to the repository folder and `VoiceHost.exe` to `voice/kokoro`. Keep `LibNMeCab.dll` and the `voice` folder beside the app. Close MyVoice before rebuilding.

## Troubleshooting

- **Missing tools** — Append `-Check` to the build command to check the compiler, CMake, Windows SDK and .NET Framework without downloading or compiling anything.
- **Error 9009 for pwsh.exe** — Reload the solution and check that `src/Directory.Build.props` is present. If you set `MyVoicePowerShell` yourself, make sure it points to an existing 64-bit PowerShell executable.
- **Interrupted download** — Rerun `.\build.ps1`. Completed downloads stay in `build`. If a checksum fails, check the named file and its upstream source before retrying.
- **Missing voices** — Rerun `.\build.ps1` to restore missing files. To refresh all installed voice files from the verified downloads, run `.\scripts\Restore-Voices.ps1`.

Local builds generate previews on demand. The release package includes prerecorded previews.

## Rebuild dependencies

MyVoice-Source.zip includes the application and the upstream source trees under upstream. GitHub's automatic repository archive omits those trees. From a Git checkout, run the following command to obtain them.

    .\scripts\Restore-Sources.ps1

To rebuild the native speech toolchain with the source trees in place, run the command below. It downloads the checksum-pinned Microsoft ONNX Runtime 1.14.1 SDK on first use.

    .\scripts\Build-Piper.ps1

The output goes to build/piper-native/piper. The script builds eSpeak NG, piper-phonemize, fmt, spdlog and Piper from local sources. It sets dependency paths directly to avoid following moving branches during compilation. Restore-Voices runs this build if the executable is missing. Run Build-Piper explicitly after changing native sources, then Restore-Voices to copy the results. The packager takes a fresh copy of the pinned upstream sources. To ship an engine change, update the inputs, source archive and checksums together.

- The Windows runtime uses rhasspy/piper 2023.11.14-2 (38917ffd8c0e219c6581d73e07b30ef1d572fce1). The native source, version, license and CMake files are included. Unused training scripts, example audio and the test model are excluded.
- That release fetched two branch heads at build time. The corresponding snapshots were identified from the upstream history at release time. Piper-phonemize is fccd4f335aa68ac0b72600822f34d84363daa2bf (2023.11.14-4). The rhasspy eSpeak NG fork is 0f65aa301e0d6bae5e172cc74197d32a6182200f. The legacy speak_lib.h symlink is provided as an identical header copy for Windows. Sonic is included for CMake configuration, with libsonic disabled.
- Build LibNMeCab 0.10.2 with the .NET SDK using `dotnet build upstream/mecab/src/LibNMeCab/LibNMeCab.csproj -c Release`. Copy the resulting netstandard2.0 LibNMeCab.dll beside MyVoice.exe to test a compatible replacement. The DLL is separate and may be modified, replaced and debugged under the LGPL. The dictionary comes from LibNMeCab.IpaDicBin 0.10.0.
- [VoiceHost](src/VoiceHost/VoiceHost.vcxproj) builds against the Sherpa-ONNX v2.0.4 Windows x64 shared MT release. The upstream tree is kept in upstream/sherpa-source.zip to preserve Unix links. See its CMakeLists.txt and Windows build scripts for the C API, shared library and TTS options. Microsoft publishes the source for [ONNX Runtime 1.28.2](https://github.com/microsoft/onnxruntime/tree/33ca9628233dc8f002435e868d4c2e9f82766ca1) and [1.14.1](https://github.com/microsoft/onnxruntime/tree/c57cf374b67f72575546d7b4c69a1af4972e2b54).
- The project uses the original Kokoro and Piper weights. See voice/licenses/Sources.txt, the model cards and THIRD_PARTY_NOTICES.md. Training new models is outside this build.

## Prepare a release

These steps are for maintainers. From a clean checkout, build the app with prerecorded previews and package the release files.

    .\build.ps1 -Samples
    .\package.ps1

The [Windows workflow](.github/workflows/windows.yml) can also prepare the files on request. It runs only when started manually and leaves publication to the maintainer.

1. Extract `MyVoice-Windows.zip` to an empty folder. Check Settings → About & licenses, previews, playback, all languages and a virtual cable if available.
2. Publish `MyVoice-Windows.zip`, `MyVoice-Source.zip` and `SHA256SUMS.txt` together. Keep the matching source available while offering binaries.
3. Link to `MyVoice-Source.zip` in the release notes. It includes the build scripts and third-party source trees that GitHub’s automatic source archive omits.
