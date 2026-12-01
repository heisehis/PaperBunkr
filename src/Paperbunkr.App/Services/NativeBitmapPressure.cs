using System;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;

namespace Paperbunkr.App.Services;

internal static class NativeBitmapPressure
{
    private sealed class Token
    {
        private readonly long _bytes;

        public Token(long bytes)
        {
            _bytes = bytes;
            GC.AddMemoryPressure(bytes);
        }

        ~Token()
        {
            GC.RemoveMemoryPressure(_bytes);
        }
    }

    private static readonly ConditionalWeakTable<Bitmap, Token> s_tokens = new();

    public static void Track(Bitmap bitmap)
    {
        long bytes = GridCoverCache.EstimateBytes(bitmap);
        if (bytes <= 0)
        {
            return;
        }

        s_tokens.GetValue(bitmap, _ => new Token(bytes));
    }
}
