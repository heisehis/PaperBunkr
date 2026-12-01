using Paperbunkr.Data.Entities;

namespace Paperbunkr.Plugins.Automation;

public interface IMetadataWriter
{
    bool SetFormat(Issue issue, string? value);

    bool SetBookAge(Issue issue, string? value);

    bool SetCustomValue(Issue issue, string name, string? value);

    bool AddTag(Issue issue, string tag);

    bool RemoveTag(Issue issue, string tag);

    IMetadataWriteBatch BeginBatch() => throw new NotSupportedException("Write batches need Plugin API 4.5.");
}
