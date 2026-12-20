#:project ../../../../src/Paperbunkr.Data/Paperbunkr.Data.csproj
#:property PublishAot=false

using System.Buffers.Binary;
using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Collections;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: dotnet run seed.cs -- <run folder>");
    return 2;
}

string root = Path.GetFullPath(args[0]);
string realRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Paperbunkr");
if (root.StartsWith(realRoot, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Refusing to seed inside the real Paperbunkr data folder.");
    return 1;
}

string dbPath = Path.Combine(root, "data", "paperbunkr.db");
string comics = Path.Combine(root, "comics");
if (File.Exists(dbPath))
{
    Console.Error.WriteLine($"Already seeded: {dbPath}");
    return 1;
}

Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
Directory.CreateDirectory(comics);

var options = new DbContextOptionsBuilder<PaperbunkrDbContext>().UseSqlite($"Data Source={dbPath};Pooling=False").Options;
using var db = new PaperbunkrDbContext(options);
db.Database.Migrate();

(string Name, byte R, byte G, byte B)[] seriesSpecs =
[
    ("Verify Alpha", 176, 74, 52),
    ("Verify Beta", 52, 104, 160),
    ("Verify Gamma", 70, 130, 90),
];

var allSeries = new List<Series>();
foreach (var spec in seriesSpecs)
{
    var series = new Series { Name = spec.Name, ContentType = ContentType.Comic };
    db.Series.Add(series);
    allSeries.Add(series);
    for (int number = 1; number <= 4; number++)
    {
        string file = Path.Combine(comics, $"{spec.Name} {number:000}.cbz");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            for (int page = 1; page <= 3; page++)
            {
                using var stream = zip.CreateEntry($"{page:000}.png").Open();
                stream.Write(Png(400, 600, (byte)(spec.R + page * 20), spec.G, spec.B, page));
            }
        }

        db.Issues.Add(new Issue { Series = series, Number = number.ToString(), Year = 2000 + number, FilePath = file });
    }
}

db.SaveChanges();

var collection = CollectionService.Create(db, "Verify shelf");
CollectionService.AddItems(db, collection.Id, seriesIds: [allSeries[0].Id, allSeries[1].Id]);

var list = new ReadingList { Name = "Verify reading order" };
db.ReadingLists.Add(list);
db.SaveChanges();
ReadingListManager.AddIssues(db, list.Id, db.Issues.OrderBy(i => i.Id).Take(5).Select(i => i.Id).ToList());

var settings = db.GetOrCreateAppSettings();
settings.WelcomeScreenShown = true;
db.SaveChanges();

Console.WriteLine($"Seeded {db.Series.Count()} series, {db.Issues.Count()} issues at {dbPath}");
return 0;

static byte[] Png(int width, int height, byte r, byte g, byte b, int bars)
{
    var raw = new byte[height * (1 + width * 3)];
    for (int y = 0; y < height; y++)
    {
        int row = y * (1 + width * 3);
        for (int x = 0; x < width; x++)
        {
            bool bar = y > 40 && y < 100 && x > 40 && x < 40 + bars * 60 && (x - 40) % 60 < 40;
            int p = row + 1 + x * 3;
            raw[p] = bar ? (byte)255 : r;
            raw[p + 1] = bar ? (byte)255 : g;
            raw[p + 2] = bar ? (byte)255 : b;
        }
    }

    var compressed = new MemoryStream();
    using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
    {
        zlib.Write(raw);
    }

    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, width);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
    header[8] = 8;
    header[9] = 2;

    var png = new MemoryStream();
    png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
    Chunk(png, "IHDR", header);
    Chunk(png, "IDAT", compressed.ToArray());
    Chunk(png, "IEND", []);
    return png.ToArray();
}

static void Chunk(Stream target, string type, byte[] data)
{
    var number = new byte[4];
    BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
    target.Write(number);
    byte[] body = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
    target.Write(body);
    uint crc = 0xFFFFFFFF;
    foreach (byte value in body)
    {
        crc ^= value;
        for (int bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        }
    }

    BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
    target.Write(number);
}
