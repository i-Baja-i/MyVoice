using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MyVoice;

internal record Output(string Name, string Label, string Serial)
{
    public override string ToString() => Label;
}

internal sealed class PipeWire : IDisposable
{
    public const string Input = "myvoice.input";
    const string Mic = "myvoice.mic";
    Process loopback;
    bool rawFlag;

    public bool Connected => loopback is { HasExited: false };
    public event Action Disconnected;

    static Process Start(string command, params string[] args)
    {
        var info = new ProcessStartInfo(command)
        {
            UseShellExecute = false,
            RedirectStandardInput = command == "pw-cat",
            RedirectStandardOutput = command == "pw-dump" || args.Contains("--help"),
            RedirectStandardError = command != "pw-loopback"
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        try { return Process.Start(info); }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new IOException($"Cannot start {command}. Install the PipeWire command-line tools.", e);
        }
    }

    public async Task<List<Output>> Connect(CancellationToken token)
    {
        if (!Connected)
        {
            loopback?.Dispose();
            // Older pw-cat releases read raw PCM from stdin without a --raw switch.
            using var help = Start("pw-cat", "--help");
            using var cancel = token.Register(() => Kill(help));
            var usage = help.StandardOutput.ReadToEndAsync(token);
            var notes = help.StandardError.ReadToEndAsync(token);
            await help.WaitForExitAsync(token);
            rawFlag = (await usage + await notes).Contains("--raw", StringComparison.Ordinal);
            // Both ends are virtual devices. Neither is connected to a physical microphone.
            loopback = Start("pw-loopback", "--name=MyVoice", "--channels=1", "-m", "[ MONO ]",
                "--capture-props=media.class=Audio/Sink node.name=" + Input +
                " node.description=\"MyVoice Input\" node.virtual=true priority.session=0",
                "--playback-props=media.class=Audio/Source node.name=" + Mic +
                " node.description=MyVoice node.virtual=true priority.session=0");
            loopback.Exited += (sender, _) => { if (sender == loopback) Disconnected?.Invoke(); };
            loopback.EnableRaisingEvents = true;
        }

        for (int attempt = 0; attempt < 15; attempt++)
        {
            token.ThrowIfCancellationRequested();
            var devices = await Devices(token);
            if (!Connected) throw new IOException("pw-loopback stopped. Check that PipeWire is running.");
            if (devices.Mic && devices.Outputs.Any(d => d.Name == Input)) return devices.Outputs;
            await Task.Delay(120, token);
        }
        throw new IOException("MyVoice microphone unavailable. Check PipeWire and WirePlumber, then refresh.");
    }

    static async Task<(bool Mic, List<Output> Outputs)> Devices(CancellationToken token)
    {
        using var process = Start("pw-dump");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        using var stop = deadline.Token.Register(() => Kill(process));
        var errors = process.StandardError.ReadToEndAsync();
        string json = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync(token);
        if (process.ExitCode != 0) throw new IOException("PipeWire: " + (await errors).Trim());

        using var graph = JsonDocument.Parse(json);
        var outputs = new List<Output>();
        bool mic = false;
        foreach (var item in graph.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("type", out var type) || type.GetString() != "PipeWire:Interface:Node" ||
                !item.TryGetProperty("info", out var info) || !info.TryGetProperty("props", out var props) ||
                !props.TryGetProperty("node.name", out var node) || !props.TryGetProperty("media.class", out var media) ||
                !props.TryGetProperty("object.serial", out var serial)) continue;
            string name = node.GetString();
            if (media.GetString() == "Audio/Source" && name == Mic) mic = true;
            if (media.GetString() != "Audio/Sink") continue;
            string label = props.TryGetProperty("node.description", out var description) ? description.ToString() : name;
            outputs.Add(new Output(name, name == Input ? "MyVoice" : label, serial.ToString()));
        }
        return (mic, outputs);
    }

    public async Task Play(byte[] pcm, Output output, int volume, CancellationToken token)
    {
        if (output == null) throw new IOException("Choose an audio device.");
        if (output.Name == Input && !Connected) throw new IOException("MyVoice microphone disconnected.");
        if (volume == 0) return;
        token.ThrowIfCancellationRequested();
        // A serial cannot silently switch to a different device when headphones disconnect.
        var args = new List<string> { "--playback", "--target=" + output.Serial,
            "--properties=node.dont-fallback=true node.dont-reconnect=true node.follow-default-target=false",
            "--rate=22050", "--channels=1", "--format=s16" };
        if (rawFlag) args.Add("--raw");
        args.Add("-");
        using var process = Start("pw-cat", args.ToArray());
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(8 + pcm.Length / Pcm.BytesPerSecond));
        using var stop = deadline.Token.Register(() => Kill(process));
        var errors = process.StandardError.ReadToEndAsync();
        try
        {
            await using (var input = process.StandardInput.BaseStream)
                await input.WriteAsync(Pcm.WithVolume(pcm, volume), token);
            await process.WaitForExitAsync(token);
            if (process.ExitCode != 0) throw new IOException((await errors).Trim());
        }
        catch (IOException e)
        {
            token.ThrowIfCancellationRequested();
            throw new IOException($"Cannot play on {output.Label}. Refresh devices. {e.Message}", e);
        }
        finally { Kill(process); }
    }

    static void Kill(Process process)
    {
        try { if (!process.HasExited) process.Kill(); }
        catch (InvalidOperationException) { }
    }

    public void Dispose()
    {
        var process = Interlocked.Exchange(ref loopback, null);
        if (process == null) return;
        Kill(process);
        process.Dispose();
    }
}
