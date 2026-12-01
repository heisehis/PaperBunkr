using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Paperbunkr.Data;

public static class DataChangeStamp
{
    private static long s_current;

    [ThreadStatic]
    private static int t_suppressed;

    public static long Current => Interlocked.Read(ref s_current);

    public static void Touch() => Interlocked.Increment(ref s_current);

    public static IDisposable Suppress() => new SuppressScope();

    internal static readonly IInterceptor[] Interceptors = { new CommandInterceptor(), new TransactionInterceptor() };

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DbConnection, System.Runtime.CompilerServices.StrongBox<bool>> s_wroteSinceCommit = new();

    private static void Bump()
    {
        if (t_suppressed == 0)
        {
            Interlocked.Increment(ref s_current);
        }
    }

    internal static bool IsWrite(string? commandText)
    {
        if (string.IsNullOrEmpty(commandText))
        {
            return false;
        }

        var text = commandText.AsSpan().TrimStart();
        return !text.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("PRAGMA", StringComparison.OrdinalIgnoreCase)
            && !IsJobLogOnly(text);
    }

    private static bool IsJobLogOnly(ReadOnlySpan<char> text)
    {
        const string throttle = "UPDATE \"TrackingLinks\" SET \"LastSyncedAt\" = @p0";
        bool isThrottle = text.StartsWith(throttle, StringComparison.Ordinal)
            && text.Slice(throttle.Length).TrimStart().StartsWith("WHERE ", StringComparison.Ordinal);
        if (!isThrottle
            && !text.StartsWith("INSERT INTO \"ActivityRuns\" (", StringComparison.Ordinal)
            && !text.StartsWith("INSERT INTO \"SeriesActivityEvents\" (", StringComparison.Ordinal))
        {
            return false;
        }

        int end = text.IndexOf(';');
        return end < 0 || text.Slice(end + 1).Trim().IsEmpty;
    }

    private sealed class SuppressScope : IDisposable
    {
        private bool _disposed;

        public SuppressScope() => t_suppressed++;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                t_suppressed--;
            }
        }
    }

    private sealed class CommandInterceptor : DbCommandInterceptor
    {
        private static void Note(DbCommand command)
        {
            if (IsWrite(command.CommandText))
            {
                Bump();
                if (command.Connection is { } connection)
                {
                    s_wroteSinceCommit.GetOrCreateValue(connection).Value = true;
                }
            }
        }

        public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
        {
            Note(command);
            return result;
        }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            Note(command);
            return new ValueTask<int>(result);
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            Note(command);
            return result;
        }

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Note(command);
            return new ValueTask<DbDataReader>(result);
        }

        public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
        {
            Note(command);
            return result;
        }

        public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
        {
            Note(command);
            return new ValueTask<object?>(result);
        }
    }

    private sealed class TransactionInterceptor : DbTransactionInterceptor
    {
        public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) => Committed(eventData);

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            Committed(eventData);
            return Task.CompletedTask;
        }

        private static void Committed(TransactionEndEventData eventData)
        {
            if (eventData.Context is not { } context)
            {
                Bump();
                return;
            }

            if (s_wroteSinceCommit.TryGetValue(context.Database.GetDbConnection(), out var wrote) && wrote.Value)
            {
                wrote.Value = false;
                Bump();
            }
        }
    }
}
