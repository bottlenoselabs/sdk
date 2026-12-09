// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public static class CommandParser
{
    public static T Parse<T>(
        string text,
        string name,
        string type)
        where T : ISpanParsable<T>
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!T.TryParse(text, CultureInfo.InvariantCulture, out var value))
        {
            throw new ArgumentException($"{name} can't be '{text}': it's of type {type}.");
        }

        return value;
    }

    public static T ParseNumber<T>(
        string text,
        string name,
        string type,
        double minimum = double.NaN,
        double maximum = double.NaN)
        where T : INumberBase<T>
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!T.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new ArgumentException($"{name} can't be '{text}': it's of type {type}.");
        }

        CheckRange(double.CreateSaturating(value), name, minimum, maximum);
        return value;
    }

    public static void CheckRange(
        double value,
        string name,
        double minimum,
        double maximum)
    {
        var hasMinimum = !double.IsNaN(minimum);
        var hasMaximum = !double.IsNaN(maximum);
        if ((!hasMinimum || value >= minimum) && (!hasMaximum || value <= maximum))
        {
            return;
        }

        var range = (hasMinimum, hasMaximum) switch
        {
            (true, true) => string.Create(CultureInfo.InvariantCulture, $"from {minimum} to {maximum}"),
            (true, false) => string.Create(CultureInfo.InvariantCulture, $"at least {minimum}"),
            _ => string.Create(CultureInfo.InvariantCulture, $"at most {maximum}")
        };
        throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"{name} can't be {value}: it's {range}."));
    }

    public static bool ParseBoolean(string text, string name)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (IsAny(text, "true", "on", "yes", "1"))
        {
            return true;
        }

        if (IsAny(text, "false", "off", "no", "0"))
        {
            return false;
        }

        throw new ArgumentException($"{name} can't be '{text}': it's true or false.");
    }

    public static TEnum ParseEnum<TEnum>(string text, string name)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.AsSpan().Trim();
        var isNumber = !trimmed.IsEmpty && (char.IsAsciiDigit(trimmed[0]) || trimmed[0] is '-' or '+');
        if (!isNumber && Enum.TryParse<TEnum>(text, ignoreCase: true, out var value))
        {
            return value;
        }

        throw new ArgumentException($"{name} can't be '{text}': it's one of {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }

    public static string Format(string? value)
    {
        return value ?? string.Empty;
    }

    public static string Format(bool value)
    {
        return value ? "true" : "false";
    }

    public static string Format<T>(T value)
        where T : IFormattable
    {
        return value?.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public static string Format(object? value)
    {
        return value switch
        {
            null => string.Empty,
            bool boolean => Format(boolean),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
    }

    public static bool TryFormat(
        bool value,
        Span<char> destination,
        out int charsWritten)
    {
        return TryFormat(value ? "true" : "false", destination, out charsWritten);
    }

    public static bool TryFormat(
        string? value,
        Span<char> destination,
        out int charsWritten)
    {
        var text = value.AsSpan();
        charsWritten = Math.Min(text.Length, destination.Length);
        text[..charsWritten].CopyTo(destination);
        return charsWritten == text.Length;
    }

    public static bool TryFormat<T>(
        T value,
        Span<char> destination,
        out int charsWritten)
        where T : ISpanFormattable
    {
        if (!typeof(T).IsValueType && value == null)
        {
            charsWritten = 0;
            return true;
        }

        return value.TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture);
    }

    public static bool TryFormatObject(
        object? value,
        Span<char> destination,
        out int charsWritten)
    {
        return TryFormat(Format(value), destination, out charsWritten);
    }

    private static bool IsAny(
        string text,
        string first,
        string second,
        string third,
        string fourth)
    {
        var trimmed = text.AsSpan().Trim();
        return trimmed.Equals(first, StringComparison.OrdinalIgnoreCase) ||
               trimmed.Equals(second, StringComparison.OrdinalIgnoreCase) ||
               trimmed.Equals(third, StringComparison.OrdinalIgnoreCase) ||
               trimmed.Equals(fourth, StringComparison.OrdinalIgnoreCase);
    }
}
