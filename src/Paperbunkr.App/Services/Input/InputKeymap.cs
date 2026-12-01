using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Services.Input;

public sealed class InputKeymap
{
    private static readonly IReadOnlyList<InputAction> NoActions = [];

    private readonly IInputActionCatalog _catalog;
    private readonly Dictionary<string, IReadOnlyList<InputBinding>> _effective = new(StringComparer.Ordinal);
    private readonly Dictionary<InputBinding, List<InputAction>> _index = [];

    public InputKeymap(IInputActionCatalog catalog, KeymapConfig config)
    {
        _catalog = catalog;
        Config = config;
        Rekeyed = Rebuild();
    }

    public bool Rekeyed { get; }

    public KeymapConfig Config { get; }

    public event EventHandler? Changed;

    public bool Rebuild()
    {
        bool rekeyed = false;
        foreach (var info in _catalog.All)
        {
            if (info.FormerIds is not { Count: > 0 } former)
            {
                continue;
            }

            foreach (string old in former)
            {
                if (Config.Overrides.Remove(old, out var list))
                {
                    rekeyed = true;
                    Config.Overrides.TryAdd(info.Id, list);
                }
            }
        }

        _effective.Clear();
        _index.Clear();
        foreach (var info in _catalog.All)
        {
            var bindings = Config.Overrides.TryGetValue(info.Id, out var texts) ? ParseAll(texts) ?? info.Defaults : info.Defaults;
            _effective[info.Id] = bindings;
            foreach (var binding in bindings)
            {
                if (!_index.TryGetValue(binding, out var actions))
                {
                    _index[binding] = actions = [];
                }

                actions.Add(info.Action);
            }
        }

        return rekeyed;
    }

    public IReadOnlyList<InputBinding> GetBindings(InputAction action) =>
        action.Id is { } id && _effective.TryGetValue(id, out var bindings) ? bindings : [];

    public bool IsCustomised(InputAction action) => action.Id is { } id && Config.Overrides.ContainsKey(id);

    public IReadOnlyList<InputAction> Resolve(InputBinding binding) => _index.TryGetValue(binding, out var actions) ? actions : NoActions;

    public void Set(InputAction action, IReadOnlyList<InputBinding> bindings)
    {
        var info = _catalog.Find(action) ?? throw new ArgumentException($"'{action}' is not a registered action.", nameof(action));
        var distinct = bindings.Where(b => b.IsDefined).Distinct().ToList();
        if (distinct.SequenceEqual(info.Defaults))
        {
            Config.Overrides.Remove(info.Id);
        }
        else
        {
            Config.Overrides[info.Id] = distinct.Select(b => b.ToString()).ToList();
        }

        Rebuild();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset(InputAction action)
    {
        if (action.Id is { } id && Config.Overrides.Remove(id))
        {
            Rebuild();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ResetAll()
    {
        if (Config.Overrides.Count > 0)
        {
            Config.Overrides.Clear();
            Rebuild();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<InputConflict> FindConflicts(InputAction action, InputBinding binding)
    {
        var info = _catalog.Find(action);
        if (info is null || !_index.TryGetValue(binding, out var sharing))
        {
            return [];
        }

        var conflicts = new List<InputConflict>();
        foreach (var other in sharing)
        {
            if (other.Equals(action) || _catalog.Find(other) is not { } otherInfo)
            {
                continue;
            }

            if (otherInfo.Scope.Name == info.Scope.Name && otherInfo.Context.Overlaps(info.Context))
            {
                conflicts.Add(new InputConflict(other, binding));
            }
        }

        return conflicts;
    }

    private static IReadOnlyList<InputBinding>? ParseAll(List<string>? texts)
    {
        if (texts is null || texts.Count == 0)
        {
            return [];
        }

        var parsed = new List<InputBinding>(texts.Count);
        foreach (string text in texts)
        {
            if (InputBinding.TryParse(text, out var binding) && !parsed.Contains(binding))
            {
                parsed.Add(binding);
            }
        }

        return parsed.Count > 0 ? parsed : null;
    }
}
