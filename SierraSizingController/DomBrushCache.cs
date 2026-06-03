#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace SierraSizingController;

internal static class DomBrushCache
{
    private static readonly Dictionary<string, SolidColorBrush> ByString =
        new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<uint, SolidColorBrush> ByColor = new();

    public static SolidColorBrush Get(string color)
    {
        if (ByString.TryGetValue(color, out var cached))
            return cached;

        var resolved = (Color)ColorConverter.ConvertFromString(color);
        var brush = Get(resolved);
        ByString[color] = brush;
        return brush;
    }

    public static SolidColorBrush Get(Color color)
    {
        uint key = ((uint)color.A << 24) | ((uint)color.R << 16)
            | ((uint)color.G << 8) | color.B;
        if (ByColor.TryGetValue(key, out var cached))
            return cached;

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        ByColor[key] = brush;
        return brush;
    }
}
