// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Reads the arguments of commands and writes their output, for the code that the source generator writes for
///     <see cref="DeveloperCommandAttribute" /> and <see cref="GameCommandAttribute" />, and for commands made by hand. Numbers are as in
///     English, with a dot, on every computer.
/// </summary>
[PublicAPI]
public static class CommandParser
{
    /// <summary>
    ///     Reads an argument of any type that can read itself, such as a <see cref="TimeSpan" />. For a number, use
    ///     <see cref="ParseNumber{T}" />, which doesn't take a comma as a separator of thousands.
    /// </summary>
    /// <param name="text">The argument.</param>
    /// <param name="name">The parameter's name, for the error.</param>
    /// <param name="type">The parameter's type, for the error.</param>
    /// <typeparam name="T">The type.</typeparam>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The argument isn't one.</exception>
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

    /// <summary>
    ///     Reads a number, with a dot before decimals, and without separators of thousands: <c>0,5</c> is an error, not 5, wherever a comma is
    ///     a decimal separator.
    /// </summary>
    /// <param name="text">The argument.</param>
    /// <param name="name">The parameter's name, for the error.</param>
    /// <param name="type">The parameter's type, for the error.</param>
    /// <param name="minimum">The smallest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <param name="maximum">The largest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <typeparam name="T">The number's type.</typeparam>
    /// <returns>The number.</returns>
    /// <exception cref="ArgumentException">The argument isn't a number of the type, or it's outside the range.</exception>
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

    /// <summary>
    ///     Checks that a number is in a range.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <param name="name">The parameter's or the variable's name, for the error.</param>
    /// <param name="minimum">The smallest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <param name="maximum">The largest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <exception cref="ArgumentException">It's outside the range.</exception>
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

    /// <summary>
    ///     Reads <c>true</c> or <c>false</c>, also as <c>on</c> and <c>off</c>, <c>yes</c> and <c>no</c>, or <c>1</c> and <c>0</c>, in any case.
    /// </summary>
    /// <param name="text">The argument.</param>
    /// <param name="name">The parameter's name, for the error.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The argument isn't one of those.</exception>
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

    /// <summary>
    ///     Reads the name of an enum's value, in any case. Numbers aren't names, so they're an error.
    /// </summary>
    /// <param name="text">The argument.</param>
    /// <param name="name">The parameter's name, for the error.</param>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentException">The argument isn't one of the names.</exception>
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

    /// <summary>
    ///     Writes the output of a command that gives text.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The text, or an empty string for <c>null</c>.</returns>
    public static string Format(string? value)
    {
        return value ?? string.Empty;
    }

    /// <summary>
    ///     Writes <c>true</c> or <c>false</c>, as in C#.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(bool value)
    {
        return value ? "true" : "false";
    }

    /// <summary>
    ///     Writes a value of a type that can format itself, such as a number or an enum's value, as in English.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <typeparam name="T">The type.</typeparam>
    /// <returns>The text.</returns>
    public static string Format<T>(T value)
        where T : IFormattable
    {
        return value?.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>
    ///     Writes a value of any other type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, or an empty string for <c>null</c>.</returns>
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

    /// <summary>
    ///     Writes <c>true</c> or <c>false</c> into a span, without making garbage.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Where to write it.</param>
    /// <param name="charsWritten">How much was written.</param>
    /// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>.</returns>
    public static bool TryFormat(
        bool value,
        Span<char> destination,
        out int charsWritten)
    {
        return TryFormat(value ? "true" : "false", destination, out charsWritten);
    }

    /// <summary>
    ///     Writes text into a span, as much of it as fits.
    /// </summary>
    /// <param name="value">The text, or <c>null</c> for none.</param>
    /// <param name="destination">Where to write it.</param>
    /// <param name="charsWritten">How much was written.</param>
    /// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>.</returns>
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

    /// <summary>
    ///     Writes a value of a type that can format itself into a span, such as a number, as in English, without making garbage.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Where to write it.</param>
    /// <param name="charsWritten">How much was written.</param>
    /// <typeparam name="T">The type.</typeparam>
    /// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>.</returns>
    public static bool TryFormat<T>(
        T value,
        Span<char> destination,
        out int charsWritten)
        where T : ISpanFormattable
    {
        // Not with a number, which this would box where the JIT doesn't optimize, as in Debug builds
        if (!typeof(T).IsValueType && value == null)
        {
            charsWritten = 0;
            return true;
        }

        return value.TryFormat(destination, out charsWritten, default, CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Writes a value of any other type into a span. It makes the value's text first, which is garbage.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="destination">Where to write it.</param>
    /// <param name="charsWritten">How much was written.</param>
    /// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>.</returns>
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
