using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Paperbunkr.App.ViewModels;

public sealed partial class NativePluginModalHostViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private Control? _hostedContent;

    [ObservableProperty]
    private Control? _headerContent;

    private bool _batchActive;
    private PendingModal? _current;
    private readonly Queue<PendingModal> _queue = new();

    internal IDisposable BeginBatch(Control header)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            throw new InvalidOperationException($"{nameof(BeginBatch)} must be called from the UI thread.");
        }

        _batchActive = true;
        HeaderContent = header;
        return new BatchScope(this);
    }

    private void EndBatch()
    {
        _batchActive = false;
        HeaderContent = null;
        if (_current is null)
        {
            IsOpen = false;
        }
    }

    private sealed class BatchScope : IDisposable
    {
        private readonly NativePluginModalHostViewModel _owner;
        private bool _disposed;

        public BatchScope(NativePluginModalHostViewModel owner) => _owner = owner;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (Dispatcher.UIThread.CheckAccess())
            {
                _owner.EndBatch();
            }
            else
            {
                Dispatcher.UIThread.Post(_owner.EndBatch);
            }
        }
    }

    internal Task<TResult> ShowAsync<TResult>(Func<Action<TResult>, Control> contentFactory)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            var onUiThread = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            Dispatcher.UIThread.Post(() => ShowOnUiThread(contentFactory, onUiThread));
            return onUiThread.Task;
        }

        var completion = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        ShowOnUiThread(contentFactory, completion);
        return completion.Task;
    }

    private void ShowOnUiThread<TResult>(Func<Action<TResult>, Control> contentFactory, TaskCompletionSource<TResult> completion)
    {
        Control content = contentFactory(result => Complete(completion, result));
        var pending = new PendingModal(content, () => completion.TrySetCanceled());

        if (_current is not null)
        {
            _queue.Enqueue(pending);
        }
        else
        {
            Present(pending);
        }
    }

    private void Present(PendingModal pending)
    {
        _current = pending;
        HostedContent = pending.Content;
        IsOpen = true;
    }

    [RelayCommand]
    private void Dismiss()
    {
        _current?.OnDismiss();
        Advance();
    }

    private void Complete<TResult>(TaskCompletionSource<TResult> completion, TResult result)
    {
        completion.TrySetResult(result);
        Advance();
    }

    private void Advance()
    {
        if (!_batchActive)
        {
            IsOpen = false;
        }

        (_current?.Content.DataContext as IDisposable)?.Dispose();
        (_current?.Content as IDisposable)?.Dispose();
        HostedContent = null;
        _current = null;

        if (_queue.Count > 0)
        {
            Present(_queue.Dequeue());
        }
    }

    private sealed record PendingModal(Control Content, Action OnDismiss);
}
