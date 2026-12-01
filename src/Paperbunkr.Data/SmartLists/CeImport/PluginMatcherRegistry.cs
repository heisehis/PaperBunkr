using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists.CeImport;

public sealed class PluginMatcherRegistry
{
    private readonly Dictionary<string, Func<string, string, SmartListCondition?>> _factories = new(StringComparer.OrdinalIgnoreCase);

    public static PluginMatcherRegistry Default { get; } = CreateDefault();

    private static PluginMatcherRegistry CreateDefault()
    {
        var registry = new PluginMatcherRegistry();

        registry.Register("findProposedValues", (fields, _) => new SmartListCondition
        {
            Field = SmartListField.HasProposedValue,
            Operator = SmartListOperator.Is,
            Value = fields,
        });
        registry.Register("SameXDifferentY", (x, y) => new SmartListCondition
        {
            Field = SmartListField.SameXDifferentY,
            Operator = SmartListOperator.Is,
            Value = x,
            Value2 = y,
        });
        return registry;
    }

    public void Register(string pluginKey, Func<string, string, SmartListCondition?> factory)
    {
        lock (_factories)
        {
            _factories[pluginKey] = factory;
        }
    }

    public bool IsRegistered(string pluginKey)
    {
        lock (_factories)
        {
            return _factories.ContainsKey(pluginKey);
        }
    }

    public SmartListCondition? TryCreate(string? pluginKey, string value, string value2)
    {
        if (string.IsNullOrEmpty(pluginKey))
        {
            return null;
        }

        Func<string, string, SmartListCondition?>? factory;
        lock (_factories)
        {
            _factories.TryGetValue(pluginKey, out factory);
        }

        return factory?.Invoke(value, value2);
    }
}
