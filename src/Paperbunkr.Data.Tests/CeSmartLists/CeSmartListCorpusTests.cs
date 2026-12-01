using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.SmartLists.CeImport;
using Xunit.Abstractions;

namespace Paperbunkr.Data.Tests.CeSmartLists;

public class CeSmartListCorpusTests(ITestOutputHelper output)
{
    private const string Variable = "PAPERBUNKR_CE_SMARTLIST_CORPUS";

    [Fact]
    public void EveryFileInTheCorpus_ReadsWithoutThrowing()
    {
        string? folders = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(folders))
        {
            output.WriteLine($"{Variable} is not set; nothing to read.");
            return;
        }

        var reader = new CeSmartListReader();
        int lists = 0, empty = 0, otherKinds = 0, conditions = 0;
        var histogram = new SortedDictionary<string, int>();

        foreach (string file in folders.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .SelectMany(f => Directory.EnumerateFiles(f, "*.cbl", SearchOption.AllDirectories)))
        {
            if (CblFile.Detect(file) != CblFileKind.SmartList)
            {
                otherKinds++;
                continue;
            }

            using FileStream stream = File.OpenRead(file);
            CeSmartListDraft draft = reader.Read(stream, Path.GetFileNameWithoutExtension(file));
            lists++;
            empty += draft.IsEmpty ? 1 : 0;
            conditions += CountConditions(draft.List.RootGroup);
            foreach (CeImportWarning warning in draft.Warnings)
            {
                string key = $"{warning.ConditionType} {warning.Detail}";
                histogram[key] = histogram.GetValueOrDefault(key) + 1;
            }
        }

        output.WriteLine($"smart lists read: {lists}; refused (nothing usable): {empty}; conditions kept: {conditions}; other .cbl files skipped: {otherKinds}");
        foreach ((string what, int count) in histogram)
        {
            output.WriteLine($"  noted x{count}: {what}");
        }
    }

    private static int CountConditions(Paperbunkr.Data.Entities.SmartListConditionGroup group) =>
        group.Conditions.Count + group.ChildGroups.Sum(CountConditions);
}
