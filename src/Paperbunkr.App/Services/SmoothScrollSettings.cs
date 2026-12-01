using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class SmoothScrollSettings
{
    public static bool Enabled { get; set; } = true;

    public static void Apply(AppSettings settings) => Enabled = settings.SmoothScrolling;
}
