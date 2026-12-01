namespace Paperbunkr.App.Scraper;

public sealed class PreviewRowViewModel(string label, string text, bool isProblem)
{
    public string Label { get; } = label;

    public string Text { get; } = text;

    public bool IsProblem { get; } = isProblem;

    public bool IsNotProblem => !IsProblem;
}
