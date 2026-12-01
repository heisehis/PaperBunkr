using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Abstractions.Native;
using Paperbunkr.Plugins.Abstractions.Ui;
using Paperbunkr.Plugins.Automation;
using Paperbunkr.Plugins.Theme;

namespace Paperbunkr.App.Plugins;

public sealed class PaperbunkrNativePluginEnvironment : INativePluginUiEnvironment
{
    private readonly PaperbunkrPluginEnvironment _inner;
    private readonly IActivityService _activity;
    private readonly NativePluginModalHostViewModel _modalHost;

    public PaperbunkrNativePluginEnvironment(PaperbunkrPluginEnvironment inner, IActivityService activity, NativePluginModalHostViewModel modalHost)
    {
        _inner = inner;
        _activity = activity;
        _modalHost = modalHost;
    }

    public Func<PaperbunkrDbContext> CreateDbContext { get; } = PaperbunkrDb.CreateContext;

    public Func<ActivityJobKind, string, bool, IPluginActivityHandle> StartActivityJob =>
        (kind, title, cancellable) => new PluginActivityHandleAdapter(_activity.StartJob(kind, title, cancellable));

    public Task<TResult> ShowModalAsync<TResult>(Func<Action<TResult>, Control> contentFactory) =>
        _modalHost.ShowAsync(contentFactory);

    public IDisposable BeginModalBatch(Control header) => _modalHost.BeginBatch(header);

    public IPluginHostWindow MainWindow => _inner.MainWindow;
    public IApplication App => _inner.App;
    public IOpenBooksManager OpenBooks => _inner.OpenBooks;
    public IBrowser Browser => _inner.Browser;
    public IComicDisplay ComicDisplay => _inner.ComicDisplay;
    public IMetadataGraph Metadata => _inner.Metadata;
    public IRulesEngine Rules => _inner.Rules;
    public IMetadataWriter Writer => _inner.Writer;
    public IThemePlugin ThemePlugin => _inner.ThemePlugin;
    public IPluginActivity Activity => _inner.Activity;
    public IPluginLogger Log => _inner.Log;
    public IPluginFields Fields => _inner.Fields;
    public IPluginProviders Providers => _inner.Providers;
    public IPluginHttp Http => _inner.Http;
    public IEnumerable<string> LibraryPaths => _inner.LibraryPaths;

    public string CommandPath
    {
        get => _inner.CommandPath;
        set => _inner.CommandPath = value;
    }

    public string PluginKey
    {
        get => _inner.PluginKey;
        set => _inner.PluginKey = value;
    }

    public string? GetSetting(string key) => _inner.GetSetting(key);

    public void SetSetting(string key, string value) => _inner.SetSetting(key, value);

    public string Localize(string resourceKey, string elementKey, string text) => _inner.Localize(resourceKey, elementKey, text);

    public object Clone() => new PaperbunkrNativePluginEnvironment((PaperbunkrPluginEnvironment)_inner.Clone(), _activity, _modalHost);
}
