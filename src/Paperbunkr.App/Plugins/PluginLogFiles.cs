using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using Paperbunkr.App.Services;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.Plugins;

public sealed class PluginLogFiles
{
    public const long MaxBytes = 1024 * 1024;

    private readonly Func<string> _directory;
    private readonly ConcurrentDictionary<string, object> _locks = new();

    public PluginLogFiles(Func<string> directory)
    {
        _directory = directory;
    }

    public static PluginLogFiles Default { get; } = new(() => Path.Combine(DiagnosticsService.LogDirectory, "plugins"));

    public string Directory => _directory();

    public string PathFor(string pluginKey) => Path.Combine(Directory, Sanitize(pluginKey) + ".log");

    public void Write(string pluginKey, string level, string message, Exception? exception = null)
    {
        try
        {
            string path = PathFor(pluginKey);
            object gate = _locks.GetOrAdd(path, _ => new object());
            lock (gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                RollIfFull(path);
                File.AppendAllText(path, Format(level, message, exception), Encoding.UTF8);
            }
        }
        catch (Exception)
        {
        }
    }

    public string[] ReadTail(string pluginKey, int maxLines)
    {
        try
        {
            string path = PathFor(pluginKey);
            if (!File.Exists(path))
            {
                return Array.Empty<string>();
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var lines = new System.Collections.Generic.Queue<string>(maxLines);
            while (reader.ReadLine() is { } line)
            {
                if (lines.Count == maxLines)
                {
                    lines.Dequeue();
                }

                lines.Enqueue(line);
            }

            return lines.ToArray();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    public void Clear(string pluginKey)
    {
        try
        {
            string path = PathFor(pluginKey);
            object gate = _locks.GetOrAdd(path, _ => new object());
            lock (gate)
            {
                if (File.Exists(path))
                {
                    File.WriteAllText(path, string.Empty);
                }
            }
        }
        catch (Exception)
        {
        }
    }

    private static void RollIfFull(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length < MaxBytes)
        {
            return;
        }

        string rolled = Path.ChangeExtension(path, ".1.log");
        if (File.Exists(rolled))
        {
            File.Delete(rolled);
        }

        File.Move(path, rolled);
    }

    internal static string Format(string level, string message, Exception? exception)
    {
        var text = new StringBuilder();
        text.Append(DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")).Append(" [").Append(level).Append("] ");
        text.Append(Indent(message)).AppendLine();
        if (exception is not null)
        {
            text.Append("    ").Append(Indent(exception.ToString())).AppendLine();
        }

        return text.ToString();
    }

    private static string Indent(string text) => text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + "    ");

    internal static string Sanitize(string pluginKey)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(pluginKey.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        cleaned = cleaned.Trim().Trim('.');
        if (cleaned.Length == 0)
        {
            cleaned = "_";
        }

        return cleaned.Length > 100 ? cleaned[..100] : cleaned;
    }
}

public sealed class PluginLogger : IPluginLogger
{
    private readonly PluginLogFiles _files;
    private readonly string _pluginKey;

    public PluginLogger(PluginLogFiles files, string pluginKey)
    {
        _files = files;
        _pluginKey = pluginKey;
    }

    public void Debug(string message) => _files.Write(_pluginKey, "DBG", message);

    public void Info(string message) => _files.Write(_pluginKey, "INF", message);

    public void Warn(string message) => _files.Write(_pluginKey, "WRN", message);

    public void Error(string message, Exception? exception = null) => _files.Write(_pluginKey, "ERR", message, exception);
}
