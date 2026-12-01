using System.Collections.Generic;

namespace Paperbunkr.App.Services.Input;

public sealed class KeymapConfig
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public Dictionary<string, List<string>> Overrides { get; set; } = [];

    public InputTuning Tuning { get; set; } = new();

    public bool LegacyBindingsImported { get; set; }
}

public sealed class InputTuning
{
    public double SwipeThreshold { get; set; } = 1.5;

    public double StickDeadZone { get; set; } = 0.25;

    public double StickDigitalThreshold { get; set; } = 0.5;

    public double TriggerDeadZone { get; set; } = 0.12;

    public double RepeatInitialMs { get; set; } = 400;

    public double RepeatIntervalMs { get; set; } = 90;
}
