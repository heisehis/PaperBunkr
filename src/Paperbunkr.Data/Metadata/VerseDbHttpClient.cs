using System;
using System.Net.Http;

namespace Paperbunkr.Data.Metadata;

public static class VerseDbHttpClient
{
    public static HttpClient Shared { get; } = Create();

    private static HttpClient Create() => new() { Timeout = TimeSpan.FromSeconds(20) };
}
