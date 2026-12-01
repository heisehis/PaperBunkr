using System;

namespace Paperbunkr.Data.Entities;

public class RemovedFilePath
{
    public int Id { get; set; }

    public string FilePath { get; set; } = "";

    public DateTime RemovedAtUtc { get; set; }

    public bool KeepFile { get; set; }
}
