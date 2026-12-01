using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Collections;

namespace cYo.Common.Drawing.ExtendedColors;

public class KnownColorTableEx
{
    #region NET_10 KnownColorTable

    private static ReadOnlySpan<uint> AlternateSystemColors =>
    [
        0,

        0xFF464646,
        0xFF3C5F78,
        0xFFFFFFFF,
        0xFF3C3C3C,
        0xFF202020,
        0xFF4A4A4A,
        0xFF5A5A5A,
        0xFF2E2E2E,
        0xFF1F1F1F,
        0xFFFFFFFF,
        0xFF101010,
        0xFF969696,
        0xFF2864B4,
        0xFFFFFFFF,
        0xFF2D5FAF,
        0xFF3C3F41,
        0xFF374B5A,
        0xFFBEBEBE,
        0xFF50503C,
        0xFFBEBEBE,
        0xFF373737,
        0xFFF0F0F0,
        0xFF505050,
        0xFF323232,
        0xFF282828,
        0xFFF0F0F0,
        0xFF202020,
        0xFF101010,
        0xFF464646,
        0XFF416482,
        0xFF557396,
        0xFF373737,
        0xFF2A80D2
    ];

    private static uint GetAlternateSystemColorArgb(KnownColor color)
    {
        int index = color <= KnownColor.WindowText
            ? (int)color
            : (int)color - (int)KnownColor.ButtonFace + (int)KnownColor.WindowText + 1;

        try
        {
            return AlternateSystemColors[index];
        }
        catch
        {
            return 0xFFFF0000;
        }
    }
    #endregion


    public static event Action SystemColorsChanging;
    public static event Action SystemColorsChanged;

    #region system data
    private readonly FieldInfo _colorTableField;

    private readonly PropertyInfo _threadDataProperty;

    private IDictionary ThreadData => (IDictionary)_threadDataProperty.GetValue(null, null);

    private object SystemBrushesKey { get; }

    private object SystemPensKey { get; }

    private int[] OriginalColors { get; }
    private IReadOnlyDictionary<int, int> KnownOriginalColors { get; }

    private int[] _colorTable;

    #endregion


    #region public

    public KnownColorTableEx()
    {
        byte unused = SystemColors.Window.R;

        var systemDrawingAssembly = typeof(Color).Assembly;

        string colorTableField = "colorTable";
        _colorTableField = systemDrawingAssembly.GetType("System.Drawing.KnownColorTable")
            .GetField(colorTableField, BindingFlags.Static | BindingFlags.NonPublic);

        _colorTable = readColorTable();
        SystemEvents.UserPreferenceChanging += userPreferenceChanging;

        OriginalColors = _colorTable.ToArray();
        KnownOriginalColors = KnownColors.Cast<int>()
            .ToDictionary(i => i, i => OriginalColors[i]);

        _threadDataProperty = systemDrawingAssembly.GetType("System.Drawing.SafeNativeMethods")
            .GetNestedType("Gdip", BindingFlags.NonPublic)
            .GetProperty("ThreadData", BindingFlags.Static | BindingFlags.NonPublic);

        string systemBrushesKeyField = "SystemBrushesKey";

        SystemBrushesKey = typeof(SystemBrushes)
            .GetField(systemBrushesKeyField, BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);

        SystemPensKey = typeof(SystemPens)
            .GetField("SystemPensKey", BindingFlags.Static | BindingFlags.NonPublic)
            ?.GetValue(null);
    }

    public void Initialize(bool useAlternateColors = false)
    {
        SystemColorsEx.UseAlternativeColorSet = useAlternateColors;
        if (!useAlternateColors) return;

        refreshThreadData();
    }

    public void SetColor(KnownColor knownColor, int argb)
    {
        setColor(knownColor, argb);
        refreshThreadData();
    }

    public int GetOriginalColor(KnownColor knownColor) => OriginalColors[(int)knownColor];

    public int GetColor(KnownColor knownColor)
    {
        if (!KnownColors.Contains(knownColor))
            throw new ArgumentException();

        return _colorTable[(int)knownColor];
    }

    public IReadOnlyDictionary<int, int> Save() => KnownColors.Cast<int>().ToDictionary(i => i, i => _colorTable[i]);

    public void Load(IReadOnlyDictionary<int, int> saved)
    {
        foreach (var color in KnownColors)
        {
            var value = saved.TryGet((int)color, KnownOriginalColors[(int)color]);
            setColor(color, value);
        }

        refreshThreadData();
    }

    public void Reset(KnownColor color) => SetColor(color, OriginalColors[(int)color]);

    public void ResetAll() => Load(KnownOriginalColors);

    public readonly HashSet<KnownColor> KnownColors = new(
        new[]
        {
            SystemColors.Window,
            SystemColors.WindowText,
            SystemColors.GrayText,
            SystemColors.Highlight,

            SystemColors.ButtonFace,
            SystemColors.ButtonShadow,
            SystemColors.ButtonHighlight,

            SystemColors.ControlLightLight,
            SystemColors.ControlLight,
            SystemColors.Control,
            SystemColors.ControlText,
            SystemColors.ControlDark,
            SystemColors.ControlDarkDark,

            SystemColors.MenuText,

            SystemColors.Info,
            SystemColors.InfoText,

            SystemColors.WindowFrame,

            SystemColors.AppWorkspace,

            SystemColors.HighlightText,

            SystemColors.Desktop,
            SystemColors.ScrollBar,

            SystemColors.HotTrack,

            SystemColors.ActiveBorder,
            SystemColors.ActiveCaption,
            SystemColors.ActiveCaptionText,
            SystemColors.GradientActiveCaption,

            SystemColors.InactiveBorder,
            SystemColors.InactiveCaption,
            SystemColors.InactiveCaptionText,
            SystemColors.GradientInactiveCaption,

            SystemColors.Menu,
            SystemColors.MenuBar,
            SystemColors.MenuHighlight
        }.Select(_ => _.ToKnownColor())
    );

    public static uint GetSystemColorArgb(KnownColor color)
    {
        return (!SystemColorsEx.s_useAlternativeColorSet)
            ? (uint)Color.FromKnownColor(color).ToArgb()
            : GetAlternateSystemColorArgb(color);
    }
    #endregion

    public static Color GetSystemColor(KnownColor color)
    {
        return Color.FromArgb(unchecked((int)GetSystemColorArgb(color)));
    }


    #region private
    private void setColor(KnownColor knownColor, uint argb) => _colorTable[(int)knownColor] = unchecked((int)argb);
    private void setColor(KnownColor knownColor, int argb) => _colorTable[(int)knownColor] = argb;

    private void userPreferenceChanging(object sender, UserPreferenceChangingEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.Color)
            return;

        _colorTable = readColorTable();
        fireColorsChangedEvents();
    }

    private static void fireColorsChangedEvents()
    {
        SystemColorsChanging?.Invoke();
        SystemColorsChanged?.Invoke();
    }

    private int[] readColorTable() => (int[])_colorTableField.GetValue(null);

    private void refreshThreadData()
    {
        if (SystemBrushesKey != null)
            ThreadData[SystemBrushesKey] = null;

        if (SystemPensKey != null)
            ThreadData[SystemPensKey] = null;

        fireColorsChangedEvents();
    }
    #endregion

}

public static class CollectionExtensions
{
    public static TVal TryGet<TKey, TVal>(this IDictionary<TKey, TVal> dict, TKey key)
    {
        if (key == null)
            return default;

        dict.TryGetValue(key, out var val);

        return val;
    }

    public static TVal TryGet<TKey, TVal>(this IReadOnlyDictionary<TKey, TVal> dict, TKey key, TVal defaultValue)
    {
        if (key == null || !dict.TryGetValue(key, out var val))
            return defaultValue;

        return val;
    }
}