// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public delegate bool CommandValueFormatter(Span<char> destination, out int charsWritten);

[PublicAPI]
public enum CommandVariableKind
{
    Boolean,

    Number,

    Choice,

    Text
}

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

    public CommandVariableKind Kind { get; }

    public bool IsReadOnly { get; }

    public bool IsInteger { get; private init; }

    public double Minimum { get; private init; } = double.NaN;

    public double Maximum { get; private init; } = double.NaN;

    public double Step
    {
        get => double.IsNaN(_step) || _step <= 0 ? (IsInteger ? 1 : 0.1) : _step;
        private init => _step = value;
    }

    public ImmutableArray<string> Choices { get; private init; } = [];

    public static CommandVariable Boolean(Func<bool> get, bool isReadOnly)
    {
        ArgumentNullException.ThrowIfNull(get);
        return new CommandVariable(
            CommandVariableKind.Boolean,
            isReadOnly,
            (Span<char> destination, out int charsWritten) => CommandParser.TryFormat(get(), destination, out charsWritten),
            get);
    }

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

    public static CommandVariable Choice<TEnum>(Func<TEnum> get, bool isReadOnly)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(get);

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

    public static CommandVariable Text(CommandValueFormatter format, bool isReadOnly)
    {
        ArgumentNullException.ThrowIfNull(format);
        return new CommandVariable(CommandVariableKind.Text, isReadOnly, format, null);
    }

    public bool GetBoolean()
    {
        return _getBoolean?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    public double GetNumber()
    {
        return _getNumber?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    public int GetChoice()
    {
        return _getChoice?.Invoke() ?? throw new InvalidOperationException($"It's a variable of kind {Kind}.");
    }

    public bool TryFormat(Span<char> destination, out int charsWritten)
    {
        return _format(destination, out charsWritten);
    }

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
