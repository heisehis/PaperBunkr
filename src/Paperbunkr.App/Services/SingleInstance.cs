using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Paperbunkr.Data;

namespace Paperbunkr.App.Services;

public sealed class SingleInstance : IDisposable
{
    private const string Acknowledgement = "ok";

    private readonly string _name;
    private readonly CancellationTokenSource _cancel = new();
    private readonly object _lock = new();
    private readonly Queue<string[]> _pending = new();
    private Mutex? _mutex;
    private Action<string[]>? _handler;

    private SingleInstance(string name)
    {
        _name = name;
        _mutex = new Mutex(initiallyOwned: false, name, out bool createdNew);
        IsPrimary = createdNew;
        if (createdNew)
        {
            _ = Task.Run(() => ListenAsync(_cancel.Token));
        }
    }

    public static SingleInstance? Current { get; set; }

    public bool IsPrimary { get; }

    public static SingleInstance Create(string? name = null) => new(name ?? DefaultName());

    public static string DefaultName()
    {
        string identity = $"{Environment.UserDomainName}\\{Environment.UserName}|{PaperbunkrDbContext.GetDefaultDatabasePath()}".ToUpperInvariant();
        return "Paperbunkr_Instance_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..24];
    }

    public bool TryForward(string[] args, TimeSpan timeout)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
            client.Connect((int)timeout.TotalMilliseconds);
            if (OperatingSystem.IsWindows())
            {
                AllowSetForegroundWindow(-1);
            }

            using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            writer.WriteLine(JsonSerializer.Serialize(Absolute(args)));
            var reply = reader.ReadLineAsync();
            return reply.Wait(timeout) && reply.Result == Acknowledgement;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or AggregateException)
        {
            DiagnosticsService.LogMilestone($"Running instance did not answer: {ex.GetType().Name}");
            return false;
        }
    }

    public void SetHandler(Action<string[]>? handler)
    {
        List<string[]> waiting;
        lock (_lock)
        {
            _handler = handler;
            waiting = new List<string[]>();
            while (handler is not null && _pending.Count > 0)
            {
                waiting.Add(_pending.Dequeue());
            }
        }

        foreach (var args in waiting)
        {
            handler!(args);
        }
    }

    public void Dispose()
    {
        if (_mutex is null)
        {
            return;
        }

        _cancel.Cancel();
        _mutex.Dispose();
        _mutex = null;
    }

    private static string[] Absolute(string[] args)
    {
        var result = new string[args.Length];
        for (int i = 0; i < args.Length; i++)
        {
            result[i] = File.Exists(args[i]) ? Path.GetFullPath(args[i]) : args[i];
        }

        return result;
    }

    private async Task ListenAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    _name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                await server.WaitForConnectionAsync(cancel);
                using var reader = new StreamReader(server, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                await using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                limit.CancelAfter(TimeSpan.FromSeconds(5));
                string? line = await reader.ReadLineAsync(limit.Token);
                var args = line is null ? null : JsonSerializer.Deserialize<string[]>(line);
                if (args is not null)
                {
                    Deliver(args);
                    await writer.WriteLineAsync(Acknowledgement);
                    server.WaitForPipeDrain();
                }
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or JsonException or OperationCanceledException or UnauthorizedAccessException)
            {
                DiagnosticsService.LogMilestone($"Instance message dropped: {ex.GetType().Name}");
                await Task.Delay(100, CancellationToken.None);
            }
        }
    }

    private void Deliver(string[] args)
    {
        Action<string[]>? handler;
        lock (_lock)
        {
            handler = _handler;
            if (handler is null)
            {
                _pending.Enqueue(args);
            }
        }

        handler?.Invoke(args);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);
}
