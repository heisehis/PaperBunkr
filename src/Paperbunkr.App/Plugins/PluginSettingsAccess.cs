using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Paperbunkr.Data;
using Paperbunkr.Data.Credentials;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Plugins;

public sealed class DpapiSecretProtector : ISecretProtector
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Paperbunkr.PluginSettings.v1");

    public static DpapiSecretProtector Instance { get; } = new();

    public bool IsAvailable => DpapiSecrets.IsSupported;

    public string Protect(string plaintext) => DpapiSecrets.Protect(plaintext, Entropy);

    public string? TryUnprotect(string stored) => DpapiSecrets.TryUnprotect(stored, Entropy);

    public bool IsProtected(string stored) => DpapiSecrets.IsProtected(stored);
}

public sealed class PluginSettingsAccess
{
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Func<string, PluginSettingsSchema?> _schemaFor;

    public PluginSettingsAccess(Func<PaperbunkrDbContext> contextFactory, Func<string, PluginSettingsSchema?> schemaFor, ISecretProtector protector)
    {
        _contextFactory = contextFactory;
        _schemaFor = schemaFor;
        Protector = protector;
    }

    public ISecretProtector Protector { get; }

    public PluginSettingsSchema? SchemaFor(string pluginKey) => _schemaFor(pluginKey);

    public string? Get(string pluginKey, string key)
    {
        string? raw = GetRaw(pluginKey, key);
        PluginSettingDefinition? definition = _schemaFor(pluginKey)?.Find(key);
        if (definition is null)
        {
            return raw;
        }

        if (definition.Type == PluginSettingType.Secret && raw is { Length: > 0 } && !Protector.IsProtected(raw) && Protector.IsAvailable)
        {
            WriteRaw(pluginKey, key, Protector.Protect(raw));
        }

        return PluginSettingsSchema.Resolve(definition, raw, Protector);
    }

    public void Set(string pluginKey, string key, string value)
    {
        PluginSettingDefinition? definition = _schemaFor(pluginKey)?.Find(key);
        if (definition?.Type == PluginSettingType.Secret)
        {
            if (!Protector.IsAvailable)
            {
                throw new InvalidOperationException($"Setting '{key}' is a secret, and secrets can't be stored safely on this platform.");
            }

            WriteRaw(pluginKey, key, value.Length == 0 ? value : Protector.Protect(value));
            return;
        }

        WriteRaw(pluginKey, key, value);
    }

    public string? GetRaw(string pluginKey, string key)
    {
        using var context = _contextFactory();
        return context.PluginSettingStates
            .Where(s => s.PluginKey == pluginKey && s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefault();
    }

    public string GetForEditing(string pluginKey, PluginSettingDefinition definition, out bool unreadableSecret)
    {
        unreadableSecret = false;
        string? raw = GetRaw(pluginKey, definition.Key);
        if (raw is null)
        {
            return definition.Default ?? string.Empty;
        }

        if (definition.Type == PluginSettingType.Secret && Protector.IsProtected(raw))
        {
            string? plain = Protector.TryUnprotect(raw);
            unreadableSecret = plain is null;
            return plain ?? string.Empty;
        }

        return raw;
    }

    public bool HasStored(string pluginKey, string key) => GetRaw(pluginKey, key) is not null;

    public bool IsLocked(string pluginKey, PluginSettingDefinition definition) => definition.Locked && HasStored(pluginKey, definition.Key);

    public bool Reset(string pluginKey, string key)
    {
        using var context = _contextFactory();
        var row = context.PluginSettingStates.FirstOrDefault(s => s.PluginKey == pluginKey && s.Key == key);
        if (row is null)
        {
            return false;
        }

        context.PluginSettingStates.Remove(row);
        context.SaveChanges();
        return true;
    }

    public IReadOnlyList<KeyValuePair<string, string>> StoredEntries(string pluginKey)
    {
        using var context = _contextFactory();
        return context.PluginSettingStates
            .Where(s => s.PluginKey == pluginKey)
            .OrderBy(s => s.Key)
            .AsEnumerable()
            .Select(s => new KeyValuePair<string, string>(s.Key, s.Value))
            .ToList();
    }

    private void WriteRaw(string pluginKey, string key, string value)
    {
        using var context = _contextFactory();
        var row = context.PluginSettingStates.FirstOrDefault(s => s.PluginKey == pluginKey && s.Key == key);
        if (row is null)
        {
            context.PluginSettingStates.Add(new PluginSettingState { PluginKey = pluginKey, Key = key, Value = value });
        }
        else
        {
            row.Value = value;
        }

        context.SaveChanges();
    }
}
