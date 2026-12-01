using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Paperbunkr.App.Services.Reader;

public sealed record ReaderBackgroundTexture(string Id, string DisplayName, Uri AssetUri);

public static class ReaderBackgroundTextures
{
    private static ReaderBackgroundTexture Entry(string id, string name, string file) =>
        new(id, name, new Uri("avares://Paperbunkr.App/Assets/Textures/" + file));

    public static readonly IReadOnlyList<ReaderBackgroundTexture> All =
    [
        Entry("neutral-dark",    "Neutral dark",    "neutral-dark.png"),
        Entry("carbon",          "Carbon",          "carbon.png"),
        Entry("linen",           "Linen",           "linen.png"),
        Entry("brick-wall",      "Brick wall",      "BrickWall.jpg"),
        Entry("brushed-metal",   "Brushed metal",   "BrushedMetal.jpg"),
        Entry("brushed-metal-2", "Brushed metal 2", "BrushedMetal2.jpg"),
        Entry("ceramic",         "Ceramic",         "Ceramic.jpg"),
        Entry("ceramic-2",       "Ceramic 2",       "Ceramic2.jpg"),
        Entry("chalkboard",      "Chalkboard",      "ChalkBoard.jpg"),
        Entry("circles",         "Circles",         "Circles.jpg"),
        Entry("glass",           "Glass",           "Glass.jpg"),
        Entry("grass",           "Grass",           "Grass.jpg"),
        Entry("light-wood",      "Light wood",      "LightWood.jpg"),
        Entry("orange-metal",    "Orange metal",    "OrangeMetal.jpg"),
        Entry("plank-wood",      "Plank wood",      "PlankWood.jpg"),
        Entry("sketch",          "Sketch",          "Sketch.jpg"),
    ];

    public static ReaderBackgroundTexture Resolve(string? id) =>
        All.FirstOrDefault(t => t.Id == id) ?? All[0];

    private static readonly ConcurrentDictionary<string, Bitmap> BitmapCache = new();

    public static Bitmap LoadBitmap(string? id)
    {
        var texture = Resolve(id);
        return BitmapCache.GetOrAdd(texture.Id, _ =>
        {
            using var stream = AssetLoader.Open(texture.AssetUri);
            return new Bitmap(stream);
        });
    }
}
