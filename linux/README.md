# MyVoice on Linux

This preview targets x86-64 Linux desktops with glibc, PipeWire and WirePlumber. It uses X11 or XWayland for the window. Keep your usual desktop audio session running.

## First run

On Ubuntu 24.04 Desktop, install the [.NET 10 SDK](https://learn.microsoft.com/dotnet/core/install/linux-ubuntu-install), C++ compiler and supporting tools.

```bash
sudo apt update
sudo apt install dotnet-sdk-10.0 g++ curl tar bzip2 unzip pipewire-bin wireplumber libfontconfig1 libx11-6 libice6 libsm6
```

From the root of the extracted source or Git checkout, run the following as your normal desktop user.

```bash
bash linux/run.sh
```

The script builds the app and native voice helper. On first use it downloads the 22 voice options, speech libraries and dictionary, and checks SHA-256 hashes against [the shared manifest](../tools/Build/dependencies.csv) and [Linux downloads](dependencies.csv). Leave room for the downloaded archives and the extracted files. Use `bash linux/run.sh --build` to build without opening a window.

For later launches, open `build/linux/MyVoice` directly. Speech works offline. Keep the app folder together. Run the setup script again after updating the source.

## Speak in a call

1. Leave **Output** on **MyVoice**. Choose your headphones under **Playback** and use **Preview** to hear the selected voice locally.
2. Select **MyVoice** as the microphone in your chat or recording app. Try the app's mic check before joining a call.
3. Type a message and press **Enter**. **Shift + Enter** inserts a new line. **Esc** stops speech and clears the queue. **Ctrl + R** repeats your last message.
4. Enable **Hear myself** to listen while speaking. The two volume controls are independent. If both destinations are the same, MyVoice plays only one copy.

The app runs [pw-loopback](https://docs.pipewire.org/page_man_pw-loopback_1.html) with a virtual sink called **MyVoice Input** connected to a virtual microphone called **MyVoice**. It sends speech using [pw-cat](https://docs.pipewire.org/page_man_pw-cat_1.html). It does not record your physical microphone or set system defaults. Leave your desktop's default sound output on your usual speakers or headphones. Other programs sending audio to **MyVoice Input** can also be heard through this microphone. The virtual devices disappear when MyVoice closes normally.

## Preferences

**Settings** contains the interface language, theme, pronunciation rules, six editable phrases and optional shortcuts. Click a shortcut button and press a key combination. Backspace clears it. Shortcuts start blank and work while MyVoice has focus. The Linux preview has no global hotkeys, custom background images or Windows system voices.

Settings are saved to `$XDG_CONFIG_HOME/MyVoice/settings.json`, normally `~/.config/MyVoice/settings.json`. Drafts, the queue and the last spoken message stay in memory.

## Add a Piper voice

Place a trusted eSpeak-based Piper model and its matching config in `~/.local/share/MyVoice/voices/` (or `$XDG_DATA_HOME/MyVoice/voices/`). For example, use `speaker.onnx` and `speaker.onnx.json`. Restart MyVoice. Remove both files to remove the voice.

## Troubleshooting

- **No MyVoice microphone** — Run `wpctl status` in the same desktop session. Check that `pw-loopback`, `pw-dump` and `pw-cat` are available. Click **Refresh** after restarting PipeWire or reconnecting a device.
- **Missing in the chat app** — Open MyVoice first, then reopen the chat app's audio settings. Check microphone permissions and the app's access to PipeWire or its PulseAudio compatibility service.
- **Missing voice files** — Close the app, remove `build/linux/voices.version` and run setup again. For checksum errors, verify the source and remove only the affected cached download before retrying.
- **Japanese text shows squares** — Install a Japanese font such as Noto Sans CJK.

The [Linux workflow](../.github/workflows/linux.yml) builds on Ubuntu and checks for speech on the virtual microphone in an isolated audio session.
