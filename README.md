# MyVoice

Type a message and click **Speak** to send it to a call or hear it on your PC. MyVoice runs offline on Windows x64 with 22 voice options in English, Japanese, Russian and Spanish.

## Get started

1. Open [Releases](https://github.com/i-Baja-i/MyVoice/releases) and download the **Windows x64** ZIP. Choose the **VBInclude** edition to install VB-CABLE from MyVoice.
2. Right-click the ZIP, choose **Extract All**, then open `MyVoice.exe` in the extracted folder.
3. Open **Mic setup** and choose your headphones or speakers under **Playback**.

Just listening on your PC? Choose the same device under **Output**, click **Done** and start typing.

## How VB-CABLE works

VB-CABLE acts like a virtual microphone. MyVoice sends speech to **CABLE Input**. Discord or your game picks it up from **CABLE Output**.

### Enable it for calls

Already use a cable or mixer? Select it under **Output** and skip installation.

1. Scroll down in **Mic setup** and click **Set up VB-CABLE**. MyVoice checks your PC first. If you see **Use VB-CABLE**, click it and skip to step 3.
2. Confirm setup, approve the Windows administrator prompt, click **Install Driver** in VB-Audio’s installer, then restart Windows. Reopen MyVoice and **Mic setup**.
3. Set **Output** to **CABLE Input** in MyVoice. In Discord or your game, set the **microphone** to **CABLE Output**.
4. Click **Test output** and watch the mic meter in your chat app. Anyone in the call can hear the sample. Click **Done**.

Turn on **Hear myself** to hear your messages through your headphones too.

Thanks to [VB-Audio](https://www.vb-cable.com/) for making VB-CABLE. It’s donationware. If it helps you, please consider [supporting their work](https://vb-audio.com/Services/licensing.htm).

## More help

- **Settings → Keybindings** lets you assign shortcuts for playback, monitoring, pinning and all six phrases. New profiles start with no shortcuts.
- [Quick guide](Start%20here.txt) covers shortcuts, presets, pronunciation and adding Piper voices.
- MyVoice requires .NET Framework 4.8 and the [Microsoft Visual C++ x64 runtime](https://aka.ms/vc14/vc_redist.x64.exe).
- **Building from source?** Follow [BUILDING.md](BUILDING.md), open [MyVoice.sln](MyVoice.sln) in Visual Studio, select **Debug | x64** and press **F5**. Local builds link to [VB-Audio](https://vb-audio.com/Cable/index.htm) for the driver.
- [Translate the interface](src/MyVoice/Localization/README.md)

MyVoice clears recent messages when you close the app. It saves preferences, presets and pronunciation rules in `%LOCALAPPDATA%\MyVoice\settings.xml`.

MyVoice and VoiceHost are licensed under [GPL-3.0-or-later](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.md) for VB-CABLE, voices and other dependencies.
