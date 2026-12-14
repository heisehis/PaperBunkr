using Avalonia.Animation.Easings;

namespace Paperbunkr.App.Theming.Motion;

public sealed class SteppedEasing(int steps) : Easing
{
    public override double Ease(double progress) =>
        progress >= 1 ? 1 : System.Math.Floor(progress * steps) / steps;
}

public static class CharacterEasing
{
    public static Easing Standard(string character) => character switch
    {
        "linear" => new LinearEasing(),
        "stepped" => new SteppedEasing(4),
        "slam" => new SplineEasing(0.05, 0.95, 0.15, 1),
        "draw" => new SplineEasing(0.45, 0, 0.2, 1),
        _ => new SplineEasing(0.05, 0.7, 0.1, 1),
    };

    public static Easing Move(string character) => character switch
    {
        "linear" => new LinearEasing(),
        "stepped" => new SteppedEasing(5),
        "slam" => new SplineEasing(0.1, 0.9, 0.2, 1),
        "draw" => new SplineEasing(0.4, 0, 0.2, 1),
        _ => new SplineEasing(0.2, 0, 0, 1),
    };
}

public sealed class ThemedEasing : Easing
{
    private static readonly SplineEasing StandardSpring = new(0.05, 0.7, 0.1, 1);
    private static readonly SplineEasing MoveSpring = new(0.2, 0, 0, 1);

    public bool IsMove { get; set; }

    public override double Ease(double progress)
    {
        string character = MotionPolicy.Character;
        if (character == "spring")
        {
            return (IsMove ? MoveSpring : StandardSpring).Ease(progress);
        }

        return (IsMove ? CharacterEasing.Move(character) : CharacterEasing.Standard(character)).Ease(progress);
    }
}
