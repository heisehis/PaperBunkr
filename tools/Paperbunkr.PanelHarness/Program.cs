using Paperbunkr.App.Services.Reader.Panels;
using Paperbunkr.PanelHarness.Common;
using Paperbunkr.PanelHarness.Modes;

var a = new Args(args);

if (a.Has("--probe"))
{
    string? model = a.Required("--probe");
    if (model is null)
    {
        return 2;
    }

    using var probe = new Microsoft.ML.OnnxRuntime.InferenceSession(model);
    foreach (var i in probe.InputMetadata) Console.WriteLine($"in  {i.Key}: {i.Value.ElementDataType} [{string.Join(",", i.Value.Dimensions)}]");
    foreach (var o in probe.OutputMetadata) Console.WriteLine($"out {o.Key}: {o.Value.ElementDataType} [{string.Join(",", o.Value.Dimensions)}]");
    return 0;
}

if (a.Has("--selftest"))
{
    return SelfTest.Run();
}

string modelPath = a.Str("--model", "");
if (modelPath.Length == 0)
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        string candidate = Path.Combine(dir.FullName, "src", "Paperbunkr.App", "PanelModel", "panel-detector.onnx");
        if (File.Exists(candidate))
        {
            modelPath = candidate;
            break;
        }
    }
}

if (modelPath.Length > 0)
{
    PanelDetectionService.ModelPath = modelPath;
}

if (a.Has("--prelabel"))
{
    return PrelabelMode.Run(a);
}

if (a.Has("--order-sheet"))
{
    return OrderSheetMode.Run(a);
}

if (a.Has("--score"))
{
    return ScoreMode.Run(a);
}

return SurveyMode.Run(a);
