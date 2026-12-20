using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using System;
using System.IO;
using System.Text.Json;

namespace MyVoice;

internal sealed class Program : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        Directory.CreateDirectory(Profile.Folder);
        FileStream session;
        try { session = File.Open(Path.Combine(Profile.Folder, "session.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException)
        {
            Console.Error.WriteLine("Cannot open the MyVoice session. Check whether MyVoice is already running.");
            return 1;
        }
        using (session)
            return AppBuilder.Configure<Program>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

// Only explicit preferences and presets go to disk. The draft, queue and last phrase stay in memory.
internal sealed class Profile
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MyVoice");
    static readonly string FileName = Path.Combine(Folder, "settings.json");

    public string VoiceId { get; set; } = Voice.DefaultId;
    public string Output { get; set; } = PipeWire.Input;
    public string Playback { get; set; }
    public bool Monitor { get; set; }
    public int Volume { get; set; } = 100;
    public int PlaybackVolume { get; set; } = 75;
    public int Speed { get; set; }
    public string Rules { get; set; } = "weirbo = weir beau";
    public string Language { get; set; } = "en";
    public string[] Phrases { get; set; }
    public string[] Shortcuts { get; set; } = new string[6];
    public int Theme { get; set; }

    public static Profile Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<Profile>(File.ReadAllText(FileName));
            if (settings?.Shortcuts?.Length == 6 && (settings.Phrases == null || settings.Phrases.Length == 6))
                return settings;
        }
        catch (IOException) { }
        catch (JsonException) { }
        return new Profile();
    }

    public void Save()
    {
        string temp = FileName + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, FileName, true);
    }
}
