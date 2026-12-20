# MyVoice

MyVoice is a free text-to-speech app for Windows. Type a message to hear it on your speakers or send it to a voice call through a virtual audio cable. Speech runs on your PC.

## Download for Windows x64

Download the **Windows x64** ZIP from the [latest release](https://github.com/i-Baja-i/MyVoice/releases/latest). Extract the entire ZIP to an empty folder and open `MyVoice.exe`. Keep the files together. All 22 voice options are included and speech works offline.

MyVoice needs .NET Framework 4.8 and the [Microsoft Visual C++ x64 runtime](https://aka.ms/vc14/vc_redist.x64.exe). For calls, set up a virtual audio cable as described [below](#speak-in-a-call). You can use speakers or headphones without a cable.

## Build from source

1. Install the [Visual Studio build tools](BUILDING.md#requirements). Clone the repository or extract **Code → Download ZIP**.
2. Open [MyVoice.sln](MyVoice.sln), select **Debug | x64** and press **F5**.
3. Pick a voice and click **Preview**. You can listen on headphones or speakers before setting up a virtual cable.

The first build downloads about 880 MB for the speech engines and all 22 voice options. Speech runs offline after setup. The Debug app is in `build\bin\Debug`.

For a Release build, run `msbuild MyVoice.sln /p:Configuration=Release /p:Platform=x64` in a Visual Studio Developer Command Prompt.

## Speak in a call

Open **Mic setup**. Choose your headphones under **Playback** and your cable or mixer under **Output**. If you already use VB-CABLE, click **Use VB-CABLE** or select **CABLE Input**. In your chat app, select the cable’s recording device as your microphone.

| Device | MyVoice output | Microphone in chat |
| --- | --- | --- |
| Virtual Audio Cable | Line 1 | Line 1 |
| VB-CABLE | CABLE Input | CABLE Output |

Click **Refresh** after connecting a device. **Test output** plays a sample through **Output**. Anyone in your call may hear it. **Preview** on the home screen plays through **Playback** instead.

### Need a cable?

Starting with 1.1.0, the Windows ZIP includes the original [VB-CABLE](https://www.vb-cable.com/) package from VB-Audio. It's optional donationware. Contributions are welcome.

1. In **Mic setup**, click **Set up VB-CABLE** and confirm to open VB-Audio’s installer. Windows will ask for administrator permission.
2. Choose **Install Driver** in the installer, then restart Windows. Check that Windows still uses your usual speakers and microphone by default.
3. Reopen **Mic setup**, choose **CABLE Input** under **Output**, then select **CABLE Output** as the microphone in your chat app.

If you built MyVoice yourself or use 1.0.0, you can [download VB-CABLE from VB-Audio](https://vb-audio.com/Cable/index.htm).

**Output volume** controls what you send. **Playback volume** controls previews and the copy you hear when **Hear myself** is checked. Set a slider to zero to mute that route. If both routes use the same device, speech plays once.

MyVoice remembers your selections. If your headphones disconnect, chat can keep working. If the selected output goes missing, reconnect it and refresh or choose another output.

## Voices and languages

In **Settings**, choose **App language** for menus and **Voice language** to filter voices. MyVoice reads the text you type in the selected voice. It doesn't translate messages.

| Speech | Female | Male | Pronunciation |
| --- | --- | --- | --- |
| Japanese | Alpha | Kumo | NMeCab with IPADIC, then Kokoro |
| Russian | Natasha | Denis | Piper with Russian eSpeak |
| Spanish | Dora | Alex | Kokoro with Spanish eSpeak |

Five voices can speak English with a Japanese or Russian accent. Alpha and Natasha have separate native and accented English entries, with distinct preview recordings.

To add a Piper voice, download its `.onnx` and matching `.onnx.json` files from a trusted source. Keep both files in the same folder. Open **Settings** and find **Add a Piper voice**. Click **Choose model…** and select the `.onnx` file. Removing a voice pack from MyVoice leaves the files on disk.

## Shortcuts and privacy

**Edit presets** lets you change six quick phrases and assign optional shortcuts. Enable background shortcuts to use them while MyVoice is minimized. **Esc** stops speech on both devices.

Drafts, queued messages, Repeat, and up to eight short audio clips stay in memory until you close the app. MyVoice saves your preferences, custom presets, and pronunciation rules in `%LOCALAPPDATA%\MyVoice\settings.xml`. This file stays on your PC. A new profile starts with Bella, dark mode, normal speed, and blank shortcuts.

See [Start here](Start%20here.txt) for the controls, themes, and pronunciation examples.

## Development

The [WPF app](src/MyVoice) and [C++ speech helper](src/VoiceHost) are separate projects in the same solution. See [Translating the interface](src/MyVoice/Localization/README.md) to edit the menus and voice introductions.

## License

MyVoice and VoiceHost are free software. You may redistribute and modify them under the [GNU General Public License](LICENSE) as published by the Free Software Foundation, version 3 or any later version, without warranty. The [third-party notices](THIRD_PARTY_NOTICES.md) cover the separately licensed libraries, dictionaries and voices. Read them offline under **Settings → About & licenses**.
