extern alias Desktop;

using System.Runtime.Versioning;
using Paperbunkr.Mobile.Core.Archive;
using DesktopComparer = Desktop::cYo.Common.Text.ExtendedStringComparer;
using DesktopComparison = Desktop::cYo.Common.Text.ExtendedStringComparison;
using DesktopFileUtility = Desktop::cYo.Common.IO.FileUtility;
using DesktopCbzProvider = Desktop::cYo.Projects.ComicRack.Engine.IO.Provider.Readers.CbzComicProvider;
using DesktopImageInfo = Desktop::cYo.Projects.ComicRack.Engine.IO.Provider.ProviderImageInfo;

namespace Paperbunkr.Mobile.Core.Tests.Differential;

/// <summary>Page-list rules checked against the desktop assemblies (the CE port) on the same inputs. Windows host only.</summary>
[SupportedOSPlatform("windows")]
public class PageListDifferentialTests
{
    public static readonly string[] TrickyNames =
    {
        "1.jpg", "2.jpg", "10.jpg", "001.jpg", "01.jpg", "1.jpg", "0.jpg", "00.jpg", "Page2.JPG", "page10.jpg", "page2.jpg",
        "PAGE2.jpg", "page 2.jpg", "page_2.jpg", "page-2.jpg", "page.2.jpg", "page02a.jpg", "page2a.jpg", "page2b.jpg",
        "page2B.jpg", @"Chapter 10\001.jpg", @"Chapter 2\002.jpg", @"chapter 2\001.jpg", @"Chapter 1\005.jpg",
        @"a\b\c.jpg", @"a\b.jpg", "a b.jpg", "ab.jpg", "a.jpg", "A.jpg", "_cover.jpg", "!cover.jpg", "#1.jpg", "(1).jpg",
        "[1].jpg", "Ünïcødé 3.jpg", "ünïcødé 20.jpg", "日本語 2.png", "日本語 11.png", "x99999999999999999999.jpg",
        "x100000000000000000000.jpg", "v01 c001 p001.jpg", "v01 c001 p010.jpg", "v01 c010 p001.jpg", "v1c1p2.jpg",
        "the cover.jpg", "cover.jpg", "zzz.jpg", "Zzz.jpg", "zz.jpg", "1a.jpg", "1A.jpg", "1.0.jpg", "1.10.jpg", "1.9.jpg",
    };

    [Fact]
    public void Linked_comparer_matches_desktop_comparer_on_every_pair()
    {
        foreach (var mode in new[] { cYo.Common.Text.ExtendedStringComparison.IgnoreCase, cYo.Common.Text.ExtendedStringComparison.Default,
                     cYo.Common.Text.ExtendedStringComparison.ZeroesFirst | cYo.Common.Text.ExtendedStringComparison.IgnoreCase,
                     cYo.Common.Text.ExtendedStringComparison.IgnoreArticles | cYo.Common.Text.ExtendedStringComparison.IgnoreCase })
        {
            foreach (var a in TrickyNames)
            {
                foreach (var b in TrickyNames)
                {
                    int mine = Math.Sign(cYo.Common.Text.ExtendedStringComparer.Compare(a, b, mode));
                    int desktop = Math.Sign(DesktopComparer.Compare(a, b, (DesktopComparison)(int)mode));
                    Assert.True(mine == desktop, $"{mode}: '{a}' vs '{b}': mobile {mine}, desktop {desktop}");
                }
            }
        }
    }

    [Fact]
    public void Sorted_order_matches_desktop_comparer()
    {
        var rng = new Random(20261117);
        for (int round = 0; round < 50; round++)
        {
            var shuffled = TrickyNames.OrderBy(_ => rng.Next()).ToList();
            var desktop = new List<string>(shuffled);
            desktop.Sort((a, b) => DesktopComparer.Compare(a, b, DesktopComparison.IgnoreCase));
            var mine = PageList.Build(shuffled.Select((n, i) => new ArchiveEntryInfo(i, n, 0))).Select(p => p.Name).ToList();
            Assert.Equal(desktop, mine);
        }
    }

    public static readonly string[] FilterNames =
    {
        "a.jpg", "a.JPG", "a.jpg.", "a.jpg ", " a.jpg", "a.jp g", "a.jpg\u0001", "a\u0001.jpg", "a?.jpg", "a*.png", "a:b.png",
        "a.jpg:stream", "a|b.gif", "a\"b.gif", "a<b>.bmp", @"a\b.jpg", "a/b.jpg", @"dir.png\file", "dir.png/file", @"dir\file.png",
        @"__MACOSX\a.jpg", @"x\__MACOSX\a.jpg", @".DS_Store\a.jpg", @"__macosx\a.jpg", "__MACOSX/a.jpg", ".DS_Store", "ComicInfo.xml",
        "a.webp", "a.HEIC", "a.jxl", "a.djvu", "a.jp2", "a.j2k", "a.avif", "a.tif", "a.tiff", "a.jif", "a.jiff", "noext", "",
        "a.ＪＰＧ", "a.jpg ", "ünï.png", "a..jpg", "a.jpeg", "a.txt",
    };

    [Fact]
    public void Supported_image_filter_matches_desktop_provider()
    {
        var probe = new DesktopFilterProbe();
        foreach (var name in FilterNames)
            Assert.True(probe.Check(name) == PageList.IsSupportedImage(name), $"'{name}': desktop {probe.Check(name)}, mobile {PageList.IsSupportedImage(name)}");
    }

    [Fact]
    public void MakeValidFilename_port_gives_the_same_extension_as_desktop()
    {
        foreach (var name in FilterNames)
        {
            string desktopExt = Path.GetExtension(DesktopFileUtility.MakeValidFilename(name));
            string mobileExt = PageList.GetExtension(PageList.MakeValidFilename(name));
            Assert.True(desktopExt == mobileExt, $"'{name}': desktop '{desktopExt}', mobile '{mobileExt}'");
        }
    }

    /// <summary>Exposes the desktop's protected <c>ComicProvider.IsSupportedImage</c> (the real CE rule).</summary>
    private sealed class DesktopFilterProbe : DesktopCbzProvider
    {
        public bool Check(string name) => IsSupportedImage(new DesktopImageInfo(0, name, 1000));
    }
}
