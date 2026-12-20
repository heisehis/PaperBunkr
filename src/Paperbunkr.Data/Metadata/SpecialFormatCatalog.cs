using System;
using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.Data.Metadata;

public static class SpecialFormatCatalog
{
    private static readonly string[] CeOverlap =
    {
        "Special", "Director's Cut", "Annual", "Epilogue", "One Shot", "Prologue", "Trade Paper Back",
    };

    internal static readonly string[] KavitaOnlyAdditions =
    {
        "Reference", "Box Set", "Anthology", "Omnibus", "Compendium", "Absolute",
        "Graphic Novel", "GN", "FCBD", "Giant Size", "One-Shot",
    };

    public static readonly IReadOnlySet<string> Values =
        new HashSet<string>(CeOverlap.Concat(KavitaOnlyAdditions), StringComparer.OrdinalIgnoreCase);

    public static bool IsSpecial(string? format) =>
        !string.IsNullOrWhiteSpace(format) && Values.Contains(format);
}
