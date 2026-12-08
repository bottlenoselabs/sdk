// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine.UI;

// What's on a page of the developer menu: a page in it, a command, or the console
internal enum DeveloperMenuItemKind
{
    Page,
    Command,
    Console
}

// A line of a page of the developer menu. A page's path is its name, after those of the pages it's in, with a / between them
internal readonly record struct DeveloperMenuItem(
    DeveloperMenuItemKind Kind,
    string Name,
    string Path,
    Command? Command)
{
    // Whether Left and Right change it: a number, a choice, or true or false, that can be set
    public bool IsChangeable => Command?.Variable is { IsReadOnly: false, Kind: not CommandVariableKind.Text };

    // Whether what it shows after its name is only to read, which it shows dimmer: a value that can't be set, or a command's arguments
    public bool IsValueDim => Command is { } command && (command.Variable == null || command.Variable.IsReadOnly);

    // The pages of a page, in the order of their first commands, then its commands, in the order they were added; the first page, "", has
    // the console last. Commands without a page are only in the console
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

    // What it shows after its name, without garbage: a variable's value, with < and > around it when it has the focus and they change it;
    // how a command's arguments are written; or > for a page or the console. Gives the length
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

    // The number a step up or down from a value: the next one on the steps, from 0, in that direction, inside the variable's range
    public static double Step(
        CommandVariable variable,
        double value,
        int direction)
    {
        // So that a value that's on a step, but not quite, such as 0.30000000000000004, is on it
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

        // Without the bits that a step such as 0.1 leaves, so it's shown as 0.3
        return variable.IsInteger ? Math.Round(next) : Math.Round(next, 6);
    }

    // The line that sets a variable to a value, as the console would run it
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
