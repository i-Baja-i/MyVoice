# MyVoice

MyVoice is a free text-to-speech app for Windows and Linux. Type a message to hear it locally or send it to a voice call. Speech runs on your PC.

## Linux x64 · preview

MyVoice creates a **MyVoice** microphone through PipeWire while the app is open. Choose it as the input in your chat app. The Linux version has its own [setup and troubleshooting guide](linux/README.md).

From the repository folder, after installing the prerequisites, run

```bash
bash linux/run.sh
```

## Windows x64

The following instructions cover the Windows desktop version.

1. Install the [Visual Studio build tools](BUILDING.md#requirements). Clone the repository or extract **Code → Download ZIP**.
2. Open [MyVoice.sln](MyVoice.sln), select **Debug | x64** and press **F5**.
3. Pick a voice and click **Preview**. You can listen on headphones or speakers before setting up a virtual cable.

The first build downloads about 880 MB for the speech engines and all 22 voice options. Speech runs offline after setup. The Debug app is in `build\bin\Debug`.

For a Release build, run `msbuild MyVoice.sln /p:Configuration=Release /p:Platform=x64` in a Visual Studio Developer Command Prompt.

### Speak in a call on Windows

Open **Mic setup**. Choose your headphones under **Playback** and the cable under **Output**. Then select the cable’s recording device in your chat app.

| Device | MyVoice output | Microphone in chat |
| --- | --- | --- |
| Virtual Audio Cable | Line 1 | Line 1 |
| VB-CABLE | CABLE Input | CABLE Output |

MyVoice lists active Windows playback devices, including mixers. It doesn't install a driver or change your Windows defaults. Click **Refresh** if you connected a device while setup was open.

**Output volume** controls what you send. **Playback volume** controls previews and the copy you hear when **Hear myself** is checked. Set a slider to zero to mute that route. If both routes use the same device, speech plays once.

MyVoice remembers your selections. If your headphones disconnect, chat can keep working. If the selected output goes missing, reconnect it and refresh or choose another output.

## Voices and languages

Choose **Settings → App language** to change the menus. Windows also has a **Voice language** filter. MyVoice reads the text you type in the selected voice. It doesn't translate messages.

| Speech | Female | Male | Pronunciation |
| --- | --- | --- | --- |
| Japanese | Alpha | Kumo | NMeCab with IPADIC, then Kokoro |
| Russian | Natasha | Denis | Piper with Russian eSpeak |
| Spanish | Dora | Alex | Kokoro with Spanish eSpeak |

Five voices can speak English with a Japanese or Russian accent. Alpha and Natasha have separate native and accented English entries, with distinct preview recordings.

To add a Piper voice, download its `.onnx` and matching `.onnx.json` files from a trusted source. Keep both files in the same folder. On Linux, follow [Add a Piper voice](linux/README.md#add-a-piper-voice). On Windows, open **Settings** and find **Add a Piper voice**. Click **Choose model…** and select the `.onnx` file. Removing a voice pack from MyVoice leaves the files on disk.

## Shortcuts and privacy

**Edit presets** lets you change six quick phrases and assign optional shortcuts. On Windows, enable background shortcuts to use them while MyVoice is minimized. **Esc** stops speech on both devices.

Drafts, queued messages and Repeat stay in memory. MyVoice saves preferences, custom presets and pronunciation rules locally in `%LOCALAPPDATA%\MyVoice\settings.xml` on Windows or `~/.config/MyVoice/settings.json` on Linux by default. A new profile starts with Bella, dark mode, normal speed, and blank shortcuts.

On Windows, see [Start here](Start%20here.txt) for the controls, themes, and pronunciation examples.

## Development

The [Avalonia app](linux) shares its voice catalog, text processing, translations and speech helper with Windows. The [WPF app](src/MyVoice) and [C++ speech helper](src/VoiceHost) are separate projects in the same solution. See [Translating the interface](src/MyVoice/Localization/README.md) to edit the menus and voice introductions.

## License

MyVoice and VoiceHost are free software. You may redistribute and modify them under the [GNU General Public License](LICENSE) as published by the Free Software Foundation, version 3 or any later version, without warranty. The [third-party notices](THIRD_PARTY_NOTICES.md) cover the separately licensed libraries, dictionaries and voices. Find them in the app folder or on Windows under **Settings → About & licenses**.
