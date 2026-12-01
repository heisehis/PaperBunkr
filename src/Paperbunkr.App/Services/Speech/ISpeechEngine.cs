using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Speech.Synthesis;

namespace Paperbunkr.App.Services.Speech;

public interface ISpeechEngine : IDisposable
{
    IReadOnlyList<string> Voices { get; }

    string? VoiceName { get; set; }

    int Rate { get; set; }

    event Action<bool>? Completed;

    void Speak(string text);

    void Pause();

    void Resume();

    void Stop();
}

[SupportedOSPlatform("windows")]
public sealed class SystemSpeechEngine : ISpeechEngine
{
    private readonly SpeechSynthesizer _synth = new();

    public SystemSpeechEngine()
    {
        _synth.SpeakCompleted += (_, e) => Completed?.Invoke(e.Cancelled);
    }

    public static ISpeechEngine? TryCreate()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var engine = new SystemSpeechEngine();
            return engine.Voices.Count == 0 ? null : engine;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public IReadOnlyList<string> Voices =>
        _synth.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToList();

    public string? VoiceName
    {
        get => _synth.Voice?.Name;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && Voices.Contains(value))
            {
                _synth.SelectVoice(value);
            }
        }
    }

    public int Rate
    {
        get => _synth.Rate;
        set => _synth.Rate = Math.Clamp(value, -10, 10);
    }

    public event Action<bool>? Completed;

    public void Speak(string text) => _synth.SpeakAsync(text);

    public void Pause() => _synth.Pause();

    public void Resume() => _synth.Resume();

    public void Stop() => _synth.SpeakAsyncCancelAll();

    public void Dispose() => _synth.Dispose();
}
