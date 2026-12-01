using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Paperbunkr.App.Services;

public enum BootstrapDecision
{
    Normal,

    SafeMode,

    GiveUp,
}

public static class BootstrapSentinel
{
    internal static string? StatePathOverride { get; set; }

    public static string StatePath => StatePathOverride ?? Paperbunkr.Data.AppDataPaths.Combine("bootstrap.state");

    public static BootstrapDecision Evaluate(Version currentVersion)
    {
        var state = TryRead();
        if (state is null)
        {
            return BootstrapDecision.Normal;
        }

        if (state.AppVersion != currentVersion.ToString())
        {
            return BootstrapDecision.Normal;
        }

        return state.Attempts <= 1 ? BootstrapDecision.SafeMode : BootstrapDecision.GiveUp;
    }

    public static void Record(Version currentVersion)
    {
        try
        {
            var existing = TryRead();
            State next;
            if (existing is null || existing.AppVersion != currentVersion.ToString())
            {
                next = new State
                {
                    Attempts = 1,
                    AppVersion = currentVersion.ToString(),
                    FirstFailUtc = null,
                };
            }
            else
            {
                next = new State
                {
                    Attempts = existing.Attempts + 1,
                    AppVersion = existing.AppVersion,
                    FirstFailUtc = existing.FirstFailUtc ?? DateTime.UtcNow,
                };
            }

            Write(next);
            DiagnosticsService.LogMilestone($"Bootstrap sentinel recorded: attempts={next.Attempts}");
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Bootstrap sentinel write failed: {ex.GetType().Name} {ex.Message}");
        }
    }

    public static void Clear() => Delete("Bootstrap sentinel cleared.");

    public static void ResetAfterGiveUp() => Delete("Bootstrap give-up: shown native notice, reset sentinel.");

    private static void Delete(string milestone)
    {
        try
        {
            File.Delete(StatePath);
            DiagnosticsService.LogMilestone(milestone);
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Bootstrap sentinel delete failed: {ex.GetType().Name} {ex.Message}");
        }
    }

    private static State? TryRead()
    {
        try
        {
            if (!File.Exists(StatePath))
            {
                return null;
            }

            return JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath), SerializerOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void Write(State state)
    {
        string? dir = Path.GetDirectoryName(StatePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(StatePath, JsonSerializer.Serialize(state, SerializerOptions));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class State
    {
        [JsonPropertyName("attempts")]
        public int Attempts { get; set; }

        [JsonPropertyName("firstFailUtc")]
        public DateTime? FirstFailUtc { get; set; }

        [JsonPropertyName("appVersion")]
        public string AppVersion { get; set; } = string.Empty;
    }
}
