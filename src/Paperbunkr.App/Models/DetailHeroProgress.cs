namespace Paperbunkr.App.Models;

public sealed record DetailHeroProgress(int Current, int Total, string Label)
{
    public double Fraction => Total > 0 ? System.Math.Clamp((double)Current / Total, 0, 1) : 0;
}
