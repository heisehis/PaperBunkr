using System.Diagnostics;
using Paperbunkr.Data.Gcd;

if (args.Length < 2 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("usage: Paperbunkr.GcdExtract <dump.db> <outDir> [--url <release asset url>] [--date yyyy-mm-dd]");
    return 1;
}

string dump = Path.GetFullPath(args[0]);
string outDir = Path.GetFullPath(args[1]);
string? url = Option("--url");
string? date = Option("--date");

if (!File.Exists(dump))
{
    Console.Error.WriteLine($"No dump at {dump}");
    return 2;
}

var clock = Stopwatch.StartNew();
var manifest = GcdExtractor.Build(dump, outDir, url, date, message => Console.WriteLine($"[{clock.Elapsed:mm\\:ss}] {message}"));
long extractBytes = new FileInfo(Path.Combine(outDir, GcdExtractor.ExtractFileName)).Length;

Console.WriteLine();
Console.WriteLine($"Dump date     {manifest.DumpDate}");
Console.WriteLine($"Extract       {extractBytes / 1024.0 / 1024.0:F1} MB");
Console.WriteLine($"Zip           {manifest.SizeBytes / 1024.0 / 1024.0:F1} MB  gcd-v2-{manifest.DumpDate}.zip");
Console.WriteLine($"SHA-256       {manifest.Sha256}");
Console.WriteLine($"Manifest url  {manifest.Url}");
Console.WriteLine($"Done in {clock.Elapsed:mm\\:ss}. Schema-2 publication uses gcd-v2-<date> and gcd-data-v2.json; preserve the schema-1 manifest.");
return 0;

string? Option(string name)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}
