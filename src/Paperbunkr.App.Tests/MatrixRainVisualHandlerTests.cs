using System.Reflection;
using Paperbunkr.App.Services;
using Paperbunkr.App.Views;
using SkiaSharp;

namespace Paperbunkr.App.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public class MatrixRainVisualHandlerTests
{
    [Fact]
    public void TypefaceFor_KeepsThePrimaryForDigits_AndFindsAFontThatHasKatakana()
    {
        var primary = SKTypeface.FromFamilyName("Cascadia Code") ?? SKTypeface.FromFamilyName("Consolas") ?? SKTypeface.Default;

        Assert.Same(primary, MatrixRainVisualHandler.TypefaceFor(primary, "1"));

        var katakana = MatrixRainVisualHandler.TypefaceFor(primary, "ア");
        if (primary.ContainsGlyph(char.ConvertToUtf32("ア", 0)))
        {
            return;
        }

        Assert.NotSame(primary, katakana);
        Assert.True(katakana.ContainsGlyph(char.ConvertToUtf32("ア", 0)), $"{katakana.FamilyName} has no Katakana");
    }

    [Fact]
    public void OnAnimationFrameUpdate_StopsReRegistering_OnceRunStateGoesFalse()
    {
        var handler = new MatrixRainVisualHandler();
        handler._running = true;
        handler._shouldRun = true;

        var messageException = Record.Exception(() => handler.OnMessage(new MatrixRainRunState(false)));
        Assert.Null(messageException);

        var frameException = Record.Exception(() => handler.OnAnimationFrameUpdate());
        Assert.Null(frameException);
        Assert.False(handler._running);
    }

    [Fact]
    public void OnMessage_RunStateTrue_WhenAlreadyRunning_DoesNotReRegister()
    {
        var handler = new MatrixRainVisualHandler();
        handler._running = true;

        var exception = Record.Exception(() => handler.OnMessage(new MatrixRainRunState(true)));

        Assert.Null(exception);
        Assert.True(handler._running);
    }

    [Fact]
    public void OnMessage_RunStateTrue_WhenStopped_AttemptsToResume_ReachesCompositorRegistration()
    {
        var handler = new MatrixRainVisualHandler();

        var exception = Assert.Throws<InvalidOperationException>(
            () => handler.OnMessage(new MatrixRainRunState(true)));

        Assert.Contains("compositor", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OnMessage_Dispose_DisposesPaintAndTypeface_NotJustNullsReferences()
    {
        var handler = new MatrixRainVisualHandler();
        var paint = new SKPaint();
        var typeface = SKTypeface.FromFamilyName("Arial");
        handler._paint = paint;
        handler._typeface = typeface;

        var disposeException = Record.Exception(() => handler.OnMessage(new MatrixRainDispose()));

        Assert.Null(disposeException);
        Assert.Null(handler._paint);
        Assert.Null(handler._typeface);
        Assert.Equal(IntPtr.Zero, paint.Handle);
    }

    [Theory]
    [InlineData(nameof(MatrixRainVisualHandler.OnMessage))]
    [InlineData(nameof(MatrixRainVisualHandler.OnAnimationFrameUpdate))]
    [InlineData(nameof(MatrixRainVisualHandler.OnRender))]
    public void RenderThreadMethod_NeverReferences_BatteryStatusInterop_IsThrottled(string methodName)
    {
        var targetMethod = typeof(BatteryStatusInterop).GetMethod(nameof(BatteryStatusInterop.IsThrottled))!;
        byte[] tokenBytes = BitConverter.GetBytes(targetMethod.MetadataToken);

        var method = typeof(MatrixRainVisualHandler).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance)!;
        byte[] il = method.GetMethodBody()!.GetILAsByteArray()!;

        Assert.False(ContainsSubsequence(il, tokenBytes),
            $"{methodName}'s IL references BatteryStatusInterop.IsThrottled's metadata token - it must only be called from the UI-thread timer.");
    }

    private static bool ContainsSubsequence(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length)
        {
            return false;
        }

        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                return true;
            }
        }

        return false;
    }
}
