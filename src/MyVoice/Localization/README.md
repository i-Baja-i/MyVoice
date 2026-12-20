# MyVoice strings

Each interface language has its own resource file. The same key identifies a control or message in every file.

| File | Contents |
| --- | --- |
| [Strings.en.resx](Strings.en.resx) | English and the reference set of keys |
| [Strings.ja.resx](Strings.ja.resx) | Japanese |
| [Strings.ru.resx](Strings.ru.resx) | Russian |
| [Strings.es.resx](Strings.es.resx) | Spanish |
| [VoiceSamples.resx](VoiceSamples.resx) | Spoken preview sentences, keyed by the voice's language |

## Editing a label

1. Find the screen in the English file. Entries are grouped by feature and sorted within each section.
2. Use the same key in the other three files. Keep placeholders such as `{0}` and `{1}` intact. Their order may change.
3. Use `{DynamicResource Home.Speak}` in XAML or `TextFor("Home.Speak")` in the window code. Keep device IDs, voice model IDs, filenames and user text separate.
4. Run `.\build.ps1` from the project root. Switch to the language you edited and check the narrowest window size.

## Choosing the right language

- Menus, tips and status messages use the interface language.
- The six `Quick.*` entries and preview sentences use the speaking language. Saved phrases, drafts and pronunciation rules belong to the user.
- In `VoiceSamples.resx`, `{0}` is the spoken name. Keep it in each translation. Regenerate the WAV files with `.\build.ps1 -Samples` before packaging.

[Test-Strings.ps1](Test-Strings.ps1) checks for missing, extra, empty or duplicate keys and mismatched placeholders. MSBuild embeds all translations in the app.
