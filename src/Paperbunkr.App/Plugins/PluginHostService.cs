using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels;
using Paperbunkr.App.Views;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Events;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Abstractions.Ui;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.Plugins;

public sealed class PluginHostService
{
    public PluginEngine Engine { get; } = new();

    private MainViewModel? _main;
    private IPluginEnvironment? _environment;

    public static PluginHostService? Current { get; private set; }

    public void Initialize(MainViewModel main, Window mainWindow)
    {
        _main = main;
        Current = this;

        new PluginPackageService().ApplyPendingChanges();

        var baseEnvironment = new PaperbunkrPluginEnvironment
        {
            MainWindow = new PaperbunkrPluginHostWindow(mainWindow),
            App = new PaperbunkrApplication(main),
            OpenBooks = new PaperbunkrOpenBooksManager(main),
            Browser = new PaperbunkrBrowser(main),
            ComicDisplay = new PaperbunkrComicDisplay(main.Reader),
            Metadata = new PaperbunkrMetadataGraph(),
            Rules = new PaperbunkrRulesEngine(),
            Writer = new PaperbunkrMetadataWriter
            {
                ShowDialog = request => Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => main.Dialogs.ShowAsync(request)),
            },
            ThemePlugin = new PaperbunkrThemePlugin(),
            ActivityService = main.Activity,
            ResolvePluginName = key => Engine.PackageNames.GetValueOrDefault(key, key),
            SettingsAccess = Settings,
            FieldSchemaFor = key => Engine.FieldSchemas.GetValueOrDefault(key),
            NetworkHostsFor = key => Engine.NetworkHosts.GetValueOrDefault(key) ?? Array.Empty<string>(),
            ProviderRegistry = Providers,
        };

        _environment = new PaperbunkrNativePluginEnvironment(baseEnvironment, main.Activity, main.NativePluginModalHost);

        PluginReadingListSource.Install(Providers);
        DiscoverAndApplyOverrides();

        ActivityForAlerts = main.Activity;
        AttachDomainEvents(main.ReadingEvents, LibraryEvents.Default);

        InvokeAndReport(PluginHooks.Startup, env => new StartupHookGlobals { Environment = env });
        DeveloperMode = PluginDeveloperSettings.LoadDeveloperMode();
    }

    public void RediscoverPlugins() => DiscoverAndApplyOverrides();

    private PluginFolderWatcher? _watcher;
    private bool _developerMode;

    internal TimeSpan ReloadQuietPeriod { get; set; } = TimeSpan.FromMilliseconds(500);

    internal Action<Action> PostToUi { get; set; } = action => Avalonia.Threading.Dispatcher.UIThread.Post(action);

    internal Func<string> PluginsRoot { get; set; } = () => PluginPaths.RootDirectory;

    public event Action<IReadOnlyList<string>>? PluginsReloaded;

    public bool DeveloperMode
    {
        get => _developerMode;
        set
        {
            if (_developerMode == value)
            {
                return;
            }

            _developerMode = value;
            _watcher?.Dispose();
            _watcher = null;
            if (value)
            {
                try
                {
                    _watcher = new PluginFolderWatcher(PluginsRoot(), ReloadQuietPeriod, paths => PostToUi(() => ReloadChanged(paths)));
                }
                catch (Exception ex)
                {
                    DiagnosticsService.LogMilestone($"Plugin developer mode: couldn't watch the plugins folder: {ex.Message}");
                }
            }
        }
    }

    public async Task<string?> OpenNewPluginDialogAsync()
    {
        if (_environment is not INativePluginUiEnvironment uiEnvironment)
        {
            return null;
        }

        PluginScaffoldResult? result;
        try
        {
            result = await uiEnvironment.ShowModalAsync<PluginScaffoldResult?>(resolve => new NewPluginDialogView
            {
                DataContext = new NewPluginDialogViewModel(PluginsRoot(), AppContext.BaseDirectory, resolve),
            });
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        if (result is not { Succeeded: true, Folder: { } folder })
        {
            return null;
        }

        RediscoverPlugins();
        return KeysForPaths(new[] { System.IO.Path.Combine(folder, "plugin.xml") }).FirstOrDefault();
    }

    internal IReadOnlyList<string> KeysForPaths(IEnumerable<string> paths)
    {
        var keys = new List<string>();
        foreach ((string key, string folder) in Engine.PackageFolders)
        {
            string prefix = folder.TrimEnd('\\', '/') + System.IO.Path.DirectorySeparatorChar;
            if (paths.Any(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                keys.Add(key);
            }
        }

        return keys;
    }

    internal void ReloadChanged(IReadOnlyList<string> paths)
    {
        RediscoverPlugins();
        IReadOnlyList<string> keys = KeysForPaths(paths);
        foreach (string key in keys)
        {
            Providers.Remove(key);
            foreach (Command startup in Engine.GetCommands(PluginHooks.Startup).Where(c => c.PluginKey == key && c.Environment is not null).ToList())
            {
                _ = RunCommandAsync(startup, new StartupHookGlobals { Environment = startup.Environment! });
            }

            string? problem = DescribeProblem(key);
            IActivityService? activity = ActivityForAlerts ?? _main?.Activity;
            string name = Engine.PackageNames.GetValueOrDefault(key, key);
            if (problem is null)
            {
                LogFiles.Write(key, "INF", "Reloaded after a file change.");
                continue;
            }

            LogFiles.Write(key, "ERR", $"Reload failed: {problem}");
            activity?.RaiseAlert(new ActivityAlert
            {
                Severity = ActivityAlertSeverity.Warning,
                Title = $"{name} didn't reload",
                Detail = problem,
                DedupeKey = $"plugin:{key}:reload",
            });
        }

        PluginsReloaded?.Invoke(keys);
    }

    internal string? DescribeProblem(string key)
    {
        if (Engine.PackageApiInfo.GetValueOrDefault(key)?.BlockedReason is { } blocked)
        {
            return blocked;
        }

        if (Engine.NativeLoadResults.GetValueOrDefault(key)?.LoadError is { } loadError)
        {
            return loadError;
        }

        var commands = Engine.AllCommands.Where(c => c.PluginKey == key).ToList();
        Command? broken = commands.FirstOrDefault(c => c.IsBroken);
        return broken is null ? null : $"\"{broken.Name}\": {broken.CompileError}";
    }

    public event Action? CommandsChanged;

    internal void InitializeForTests(IPluginEnvironment environment)
    {
        _environment = environment;
        DiscoverAndApplyOverrides();
    }

    private void DiscoverAndApplyOverrides()
    {
        if (_environment is null)
        {
            return;
        }

        try
        {
            Engine.Discover(PluginsRoot(), _environment);
            RejectNativePluginsWithTwoSettingsDefinitions();
            ApplyPersistedOverrides();
            PublishPluginSourcesAndFields();
            CommandsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Plugin discovery failed: {ex.Message}");
        }
    }

    public PluginProviderRegistry Providers { get; internal set; } = PluginProviderRegistry.Shared;

    private bool IsLive(string pluginKey)
    {
        if (Engine.PackageApiInfo.GetValueOrDefault(pluginKey)?.BlockedReason is not null)
        {
            return false;
        }

        var commands = Engine.AllCommands.Where(c => c.PluginKey == pluginKey).ToList();
        return commands.Count == 0 || commands.Any(c => c.Enabled);
    }

    private void PublishPluginSourcesAndFields()
    {
        Providers.LogFiles = LogFiles;
        var live = Engine.PackageNames.Keys.Where(IsLive).ToList();
        Providers.RetainOnly(live);
        Paperbunkr.Data.SmartLists.PluginFieldTypeRegistry.Replace(
            live.Where(Engine.FieldSchemas.ContainsKey)
                .SelectMany(key => Engine.FieldSchemas[key].Fields.Select(f => new Paperbunkr.Data.SmartLists.PluginSmartField(
                    f.StorageName, $"{f.Label} ({Engine.PackageNames.GetValueOrDefault(key, key)})", f.Type))));
    }

    private void RejectNativePluginsWithTwoSettingsDefinitions()
    {
        foreach ((string key, NativePluginLoadResult result) in Engine.NativeLoadResults.ToList())
        {
            if (result.Module is INativePluginSettingsUi && Engine.SettingsSchemas.ContainsKey(key))
            {
                Engine.RejectPackage(key, "the plugin declares a <Settings> schema and also implements its own settings UI - a plugin can have only one settings definition");
            }
        }
    }

    public void Shutdown()
    {
        _watcher?.Dispose();
        _watcher = null;
        DetachDomainEvents();
        InvokeAndReport(PluginHooks.Shutdown, env => new ShutdownHookGlobals { Environment = env });
    }

    public IEnumerable<Command> GetLibraryCommands() => Engine.GetCommands(PluginHooks.Library);

    public Task<PluginInvocationResult> RunLibraryCommandAsync(Command command, IReadOnlyList<Issue> books) =>
        RunCommandAsync(command, new BooksHookGlobals { Environment = _environment!, Books = books });

    public async Task<PluginInvocationResult> RunCommandAsync<TGlobals>(Command command, TGlobals globals)
        where TGlobals : PluginGlobals
    {
        try
        {
            object? value = await command.InvokeAsync(globals).ConfigureAwait(false);
            return new PluginInvocationResult(command, true, value, null);
        }
        catch (Exception ex)
        {
            LogFiles.Write(command.PluginKey, "ERR", $"\"{command.Name}\" ({command.Hook}) failed: {ex.Message}", ex);
            return new PluginInvocationResult(command, false, null, ex);
        }
    }

    public Task<IReadOnlyList<PluginInvocationResult>> RunBookOpenedHookAsync(Issue book) =>
        InvokeAndReportAsync(PluginHooks.BookOpened, env => new BookOpenedHookGlobals { Environment = env, Book = book });

    public Task<IReadOnlyList<PluginInvocationResult>> RunReaderResizedHookAsync(int width, int height) =>
        InvokeAndReportAsync(PluginHooks.ReaderResized, env => new ReaderResizedHookGlobals { Environment = env, Width = width, Height = height });

    public IEnumerable<Command> GetEditorCommands() => Engine.GetCommands(PluginHooks.Editor);

    public Task<PluginInvocationResult> RunEditorCommandAsync(Command command, IReadOnlyList<Issue> books) =>
        RunCommandAsync(command, new BooksHookGlobals { Environment = _environment!, Books = books });

    public IEnumerable<Command> GetNovelBooksCommands() => Engine.GetCommands(PluginHooks.Books);

    public Task<PluginInvocationResult> RunNovelBooksCommandAsync(Command command, IReadOnlyList<Book> books) =>
        RunCommandAsync(command, new NovelBooksHookGlobals { Environment = _environment!, Books = books });

    public IEnumerable<Command> GetNewBooksCommands() => Engine.GetCommands(PluginHooks.NewBooks);

    public async Task<Issue?> RunNewBooksCommandAsync(Command command)
    {
        var result = await RunCommandAsync(command, new NewBooksHookGlobals { Environment = _environment! }).ConfigureAwait(false);
        if (!result.Success)
        {
            DiagnosticsService.LogMilestone($"Plugin command '{command.Name}' (NewBooks) failed: {result.Error?.Message}");
            _main?.ShowToastForPlugin("Plugin error", $"\"{command.Name}\" failed: {result.Error?.Message}");
            return null;
        }

        return result.ReturnValue as Issue;
    }

    public async Task<ParsedComicPath?> RunParseComicPathHookAsync(string path)
    {
        foreach (var command in Engine.GetCommands(PluginHooks.ParseComicPath))
        {
            if (command.Environment is null)
            {
                continue;
            }

            var result = await RunCommandAsync(command, new ParseComicPathHookGlobals { Environment = command.Environment, Path = path }).ConfigureAwait(false);
            if (!result.Success)
            {
                DiagnosticsService.LogMilestone($"Plugin command '{command.Name}' (ParseComicPath) failed: {result.Error?.Message}");
                continue;
            }

            if (result.ReturnValue is ParsedComicPath parsed)
            {
                return parsed;
            }
        }

        return null;
    }

    public IEnumerable<Command> GetNetSearchCommands() => Engine.GetCommands(PluginHooks.NetSearch);

    public Task<PluginInvocationResult> RunNetSearchCommandAsync(Command command, string query) =>
        RunCommandAsync(command, new NetSearchHookGlobals { Environment = _environment!, Query = query });

    public IEnumerable<Command> GetComicInfoCommands() =>
        Engine.GetCommands(PluginHooks.ComicInfoHtml).Concat(Engine.GetCommands(PluginHooks.ComicInfoUI));

    public Task<PluginInvocationResult> RunComicInfoCommandAsync(Command command, Issue book) =>
        RunCommandAsync(command, new ComicInfoHookGlobals { Environment = _environment!, Book = book });

    public void ShowToast(string title, string message) => _main?.ShowToastForPlugin(title, message);

    public void RaisePendingRestartAlert(string title, string detail, string dedupeKey)
    {
        _main?.Activity.RaiseAlert(new ActivityAlert
        {
            Severity = ActivityAlertSeverity.Info,
            Title = title,
            Detail = detail,
            ActionLabel = "Restart now",
            ActionLink = new ActivityLink(ActivityLinkKind.RestartApp),
            DedupeKey = dedupeKey,
        });
    }

    public async Task OpenPluginSettingsAsync(string pluginKey)
    {
        if (_environment is not INativePluginUiEnvironment uiEnvironment)
        {
            return;
        }

        if (Engine.SettingsSchemas.TryGetValue(pluginKey, out PluginSettingsSchema? schema))
        {
            string pluginName = Engine.PackageNames.GetValueOrDefault(pluginKey, pluginKey);
            var schemaView = new PluginSettingsSchemaView { DataContext = new PluginSettingsSchemaViewModel(pluginKey, pluginName, schema, Settings, new Paperbunkr.App.Services.FilePickerService()) };
            try
            {
                await uiEnvironment.ShowModalAsync<object?>(_ => schemaView).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }

            return;
        }

        if (!Engine.NativeLoadResults.TryGetValue(pluginKey, out var loadResult) || loadResult.Module is not INativePluginSettingsUi settingsUi)
        {
            return;
        }

        Control? view = settingsUi.CreateSettingsView(uiEnvironment);
        if (view is null)
        {
            return;
        }

        try
        {
            await uiEnvironment.ShowModalAsync<object?>(_ => view).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public Control? GetSeriesDetailExtension(Series series)
    {
        if (_environment is not INativePluginUiEnvironment uiEnvironment)
        {
            return null;
        }

        foreach (var loadResult in Engine.NativeLoadResults.Values)
        {
            if (loadResult.Module is INativeSeriesDetailUi detailUi)
            {
                Control? view = detailUi.CreateSeriesDetailView(uiEnvironment, series);
                if (view is not null)
                {
                    return view;
                }
            }
        }

        return null;
    }


    public bool HasIssueDetailExtensions => LiveModules<INativeIssueDetailUi>().Any();

    public IReadOnlyList<PluginView> GetIssueDetailExtensions(Issue issue) =>
        BuildViews<INativeIssueDetailUi>((ui, env) => ui.CreateIssueDetailView(env, issue));

    public IReadOnlyList<PluginView> GetInsightsWidgets() =>
        BuildViews<INativeInsightsWidget>((ui, env) => ui.CreateInsightsView(env));

    private IEnumerable<(string Key, T Module)> LiveModules<T>() where T : class =>
        Engine.NativeLoadResults
            .Where(r => r.Value.Module is T && IsLive(r.Key))
            .Select(r => (r.Key, (T)(object)r.Value.Module!));

    private IReadOnlyList<PluginView> BuildViews<T>(Func<T, INativePluginUiEnvironment, Control?> create) where T : class
    {
        if (_environment is not INativePluginUiEnvironment uiEnvironment)
        {
            return Array.Empty<PluginView>();
        }

        var views = new List<PluginView>();
        foreach ((string key, T module) in LiveModules<T>().OrderBy(m => Engine.PackageNames.GetValueOrDefault(m.Key, m.Key)))
        {
            try
            {
                if (create(module, uiEnvironment) is { } view)
                {
                    views.Add(new PluginView(Engine.PackageNames.GetValueOrDefault(key, key), view));
                }
            }
            catch (Exception ex)
            {
                LogFiles.Write(key, "ERR", $"Creating its {typeof(T).Name} view failed: {ex.Message}", ex);
            }
        }

        return views;
    }

    public void SetPackageEnabled(string pluginKey, bool enabled)
    {
        foreach (Command command in Engine.AllCommands.Where(c => c.PluginKey == pluginKey))
        {
            SetCommandEnabled(command, enabled);
        }

        PublishPluginSourcesAndFields();
        CommandsChanged?.Invoke();
    }

    public void SetCommandEnabled(Command command, bool enabled)
    {
        command.Enabled = enabled;

        using var context = ContextFactory();
        var row = context.PluginCommandStates.FirstOrDefault(s => s.PluginKey == command.PluginKey && s.CommandKey == command.Key);
        if (row is null)
        {
            context.PluginCommandStates.Add(new PluginCommandState
            {
                PluginKey = command.PluginKey,
                CommandKey = command.Key,
                Enabled = enabled,
            });
        }
        else
        {
            row.Enabled = enabled;
        }

        context.SaveChanges();
        CommandsChanged?.Invoke();
    }

    private void ApplyPersistedOverrides()
    {
        using var context = ContextFactory();
        var overrides = context.PluginCommandStates.ToList();
        foreach (var cmd in Engine.AllCommands)
        {
            var match = overrides.FirstOrDefault(o => o.PluginKey == cmd.PluginKey && o.CommandKey == cmd.Key);
            if (match is not null)
            {
                cmd.Enabled = match.Enabled;
            }
        }
    }

    private void InvokeAndReport<TGlobals>(string hook, Func<IPluginEnvironment, TGlobals> globalsFactory)
        where TGlobals : PluginGlobals
    {
        InvokeAndReportAsync(hook, globalsFactory).GetAwaiter().GetResult();
    }

    private async Task<IReadOnlyList<PluginInvocationResult>> InvokeAndReportAsync<TGlobals>(string hook, Func<IPluginEnvironment, TGlobals> globalsFactory)
        where TGlobals : PluginGlobals
    {
        try
        {
            var results = await Engine.InvokeAsync(hook, globalsFactory).ConfigureAwait(false);
            foreach (var failure in results.Where(r => !r.Success))
            {
                DiagnosticsService.LogMilestone($"Plugin command '{failure.Command.Name}' ({hook}) failed: {failure.Error?.Message}");
                LogFiles.Write(failure.Command.PluginKey, "ERR", $"\"{failure.Command.Name}\" ({hook}) failed: {failure.Error?.Message}", failure.Error);
                _main?.ShowToastForPlugin("Plugin error", $"\"{failure.Command.Name}\" failed: {failure.Error?.Message}");
            }

            return results;
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"Plugin hook '{hook}' invocation failed: {ex.Message}");
            return Array.Empty<PluginInvocationResult>();
        }
    }

    private PluginSettingsAccess? _settings;

    public PluginSettingsAccess Settings => _settings ??= new PluginSettingsAccess(
        () => ContextFactory(),
        key => Engine.SettingsSchemas.GetValueOrDefault(key),
        DpapiSecretProtector.Instance);

    private DomainHookDispatcher? _domainHooks;
    private IReadingEventRecorder? _subscribedRecorder;
    private LibraryEvents? _subscribedEvents;

    internal PluginLogFiles LogFiles { get; set; } = PluginLogFiles.Default;

    internal Func<PaperbunkrDbContext> ContextFactory { get; set; } = PaperbunkrDb.CreateContext;

    internal IActivityService? ActivityForAlerts { get; set; }

    public DomainHookDispatcher DomainHooks => _domainHooks ??= new DomainHookDispatcher(Engine, ReportDomainHookProblem);

    internal void AttachDomainEvents(IReadingEventRecorder? recorder, LibraryEvents events, DomainHookDispatcher? dispatcher = null)
    {
        DetachDomainEvents();
        if (dispatcher is not null)
        {
            _domainHooks = dispatcher;
        }

        _subscribedRecorder = recorder;
        _subscribedEvents = events;

        if (recorder is not null)
        {
            recorder.ReadingFinished += OnReadingFinished;
        }

        events.LibraryScanCompleted += OnLibraryScanCompleted;
        events.MissingFileConfirmed += OnMissingFileConfirmed;
        events.ReadingListChanged += OnReadingListChanged;
        events.CollectionCompleted += OnCollectionCompleted;
        events.ManagerBypassed += OnManagerBypassed;
        events.SeriesStatusChanged += OnSeriesStatusChanged;
        events.ScheduledTaskRan += OnScheduledTaskRan;
    }

    internal void DetachDomainEvents()
    {
        if (_subscribedRecorder is not null)
        {
            _subscribedRecorder.ReadingFinished -= OnReadingFinished;
            _subscribedRecorder = null;
        }

        if (_subscribedEvents is not null)
        {
            _subscribedEvents.LibraryScanCompleted -= OnLibraryScanCompleted;
            _subscribedEvents.MissingFileConfirmed -= OnMissingFileConfirmed;
            _subscribedEvents.ReadingListChanged -= OnReadingListChanged;
            _subscribedEvents.CollectionCompleted -= OnCollectionCompleted;
            _subscribedEvents.ManagerBypassed -= OnManagerBypassed;
            _subscribedEvents.SeriesStatusChanged -= OnSeriesStatusChanged;
            _subscribedEvents.ScheduledTaskRan -= OnScheduledTaskRan;
            _subscribedEvents = null;
        }
    }

    private static void OnManagerBypassed(string message) => DiagnosticsService.LogMilestone(message);

    private bool HasCommands(string hook) => Engine.GetCommands(hook).Any();

    private void OnReadingFinished(ReadingEvent finished)
    {
        if (!HasCommands(PluginHooks.BookRead))
        {
            return;
        }

        Issue? issue = null;
        Book? book = null;
        try
        {
            using var context = ContextFactory();
            if (finished.ItemType == ReadingItemType.Comic)
            {
                issue = context.Issues.Find(finished.ItemId);
            }
            else
            {
                book = context.Books.Find(finished.ItemId);
            }
        }
        catch (Exception ex)
        {
            DiagnosticsService.LogMilestone($"BookRead: couldn't load the finished item: {ex.Message}");
        }

        DomainHooks.Dispatch(PluginHooks.BookRead, env => new BookReadHookGlobals
        {
            Environment = env,
            ItemType = finished.ItemType,
            ItemId = finished.ItemId,
            SeriesId = finished.SeriesId,
            PagesRead = finished.PagesRead,
            FinishedUtc = finished.TimestampUtc,
            Issue = issue,
            Book = book,
        });
    }

    private void OnLibraryScanCompleted(LibraryScanCompletedEvent scan)
    {
        if (!HasCommands(PluginHooks.LibraryScanCompleted))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.LibraryScanCompleted, env => new LibraryScanCompletedHookGlobals
        {
            Environment = env,
            FolderPaths = scan.FolderPaths,
            AddedCount = scan.AddedCount,
            UpdatedCount = scan.UpdatedCount,
            SeriesTouched = scan.SeriesTouched,
            Duration = scan.Duration,
            AddedItemIds = scan.AddedItemIds,
            UpdatedItemIds = scan.UpdatedItemIds,
        });
    }

    private void OnMissingFileConfirmed(MissingFileConfirmedEvent missing)
    {
        if (!HasCommands(PluginHooks.MissingFileDetected))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.MissingFileDetected, env => new MissingFileDetectedHookGlobals
        {
            Environment = env,
            ItemType = missing.ItemType,
            ItemId = missing.ItemId,
            FilePath = missing.FilePath,
            Title = missing.Title,
        });
    }

    private void OnCollectionCompleted(CollectionCompletedEvent completed)
    {
        if (!HasCommands(PluginHooks.ContinuityCompleted))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.ContinuityCompleted, env => new ContinuityCompletedHookGlobals
        {
            Environment = env,
            Kind = completed.Kind,
            Id = completed.Id,
            Name = completed.Name,
            IssueCount = completed.IssueCount,
            CompletedAtUtc = completed.CompletedAtUtc,
        });
    }

    private void OnSeriesStatusChanged(SeriesStatusChangedEvent change)
    {
        if (!HasCommands(PluginHooks.SeriesStatusChanged))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.SeriesStatusChanged, env => new SeriesStatusChangedHookGlobals
        {
            Environment = env,
            SeriesId = change.SeriesId,
            SeriesName = change.SeriesName,
            OldStatus = change.OldStatus.ToString(),
            NewStatus = change.NewStatus.ToString(),
        });
    }

    private void OnScheduledTaskRan(ScheduledTaskRanEvent run)
    {
        if (!HasCommands(PluginHooks.ScheduledTaskRan))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.ScheduledTaskRan, env => new ScheduledTaskRanHookGlobals
        {
            Environment = env,
            TaskId = run.TaskId,
            TaskName = run.TaskName,
            StartedUtc = run.StartedUtc,
            Duration = run.Duration,
            Outcome = run.Outcome.ToString(),
            Message = run.Message,
        });
    }

    private void OnReadingListChanged(ReadingListChangedEvent change)
    {
        if (!HasCommands(PluginHooks.ReadingListChanged))
        {
            return;
        }

        DomainHooks.Dispatch(PluginHooks.ReadingListChanged, env => new ReadingListChangedHookGlobals
        {
            Environment = env,
            ListId = change.ListId,
            ListName = change.ListName,
            Kind = change.Kind,
            AddedIssueIds = change.AddedIssueIds,
            RemovedIssueIds = change.RemovedIssueIds,
        });
    }

    private void ReportDomainHookProblem(DomainHookProblem problem)
    {
        DiagnosticsService.LogMilestone($"Plugin domain hook: {problem.Message}");

        LogFiles.Write(problem.Command.PluginKey, problem.Kind == DomainHookProblemKind.Failed ? "ERR" : "WRN", problem.Message);

        IActivityService? activity = ActivityForAlerts ?? _main?.Activity;
        if (activity is null)
        {
            return;
        }

        string pluginName = Engine.PackageNames.GetValueOrDefault(problem.Command.PluginKey, problem.Command.PluginKey);
        (string title, ActivityAlertSeverity severity) = problem.Kind switch
        {
            DomainHookProblemKind.Failed => ($"{pluginName} failed", ActivityAlertSeverity.Error),
            DomainHookProblemKind.TimedOut => ($"{pluginName} isn't responding", ActivityAlertSeverity.Warning),
            _ => ($"{pluginName} can't keep up", ActivityAlertSeverity.Warning),
        };

        activity.RaiseAlert(new ActivityAlert
        {
            Severity = severity,
            Title = title,
            Detail = problem.Message,
            DedupeKey = $"plugin:{problem.Command.PluginKey}:hook:{problem.Command.Key}:{problem.Kind}",
        });
    }
}
