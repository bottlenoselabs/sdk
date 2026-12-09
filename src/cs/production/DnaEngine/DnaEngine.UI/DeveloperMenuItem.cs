// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.UI;

internal enum DeveloperMenuItemKind
{
    Page,
    Command,
    Console
}

internal readonly record struct DeveloperMenuItem(
    DeveloperMenuItemKind Kind,
    string Name,
    string Path,
    Command? Command)
{
    public bool IsChangeable => Command?.Variable is { IsReadOnly: false, Kind: not CommandVariableKind.Text };

    public bool IsValueDim => Command is { } command && (command.Variable == null || command.Variable.IsReadOnly);

    public static void GetItems(
        Commands commands,
        string path,
        List<DeveloperMenuItem> items)
    {
        items.Clear();
        foreach (var command in commands)
        {
            var menu = command.Menu;
            if (menu == null || menu == path)
            {
                continue;
            }

            var isInPage = path.Length == 0 || (menu.Length > path.Length && menu[path.Length] == '/' && menu.StartsWith(path, StringComparison.Ordinal));
            if (!isInPage)
            {
                continue;
            }

            var nameStart = path.Length == 0 ? 0 : path.Length + 1;
            var nameLength = menu.AsSpan(nameStart).IndexOf('/');
            var name = nameLength < 0 ? menu[nameStart..] : menu.Substring(nameStart, nameLength);
            if (name.Length > 0 && !HasPage(items, name))
            {
                items.Add(new DeveloperMenuItem(DeveloperMenuItemKind.Page, name, path.Length == 0 ? name : $"{path}/{name}", null));
            }
        }

        foreach (var command in commands)
        {
            if (command.Menu == path)
            {
                items.Add(new DeveloperMenuItem(DeveloperMenuItemKind.Command, command.Name, path, command));
            }
        }

        if (path.Length == 0)
        {
            items.Add(new DeveloperMenuItem(DeveloperMenuItemKind.Console, "Console", path, null));
        }
    }

    public int FormatValue(Span<char> destination, bool isFocused)
    {
        if (Command is not { } command)
        {
            destination[0] = '>';
            return 1;
        }

        var variable = command.Variable;
        if (variable == null)
        {
            var arguments = command.Usage.AsSpan(command.Name.Length).TrimStart();
            var length = Math.Min(arguments.Length, destination.Length);
            arguments[..length].CopyTo(destination);
            return length;
        }

        var isDecorated = isFocused && IsChangeable;
        var start = isDecorated ? 2 : 0;
        var valueDestination = destination[start..^2];
        if (!variable.TryFormat(valueDestination, out var written))
        {
            "...".CopyTo(valueDestination);
            written = 3;
        }

        if (!isDecorated)
        {
            return written;
        }

        "< ".CopyTo(destination);
        " >".CopyTo(destination[(start + written)..]);
        return start + written + 2;
    }

    public static double Step(
        CommandVariable variable,
        double value,
        int direction)
    {
        const double tolerance = 1e-6;
        var step = variable.Step;
        var steps = value / step;
        var nextSteps = direction > 0 ? Math.Floor(steps + tolerance) + 1 : Math.Ceiling(steps - tolerance) - 1;
        var next = nextSteps * step;
        if (!double.IsNaN(variable.Minimum))
        {
            next = Math.Max(next, variable.Minimum);
        }

        if (!double.IsNaN(variable.Maximum))
        {
            next = Math.Min(next, variable.Maximum);
        }

        return variable.IsInteger ? Math.Round(next) : Math.Round(next, 6);
    }

    public static string SetLine(Command command, double value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{command.Name} {value}");
    }

    private static bool HasPage(List<DeveloperMenuItem> items, string name)
    {
        foreach (var item in items)
        {
            if (item.Name == name)
            {
                return true;
            }
        }

        return false;
    }
}
