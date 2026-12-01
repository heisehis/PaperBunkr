using Paperbunkr.App.Behaviors;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class TextSpinnerTests
{
    [Theory]
    [InlineData("5", 1, "6")]
    [InlineData("5", -1, "4")]
    [InlineData("  12  ", 1, "13")]
    [InlineData("0", -1, "0")]
    public void Step_WholeInteger_IncrementsAndClamps(string input, int delta, string expected)
    {
        Assert.Equal(expected, TextSpinner.Step(input, delta, min: 0, max: 100));
    }

    [Theory]
    [InlineData("Vol 3", 1, "Vol 4")]
    [InlineData("Vol 3", -1, "Vol 2")]
    public void Step_TrailingDigitRun_IncrementsInPlace(string input, int delta, string expected)
    {
        Assert.Equal(expected, TextSpinner.Step(input, delta, 0, int.MaxValue));
    }

    [Theory]
    [InlineData("1.MU", 1, "2.MU")]
    [InlineData("1a", 1, "2a")]
    [InlineData("10-ish", -1, "9-ish")]
    public void Step_LeadingDigitRun_IncrementsInPlace(string input, int delta, string expected)
    {
        Assert.Equal(expected, TextSpinner.Step(input, delta, 0, int.MaxValue));
    }

    [Theory]
    [InlineData("½", 1)]
    [InlineData("", 1)]
    [InlineData("MU", -1)]
    public void Step_NoDigits_FallsBackToOne_WhenMinIsZero(string input, int delta)
    {
        Assert.Equal("1", TextSpinner.Step(input, delta, min: 0, max: int.MaxValue));
    }

    [Fact]
    public void Step_NoDigits_FallsBackToMin_WhenMinIsNonZero()
    {
        Assert.Equal("1", TextSpinner.Step("x", 1, min: 1, max: 12));
    }

    [Fact]
    public void Step_ClampsAtMax()
    {
        Assert.Equal("12", TextSpinner.Step("12", 1, min: 1, max: 12));
    }

    [Theory]
    [InlineData("3.5", "0.1", "3.6")]
    [InlineData("3.5", "-0.1", "3.4")]
    [InlineData("5", "0.1", "5")]
    [InlineData("0", "-0.1", "0")]
    public void Step_FractionalDelta_UsesDecimalArithmetic_NoFloatRoundingDrift(string input, string delta, string expected)
    {
        Assert.Equal(expected, TextSpinner.Step(input, decimal.Parse(delta), min: 0, max: 5));
    }

    [Fact]
    public void Step_FractionalDelta_MixedText_StaysWholeNumber()
    {
        Assert.Equal("2.MU", TextSpinner.Step("1.MU", 1.0m, 0, int.MaxValue));
    }

    [Fact]
    public void Nudge_DoesNotThrow_WhenABindingHandsTheTextBackAsNull()
    {
        var box = new Avalonia.Controls.TextBox { Text = "5" };
        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == Avalonia.Controls.TextBox.TextProperty && e.NewValue is string)
            {
                box.Text = null;
            }
        };

        TextSpinner.Nudge(box, 1m);

        Assert.Null(box.Text);
        Assert.Equal(0, box.CaretIndex);
    }

    [Fact]
    public void Nudge_PutsTheCaretAtTheEndOfTheNewNumber()
    {
        var box = new Avalonia.Controls.TextBox { Text = "5" };

        TextSpinner.Nudge(box, 1m);

        Assert.Equal("6", box.Text);
        Assert.Equal(1, box.CaretIndex);
    }

    [Theory]
    [InlineData("500", "100", 0, 100)]
    [InlineData("3", "15", 15, 1440)]
    [InlineData(" 999 ", "24", 0, 24)]
    [InlineData("12", null, 0, 24)]
    [InlineData("1.MU", null, 0, 24)]
    [InlineData("", null, 0, 24)]
    [InlineData(null, null, 0, 24)]
    public void ClampWholeNumber_PullsOnlyOutOfRangeNumbersBackIn(string? text, string? expected, int min, int max)
    {
        Assert.Equal(expected, TextSpinner.ClampWholeNumber(text, min, max));
    }
}
