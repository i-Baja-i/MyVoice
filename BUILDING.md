# Building MyVoice for Windows

## Requirements

Install Visual Studio 2022 or later on Windows x64. In [Visual Studio Installer](https://learn.microsoft.com/cpp/build/vscpp-step-0-installation), select these workloads.

- **.NET desktop development** with the .NET Framework 4.8 targeting pack.
- **Desktop development with C++** with MSVC x64/x86 tools, C++ CMake tools for Windows and a Windows SDK.

The build uses Windows `curl.exe` and `tar.exe`. Install the [Visual C++ x64 runtime](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist) if the speech engine needs it. For command-line builds, Visual Studio Build Tools with the same components and MSBuild are enough.

## Build the app

Clone this repository or extract the GitHub ZIP to a short local path such as `C:\MyVoice`. Open `MyVoice.sln`, choose **Debug | x64** and press **F5**. If Visual Studio asks you to trust a project, review its source first.

For a command-line build, open a Visual Studio Developer Command Prompt in the repository folder and run

```bat
msbuild MyVoice.sln /p:Configuration=Release /p:Platform=x64
```

Run `MyVoice.exe` from `build\bin\Debug` or `build\bin\Release`. Keep the files in that folder together. Close the app before rebuilding.

MSBuild compiles [the C# build tool](tools/Build) locally. It validates translations, renders the icon and restores the speech engines. The first build downloads about 880 MB and compiles Piper. Downloads are verified against the [SHA-256 manifest](tools/Build/dependencies.csv) and cached in `build\downloads`. Both configurations reuse the same downloads. Local builds generate previews on demand.

## Troubleshooting

- **Interrupted download** — Build again. Completed files stay in the cache. For a checksum mismatch, verify the source and remove only the affected cache file before retrying.
- **Missing voices** — Choose **Build → Rebuild Solution**. If the cache needs refreshing, close MyVoice, remove `build\runtime.version` and rebuild.
- **Old build commands** — If the error mentions a PowerShell script, open the solution from a fresh checkout or extract the latest source ZIP into a new folder. This version builds entirely through MSBuild and the compiled helper.

## Rebuild dependencies

A repository build extracts pinned source into `build/source`. The release source archive includes these dependencies in `upstream`, which takes priority when present. To rebuild a modified native library, remove `build/runtime.version` and rebuild from your edited source tree. CMake builds eSpeak NG, piper-phonemize, fmt, spdlog and Piper under `build/native` with the pinned ONNX Runtime 1.14.1 SDK. When shipping dependency changes, update the corresponding source archive, checksums and notices together.

- The Windows runtime uses rhasspy/piper 2023.11.14-2 (38917ffd8c0e219c6581d73e07b30ef1d572fce1). The native source, version, license and CMake files are included. Unused training scripts, example audio and the test model are excluded.
- That release fetched two branch heads at build time. The corresponding snapshots were identified from the upstream history at release time. Piper-phonemize is fccd4f335aa68ac0b72600822f34d84363daa2bf (2023.11.14-4). The rhasspy eSpeak NG fork is 0f65aa301e0d6bae5e172cc74197d32a6182200f. The legacy speak_lib.h symlink is provided as an identical header copy for Windows. Sonic is included for CMake configuration, with libsonic disabled.
- Build LibNMeCab 0.10.2 with the .NET SDK using `dotnet build upstream/mecab/src/LibNMeCab/LibNMeCab.csproj -c Release`. Copy the resulting netstandard2.0 LibNMeCab.dll beside MyVoice.exe to test a compatible replacement. The DLL is separate and may be modified, replaced and debugged under the LGPL. The dictionary comes from LibNMeCab.IpaDicBin 0.10.0.
- [VoiceHost](src/VoiceHost/VoiceHost.vcxproj) builds against the Sherpa-ONNX v2.0.4 Windows x64 shared MT release. The upstream tree is kept in upstream/sherpa-source.zip to preserve Unix links. See its CMakeLists.txt and Windows build scripts for the C API, shared library and TTS options. Microsoft publishes the source for [ONNX Runtime 1.28.2](https://github.com/microsoft/onnxruntime/tree/33ca9628233dc8f002435e868d4c2e9f82766ca1) and [1.14.1](https://github.com/microsoft/onnxruntime/tree/c57cf374b67f72575546d7b4c69a1af4972e2b54).
- The project uses the original Kokoro and Piper weights. See voice/licenses/Sources.txt, the model cards and THIRD_PARTY_NOTICES.md. Training new models is outside this build.

## Prepare a release

From a clean checkout, run the following command in a Visual Studio Developer Command Prompt.

```bat
msbuild Release.proj
```

This builds Release x64, generates 22 spoken previews and creates these files in `build\release`.

- `MyVoice-Windows.zip` contains the portable app, runtime libraries, models, previews, notices and the optional VB-CABLE ZIP.
- `MyVoice-Source.zip` contains the matching projects, build tools and third-party sources.
- `SHA256SUMS.txt` contains the checksums for both archives.

Only the release packager fetches the standard VB-CABLE ZIP. It verifies the SHA-256 in `tools/Build/dependencies.csv` and copies the archive unchanged into `extras/`. The build never runs the installer. Without that ZIP, Mic setup links to VB-Audio. Check [VB-Audio’s distribution terms](https://vb-audio.com/Services/licensing.htm) before updating the package. Keep the attribution and donation link, and exclude the A+B and C+D editions.

Extract the Windows ZIP into an empty folder and check previews, playback, each language, virtual cable routing and **Settings → About & licenses**. Publish all three files together. Keep the matching source accessible while offering the Windows download.

The [manual Windows workflow](.github/workflows/windows.yml) prepares the same files for review. Publication is a separate step.
