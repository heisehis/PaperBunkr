using Paperbunkr.Data.Entities;
using Paperbunkr.Data.SmartLists.CeImport;

namespace Paperbunkr.Data.ReadingLists;

public sealed record CblImportResult(
    CblFileKind Kind,
    ReadingList? ReadingList,
    SmartList? SmartList,
    IReadOnlyList<CeImportWarning> Warnings,
    string? RefusedReason)
{
    public bool Refused => RefusedReason is not null;

    public Matching.ImportReport? Report { get; init; }
}

public static class CblImport
{
    public static CblImportResult ImportAny(PaperbunkrDbContext context, string path)
    {
        switch (CblFile.Detect(path))
        {
            case CblFileKind.SmartList:
                SmartListImportResult smart = SmartListFileImporter.Import(context, path);
                return new CblImportResult(CblFileKind.SmartList, null, smart.List, smart.Warnings, smart.RefusedReason);

            case CblFileKind.ReadingList:
                var (list, report) = CblReadingListIO.ImportWithReport(context, path);
                return new CblImportResult(CblFileKind.ReadingList, list, null, Array.Empty<CeImportWarning>(), null) { Report = report };

            default:
                throw new InvalidDataException($"'{path}' is not a valid CBL list.");
        }
    }
}
