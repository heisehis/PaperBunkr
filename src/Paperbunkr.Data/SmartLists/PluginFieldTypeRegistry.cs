using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists;

public sealed record PluginSmartField(string StorageName, string Label, SmartListDataType Type);

public static class PluginFieldTypeRegistry
{
    private static volatile IReadOnlyDictionary<string, PluginSmartField> _fields = new Dictionary<string, PluginSmartField>();

    public static void Replace(IEnumerable<PluginSmartField> fields) =>
        _fields = fields.GroupBy(f => f.StorageName).ToDictionary(g => g.Key, g => g.First());

    public static IReadOnlyList<PluginSmartField> All => _fields.Values.OrderBy(f => f.Label).ToList();

    public static bool TryGet(string? storageName, out PluginSmartField field)
    {
        if (storageName is not null && _fields.TryGetValue(storageName, out PluginSmartField? found))
        {
            field = found;
            return true;
        }

        field = null!;
        return false;
    }
}
