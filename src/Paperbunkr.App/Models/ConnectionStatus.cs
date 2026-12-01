using System;

namespace Paperbunkr.App.Models;

public enum ConnectionGroup
{
    Metadata,
    Trackers,
    Downloads,
}

public enum ConnectionStatus
{
    NotSetUp,
    Connected,
    Syncing,

    Expired,

    Unreachable,

    Info,
}

public enum ConnectionFailure
{
    None,
    Auth,
    Unreachable,
}

public sealed record ConnectionCheck(bool Ok, ConnectionFailure Failure, DateTimeOffset CheckedUtc, string? Detail)
{
    public static ConnectionCheck Success(DateTimeOffset now, string? detail = null) => new(true, ConnectionFailure.None, now, detail);

    public static ConnectionCheck Failed(ConnectionFailure failure, DateTimeOffset now, string? detail) =>
        new(false, failure == ConnectionFailure.None ? ConnectionFailure.Unreachable : failure, now, detail);
}

public static class ConnectionStatusResolver
{
    public static ConnectionStatus Resolve(bool isConnected, ConnectionCheck? lastCheck, bool isSyncing)
    {
        if (!isConnected)
        {
            return ConnectionStatus.NotSetUp;
        }

        if (lastCheck is { Ok: false })
        {
            return lastCheck.Failure == ConnectionFailure.Auth ? ConnectionStatus.Expired : ConnectionStatus.Unreachable;
        }

        return isSyncing ? ConnectionStatus.Syncing : ConnectionStatus.Connected;
    }

    public static string DefaultText(ConnectionStatus status) => status switch
    {
        ConnectionStatus.Connected => "Connected",
        ConnectionStatus.Syncing => "Syncing",
        ConnectionStatus.Expired => "Needs sign-in",
        ConnectionStatus.Unreachable => "Unreachable",
        ConnectionStatus.Info => string.Empty,
        _ => "Not set up",
    };

    public static string AgeText(DateTimeOffset? checkedUtc, DateTimeOffset now)
    {
        if (checkedUtc is not { } at)
        {
            return "never";
        }

        var age = now - at;
        if (age < TimeSpan.FromMinutes(1))
        {
            return "just now";
        }

        if (age < TimeSpan.FromHours(1))
        {
            return $"{(int)age.TotalMinutes} min ago";
        }

        return age < TimeSpan.FromDays(1) ? $"{(int)age.TotalHours} h ago" : $"{(int)age.TotalDays} d ago";
    }
}
