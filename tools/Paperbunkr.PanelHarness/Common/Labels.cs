namespace Paperbunkr.PanelHarness.Common;

internal static class Labels
{
    public static string DefaultDir(string split) => Path.Combine(split, "images", "labels");

    public static void WriteClasses(string labelsDir) => File.WriteAllText(Path.Combine(labelsDir, "classes.txt"), "panel\n");
}
