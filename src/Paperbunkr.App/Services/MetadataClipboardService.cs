using System;
using System.Collections.Generic;

namespace Paperbunkr.App.Services;

public sealed record MetadataClipboardContent(string SourceCaption, IReadOnlyDictionary<string, string?> Fields);

public sealed class MetadataClipboardService
{
    public static readonly MetadataClipboardService Shared = new();

    public const string StoryArcNumberKey = "Story Arc Number";

    public const string FinalIssueKey = "Final Issue";

    public MetadataClipboardContent? Content { get; private set; }

    public bool HasContent => Content is not null;

    public event EventHandler? Changed;

    public void Set(MetadataClipboardContent content)
    {
        Content = content;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
