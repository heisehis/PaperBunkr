using System;
using System.Net.Http;

namespace Paperbunkr.Data.Tracking;

public static class TrackerHttpClients
{
    public static readonly HttpClient MyAnimeList = new() { Timeout = TimeSpan.FromSeconds(15) };
    public static readonly HttpClient Shikimori = new() { Timeout = TimeSpan.FromSeconds(15) };
    public static readonly HttpClient Bangumi = new() { Timeout = TimeSpan.FromSeconds(15) };
    public static readonly HttpClient MangaUpdates = new() { Timeout = TimeSpan.FromSeconds(15) };
    public static readonly HttpClient Kitsu = new() { Timeout = TimeSpan.FromSeconds(15) };
    public static readonly HttpClient MangaDex = new() { Timeout = TimeSpan.FromSeconds(15) };
}
