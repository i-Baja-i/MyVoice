using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyVoice;

public partial class MainWindow : Window
{
    readonly Profile profile = Profile.Load();
    readonly PipeWire audio = new();
    readonly VoiceWorker engine = new(Path.Combine(AppContext.BaseDirectory, "voice"));
    readonly CancellationTokenSource lifetime = new();
    readonly Queue<Message> queue = new();
    readonly TextBox[] phrases = new TextBox[6];
    readonly Button[] keys = new Button[6];
    readonly string[] bindings = new string[6];
    readonly List<Voice> catalog;
    PronunciationRules pronunciation;
    CancellationTokenSource current;
    int capturing = -1;
    string last;
    string TextFor(string key) => Localization.Menu(profile.Language)[key];

    record Message(string Text, Voice Voice, int Speed, Output Target, int Level, Output Monitor, int MonitorLevel, bool Preview);

    public MainWindow()
    {
        InitializeComponent();
        catalog = VoiceCatalog.Bundled(engine);
        VoicePacks.AddTo(catalog);
        Voices.ItemsSource = catalog;
        Voices.SelectedItem = catalog.Find(v => v.Id == profile.VoiceId) ?? catalog.FirstOrDefault();
        try { pronunciation = new PronunciationRules(profile.Rules); }
        catch (FormatException) { pronunciation = new PronunciationRules(""); }

        Rate.Value = profile.Speed;
        Level.Value = profile.Volume;
        MonitorLevel.Value = profile.PlaybackVolume;
        Monitor.IsChecked = profile.Monitor;
        foreach (var slider in new[] { Rate, Level, MonitorLevel })
            slider.ValueChanged += (_, _) => ShowLevels();
        Outputs.SelectionChanged += (_, _) => ShowRoute();
        Playback.SelectionChanged += (_, _) => ShowRoute();
        Refresh.Click += async (_, _) => await RefreshDevices();
        Speak.Click += (_, _) => Submit();
        Preview.Click += (_, _) => Enqueue(null, true);
        Repeat.Click += (_, _) => Enqueue(last);
        Stop.Click += (_, _) => Cancel();
        SettingsButton.Click += (_, _) => EditSettings();
        Done.Click += (_, _) => ApplySettings();
        AddHandler(KeyDownEvent, HandleKeys, RoutingStrategies.Tunnel);
        CreateEditors();
        RenderSettings();
        audio.Disconnected += () => Dispatcher.UIThread.Post(() =>
        {
            if (lifetime.IsCancellationRequested || audio.Connected) return;
            Status.Text = TextFor("Status.CheckMic");
            Route.Text = TextFor("Mic.Refresh");
        });
        Opened += async (_, _) =>
        {
            Draft.Focus();
            await RefreshDevices();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => audio.Dispose();
        Closed += (_, _) =>
        {
            lifetime.Cancel();
            Cancel();
            audio.Dispose();
            engine.Dispose();
            Save();
        };
    }

    void ShowLevels()
    {
        RateLabel.Text = Rate.Value == 0 ? TextFor("Home.NormalSpeed") : Rate.Value.ToString("+0;-0");
        LevelLabel.Text = $"{Level.Value:0}%";
        MonitorLabel.Text = $"{MonitorLevel.Value:0}%";
    }

    void ShowRoute()
    {
        bool mic = Outputs.SelectedItem is Output { Name: PipeWire.Input };
        Route.Text = mic ? TextFor("Mic.ChatInput") + " · MyVoice" : TextFor("Status.LocalOnly");
        Monitor.IsEnabled = Playback.SelectedItem != null && !Equals(Outputs.SelectedItem, Playback.SelectedItem);
        Preview.IsEnabled = Playback.SelectedItem != null;
    }

    async Task RefreshDevices()
    {
        var target = (Outputs.SelectedItem as Output)?.Name ?? profile.Output;
        var playback = (Playback.SelectedItem as Output)?.Name ?? profile.Playback;
        Refresh.IsEnabled = false;
        Status.Text = TextFor("Status.Preparing");
        try
        {
            var devices = await audio.Connect(lifetime.Token);
            var local = devices.Where(d => d.Name != PipeWire.Input).ToList();
            Outputs.ItemsSource = devices;
            Playback.ItemsSource = local;
            Outputs.SelectedItem = devices.Find(d => d.Name == target);
            Playback.SelectedItem = playback == null ? local.FirstOrDefault() : local.Find(d => d.Name == playback);
            ShowRoute();
            Status.Text = TextFor(catalog.Count == 0 ? "Status.NoVoice" :
                Outputs.SelectedItem == null ? "Status.CheckMic" : "Status.Ready");
        }
        catch (OperationCanceledException) { }
        catch (Exception error)
        {
            Outputs.ItemsSource = Playback.ItemsSource = null;
            ShowRoute();
            Status.Text = error.Message;
        }
        finally { Refresh.IsEnabled = true; }
    }

    void Submit()
    {
        if (Enqueue(Draft.Text)) Draft.Clear();
        Draft.Focus();
    }

    bool Enqueue(string text, bool preview = false)
    {
        if (!preview && string.IsNullOrWhiteSpace(text)) return false;
        if (Voices.SelectedItem is not Voice voice) return Error("Status.NoVoice");
        var target = (preview ? Playback : Outputs).SelectedItem as Output;
        if (target == null || (target.Name == PipeWire.Input && !audio.Connected))
            return Error(preview ? "Mic.PlaybackMissing" : "Status.CheckMic");
        if (queue.Count >= 20) return Error("Home.QueueFull");
        bool monitor = !preview && Monitor.IsEnabled && Monitor.IsChecked == true;
        int volume = (int)Math.Round(preview ? MonitorLevel.Value : Level.Value);
        if (volume == 0 && !monitor) return Error("Status.Muted");
        queue.Enqueue(new Message(preview ? voice.PreviewSpeech : pronunciation.Apply(text.Trim()), voice,
            (int)Rate.Value, target, volume, monitor ? Playback.SelectedItem as Output : null,
            (int)Math.Round(MonitorLevel.Value), preview));
        if (!preview)
        {
            last = text;
            Repeat.IsEnabled = true;
        }
        if (current == null) _ = DrainQueue();
        else Status.Text = $"{queue.Count} {TextFor("Home.Queued")}";
        return true;
    }

    bool Error(string key)
    {
        Status.Text = TextFor(key);
        return false;
    }

    async Task DrainQueue()
    {
        while (queue.TryDequeue(out var message))
        {
            using var stop = new CancellationTokenSource();
            current = stop;
            try
            {
                Status.Text = TextFor("Status.Preparing");
                var pcm = await Task.Run(() => engine.Generate(message.Text, message.Voice, message.Speed, stop.Token));
                stop.Token.ThrowIfCancellationRequested();
                Status.Text = TextFor(message.Preview ? "Home.Preview" : "Status.Speaking");
                var main = audio.Play(pcm, message.Target, message.Level, stop.Token);
                var monitor = message.Monitor == null ? Task.CompletedTask :
                    audio.Play(pcm, message.Monitor, message.MonitorLevel, stop.Token);
                await Task.WhenAll(main, monitor);
                Status.Text = TextFor("Status.Ready");
            }
            catch (Exception) when (stop.IsCancellationRequested) { }
            catch (Exception error)
            {
                queue.Clear();
                Status.Text = error.GetBaseException().Message;
            }
            finally { current = null; }
        }
    }

    void Cancel()
    {
        queue.Clear();
        current?.Cancel();
        Status.Text = TextFor("Status.Ready");
    }

    void Save()
    {
        profile.VoiceId = (Voices.SelectedItem as Voice)?.Id ?? profile.VoiceId;
        profile.Output = (Outputs.SelectedItem as Output)?.Name ?? profile.Output;
        profile.Playback = (Playback.SelectedItem as Output)?.Name ?? profile.Playback;
        profile.Monitor = Monitor.IsChecked == true;
        profile.Volume = (int)Math.Round(Level.Value);
        profile.PlaybackVolume = (int)Math.Round(MonitorLevel.Value);
        profile.Speed = (int)Rate.Value;
        try { profile.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status.Text = e.Message; }
    }
}
