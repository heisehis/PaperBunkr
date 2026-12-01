using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record LookValues(int? Corners, int CardElevation, SidebarStyle Sidebar, int FocusThickness, int RingStrength);

public sealed record LookPreset(string Name, string Description, LookValues Values);

public static class LookPresets
{
    public static LookPreset Quiet { get; } = new("Quiet", "Flatter corners, flat cards, tint sidebar, thin and subtle ring",
        new LookValues(35, 0, SidebarStyle.Tint, 0, ThemeService.GlowTierSubtle));

    public static LookPreset Collector { get; } = new("Collector", "Slightly rounder corners, lifted cards, pill sidebar, normal ring",
        new LookValues(60, 2, SidebarStyle.Pill, 1, ThemeService.GlowTierNormal));

    public static LookPreset Vivid { get; } = new("Vivid", "Round corners, lifted cards, pill sidebar, thick and vivid ring",
        new LookValues(80, 2, SidebarStyle.Pill, 2, ThemeService.GlowTierVivid));

    public static IReadOnlyList<LookPreset> All { get; } = new[] { Quiet, Collector, Vivid };

    public static LookValues ThemeDefault { get; } = new(PersonalizationMath.DefaultCorners, 1, SidebarStyle.Standard, 1, ThemeService.GlowTierNormal);

    public static LookPreset? Match(LookValues values) => All.FirstOrDefault(p => p.Values == values);

    public static LookPreset? Find(string? name) => All.FirstOrDefault(p => p.Name == name);
}
