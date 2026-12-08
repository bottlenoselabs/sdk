// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Writes a value as text, into a span, so that it makes no garbage, such as a variable's for the developer menu each frame.
/// </summary>
/// <param name="destination">Where to write it.</param>
/// <param name="charsWritten">How much was written.</param>
/// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>, if it didn't fit.</returns>
public delegate bool CommandValueFormatter(Span<char> destination, out int charsWritten);

/// <summary>
///     What kind of value a <see cref="CommandVariable" /> has, which is how the developer menu shows it and changes it.
/// </summary>
[PublicAPI]
public enum CommandVariableKind
{
    /// <summary>
    ///     <c>true</c> or <c>false</c>, which the menu turns on and off.
    /// </summary>
    Boolean,

    /// <summary>
    ///     A number, which the menu makes larger and smaller by <see cref="CommandVariable.Step" />.
    /// </summary>
    Number,

    /// <summary>
    ///     One of a few, such as an enum's values, which the menu goes through.
    /// </summary>
    Choice,

    /// <summary>
    ///     Text, or a value of another type, which is set in the console.
    /// </summary>
    Text
}

/// <summary>
///     The value of a command that's a variable, such as of a property with <see cref="DeveloperCommandAttribute" />: its name shows it, and
///     its name and a value set it, unless it's read-only. The developer menu shows it, and changes it with the command, so that it's
///     logged.
/// </summary>
[PublicAPI]
public sealed class CommandVariable
{
    private readonly CommandValueFormatter _format;
    private readonly Func<bool>? _getBoolean;
    private readonly Func<double>? _getNumber;
    private readonly Func<int>? _getChoice;
    private readonly double _step = double.NaN;

    private CommandVariable(
        CommandVariableKind kind,
        bool isReadOnly,
        CommandValueFormatter format,
        Delegate? get)
    {
        Kind = kind;
        IsReadOnly = isReadOnly;
        _format = format;
        _getBoolean = get as Func<bool>;
        _getNumber = get as Func<double>;
        _getChoice = get as Func<int>;
    }

    /// <summary>
    ///     Gets what kind of value it has.
    /// </summary>
    public CommandVariableKind Kind { get; }

    /// <summary>
    ///     Gets a value indicating whether it can only be read.
    /// </summary>
    public bool IsReadOnly { get; }

    /// <summary>
    ///     Gets a value indicating whether a number is a whole number.
    /// </summary>
    public bool IsInteger { get; private init; }

    /// <summary>
    ///     Gets the smallest number it can be, or <see cref="double.NaN" /> if there's none.
    /// </summary>
    public double Minimum { get; private init; } = double.NaN;

    /// <summary>
    ///     Gets the largest number it can be, or <see cref="double.NaN" /> if there's none.
    /// </summary>
    public double Maximum { get; private init; } = double.NaN;

    /// <summary>
    ///     Gets how much the developer menu changes a number at a time: 1 for whole numbers and 0.1 for others, unless it's set.
    /// </summary>
    public double Step
    {
        get => double.IsNaN(_step) || _step <= 0 ? (IsInteger ? 1 : 0.1) : _step;
        private init => _step = value;
    }

    /// <summary>
    ///     Gets what a choice can be, in order.
    /// </summary>
    public ImmutableArray<string> Choices { get; private init; } = [];

    /// <summary>
    ///     Makes a variable that's <c>true</c> or <c>false</c>.
    /// </summary>
    /// <param name="get">Gets the value.</param>
    /// <param name="isReadOnly">Whether it can only be read.</param>
    /// <returns>The variable.</returns>
    public static CommandVariable Boolean(Func<bool> get, bool isReadOnly)
    {
        ArgumentNullException.ThrowIfNull(get);
        return new CommandVariable(
            CommandVariableKind.Boolean,
            isReadOnly,
            (Span<char> destination, out int charsWritten) => CommandParser.TryFormat(get(), destination, out charsWritten),
            get);
    }

    /// <summary>
    ///     Makes a variable that's a number.
    /// </summary>
    /// <param name="get">Gets the value.</param>
    /// <param name="format">Writes the value as text, as its type does, such as with fewer digits for a <see cref="float" />.</param>
    /// <param name="isInteger">Whether it's a whole number.</param>
    /// <param name="isReadOnly">Whether it can only be read.</param>
    /// <param name="minimum">The smallest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <param name="maximum">The largest it can be, or <see cref="double.NaN" /> if there's none.</param>
    /// <param name="step">How much the developer menu changes it at a time, or <see cref="double.NaN" /> for 1 for whole numbers and 0.1 for others.</param>
    /// <returns>The variable.</returns>
    public static CommandVariable Number(
        Func<double> get,
        CommandValueFormatter format,
        bool isInteger,
        bool isReadOnly,
        double minimum = double.NaN,
        double maximum = double.NaN,
        double step = double.NaN)
    {
        ArgumentNullException.ThrowIfNull(get);
        ArgumentNullException.ThrowIfNull(format);
        return new CommandVariable(CommandVariableKind.Number, isReadOnly, format, get)
        {
            IsInteger = isInteger,
            Minimum = minimum,
            Maximum = maximum,
            Step = step
        };
    }

    /// <summary>
    ///     Makes a variable that's one of an enum's values.
    /// </summary>
    /// <param name="get">Gets the value.</param>
    /// <param name="isReadOnly">Whether it can only be read.</param>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>The variable.</returns>
    public static CommandVariable Choice<TEnum>(Func<TEnum> get, bool isReadOnly)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(get);

        // Each value once, with its first name
        var values = new List<TEnum>();
        var names = ImmutableArray.CreateBuilder<string>();
        var allValues = Enum.GetValues<TEnum>();
        var allNames = Enum.GetNames<TEnum>();
        for (var i = 0; i < allValues.Length; i++)
        {
            if (!values.Contains(allValues[i]))
            {
                values.Add(allValues[i]);
                names.Add(allNames[i]);
            }
        }

        var distinctValues = values.ToArray();
        var choices = names.ToImmutable();
        return new CommandVariable(
            CommandVariableKind.Choice,
            isReadOnly,
            (Span<char> destination, out int charsWritten) => FormatChoice(get(), distinctValues, choices, destination, out charsWritten),
            () => Array.IndexOf(distinctValues, get()))
        {
            Choices = choices
        };
    }

    /// <summary>
    ///     Makes a variable that's text, or a value of another type, which only the console sets.
    /// </summary>
    /// <param name="format">Writes the value as text.</param>
    /// <param name="isReadOnly">Whether it can only be read.</param>
    /// <returns>The variable.</returns>
    public static CommandVariable Text(CommandValueFormatter format, bool isReadOnly)
    {
        ArgumentNullException.ThrowIfNull(format);
        return new CommandVariable(CommandVariableKind.Text, isReadOnly, format, null);
    }

    /// <summary>
    ///     Gets the value of a <see cref="CommandVariableKind.Boolean" /> variable.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">It's not that kind of variable.</exception>
    public bool GetBoolean()
    {
        return _getBoolean?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    /// <summary>
    ///     Gets the value of a <see cref="CommandVariableKind.Number" /> variable.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidOperationException">It's not that kind of variable.</exception>
    public double GetNumber()
    {
        return _getNumber?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    /// <summary>
    ///     Gets which of <see cref="Choices" /> a <see cref="CommandVariableKind.Choice" /> variable is.
    /// </summary>
    /// <returns>The index, or -1 if it's none of them, such as a combination of an enum's flags.</returns>
    /// <exception cref="InvalidOperationException">It's not that kind of variable.</exception>
    public int GetChoice()
    {
        return _getChoice?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    /// <summary>
    ///     Writes the value as text, without making garbage.
    /// </summary>
    /// <param name="destination">Where to write it.</param>
    /// <param name="charsWritten">How much was written.</param>
    /// <returns><c>true</c> if all of it was written; otherwise, <c>false</c>, if it didn't fit.</returns>
    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        return _format(destination, out charsWritten);
    }

    // With the names it has, not Enum's: .NET keeps those of a type only as long as the garbage collector lets it, and makes them again
    // after it collects them, which is garbage then. A value without a name of its own, such as flags together, is written as Enum writes it
    private static bool FormatChoice<TEnum>(
        TEnum value,
        TEnum[] values,
        ImmutableArray<string> names,
        Span<char> destination,
        out int charsWritten)
        where TEnum : struct, Enum
    {
        var index = Array.IndexOf(values, value);
        return index >= 0
            ? CommandParser.TryFormat(names[index], destination, out charsWritten)
            : Enum.TryFormat(value, destination, out charsWritten);
    }
}
