// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text;
using bottlenoselabs.DnaEngine.Text;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

// The pages: a line for each page in a page, and for each command, with a variable's value as it is now. Enter runs a command, turns a
// variable on or off, goes to its next choice, or types a number in the console, and Left and Right change a number or a choice
public sealed partial class DeveloperMenu
{
    private const int MenuPanel = 1;
    private const float MenuWidth = 560;
    private const float LinePadding = 4;
    private const float LineSpacing = 2;

    // Where a line's value starts, from its left
    private const float ValueX = 300;

    private const string Title = "Developer menu";
    private const string MenuKeys = "Enter  run     Left Right  change     Esc  back";
    private const string ConsoleDescription = "What the game logged, and a line to type any command in";

    private readonly List<DeveloperMenuItem> _items = [];
    private readonly char[] _value = new char[96];
    private readonly GpuText _descriptionText;
    private readonly GpuText _keysText;
    private readonly GpuText _lastLineText;
    private readonly GpuText _lastOutputText;
    private string? _itemsPath;
    private int _itemsVersion = -1;
    private string _title = Title;
    private int _shownLineCount = 1;
    private bool _hasLast;
    private bool _isLastRun;

    // Gives where the panel is, in points
    private RectangleF DescribeMenu(Vector2 screenSize, float scale)
    {
        RefreshItems();
        var page = _pages[^1];
        var innerWidth = MenuWidth - (2 * PanelStyle.Padding);

        // Under the lines: what the one with the focus does, and the last command that the menu ran
        SetDescription(page);
        _descriptionText.WrapWidth = innerWidth;
        _keysText.WrapWidth = innerWidth;
        _lastLineText.WrapWidth = innerWidth;
        _lastOutputText.WrapWidth = innerWidth;
        var spacing = PanelStyle.Spacing;
        var footerHeight = 1 + spacing + _descriptionText.Height + spacing + _keysText.Height;
        if (_hasLast)
        {
            footerHeight += _lastLineText.Height + spacing;
            footerHeight += _lastOutputText.String.IsEmpty ? 0 : _lastOutputText.Height + spacing;
        }

        // As many lines as fit on the screen, with the one that has the focus
        var lineHeight = _lineHeight + (2 * LinePadding);
        var fixedHeight = (2 * PanelStyle.Padding) + _lineHeight + spacing + spacing + footerHeight;
        var heightForLines = (screenSize.Y / scale) - (2 * Margin) - fixedHeight;
        var fittingCount = (int)MathF.Floor((heightForLines + LineSpacing) / (lineHeight + LineSpacing));
        _shownLineCount = Math.Clamp(fittingCount, 1, _items.Count);
        KeepFocusShown(page);

        var first = page.FirstShownIndex;
        var linesHeight = (_shownLineCount * lineHeight) + ((_shownLineCount - 1) * LineSpacing);
        var size = new Vector2(MenuWidth, fixedHeight + linesHeight);
        var position = new Vector2(Margin);
        _ui.Style = PanelStyle;
        _ui.BeginPanel(MenuPanel, UIPlacement.OnScreen(position * scale, screenSize, scale), size);
        if (_shownLineCount < _items.Count)
        {
            _ui.Text($"{_title}   {first + 1}-{first + _shownLineCount} of {_items.Count}", color: DimColor);
        }
        else
        {
            _ui.Text(_title, color: DimColor);
        }

        _ui.Style = LineStyle;
        _ui.BeginColumn(LineSpacing);
        var pressedIndex = -1;
        for (var i = first; i < first + _shownLineCount; i++)
        {
            if (DescribeLine(page, i, innerWidth))
            {
                pressedIndex = i;
            }
        }

        _ui.EndColumn();
        _ui.Style = PanelStyle;
        _ui.Box(new Vector2(innerWidth, 1));
        _ui.Text(_descriptionText, DimColor);
        if (_hasLast)
        {
            _ui.Text(_lastLineText, AccentColor);
            if (!_lastOutputText.String.IsEmpty)
            {
                _ui.Text(_lastOutputText, _isLastRun ? TextColor : WarningColor);
            }
        }

        _ui.Text(_keysText, DimColor);
        _ui.EndPanel();

        // After the panel, since it can show another page
        if (pressedIndex >= 0)
        {
            Press(_items[pressedIndex]);
        }

        return new RectangleF(position.X, position.Y, size.X, size.Y);
    }

    // A button, with the name at its left, and the value or what else there is to know at the same place in each line
    private bool DescribeLine(
        OpenPage page,
        int index,
        float innerWidth)
    {
        var item = _items[index];
        _ui.BeginButton(index + 1, new Vector2(innerWidth, 0), alignment: UIAlignment.Start);
        _ui.Text(item.Name);
        var length = item.FormatValue(_value, index == page.FocusedIndex);
        if (length > 0)
        {
            _ui.PlaceNextAt(new Vector2(ValueX, 0));
            _ui.Text(_value.AsSpan(0, length), color: item.IsValueDim ? DimColor : AccentColor);
        }

        var isPressed = _ui.EndButton(out var isFocused);
        if (isFocused)
        {
            page.FocusedIndex = index;
        }

        return isPressed;
    }

    private void SetDescription(OpenPage page)
    {
        if (page.FocusedIndex >= _items.Count)
        {
            _descriptionText.SetString(string.Empty);
            return;
        }

        var item = _items[page.FocusedIndex];
        switch (item.Kind)
        {
            case DeveloperMenuItemKind.Page:
                var count = CountCommands(item.Path);
                _descriptionText.SetString($"{count} {(count == 1 ? "command" : "commands")}");
                break;
            case DeveloperMenuItemKind.Console:
                _descriptionText.SetString(ConsoleDescription);
                break;
            case DeveloperMenuItemKind.Command:
            default:
                _descriptionText.SetString(item.Command!.Description);
                break;
        }
    }

    private int CountCommands(string path)
    {
        var count = 0;
        foreach (var command in _application.Commands)
        {
            var menu = command.Menu;
            if (menu != null && menu.StartsWith(path, StringComparison.Ordinal) && (menu.Length == path.Length || menu[path.Length] == '/'))
            {
                count++;
            }
        }

        return count;
    }

    // The lines of the page that's shown, again when it or the commands change. A page whose commands are gone is closed
    private void RefreshItems()
    {
        var commands = _application.Commands;
        var page = _pages[^1];
        if (_itemsPath == page.Path && _itemsVersion == commands.Version)
        {
            return;
        }

        DeveloperMenuItem.GetItems(commands, page.Path, _items);
        if (_items.Count == 0)
        {
            _pages.RemoveRange(1, _pages.Count - 1);
            page = _pages[0];
            DeveloperMenuItem.GetItems(commands, page.Path, _items);
            FocusPage();
        }

        _itemsPath = page.Path;
        _itemsVersion = commands.Version;
        _title = page.Path.Length == 0 ? Title : $"{Title} / {page.Path.Replace("/", " / ", StringComparison.Ordinal)}";
    }

    // With the lines before and after the one that has the focus, when they're there, so that the focus can move to them
    private void KeepFocusShown(OpenPage page)
    {
        var count = _shownLineCount;
        var focused = Math.Clamp(page.FocusedIndex, 0, _items.Count - 1);
        var margin = count >= 3 ? 1 : 0;
        var first = page.FirstShownIndex;
        if (focused - margin < first)
        {
            first = focused - margin;
        }

        if (focused + margin > first + count - 1)
        {
            first = focused + margin - count + 1;
        }

        page.FocusedIndex = focused;
        page.FirstShownIndex = Math.Clamp(first, 0, _items.Count - count);
    }

    // The mouse's wheel: the lines move, and the focus with them if it's no longer shown
    private void ScrollMenu(int lines)
    {
        var page = _pages[^1];
        var count = _shownLineCount;
        var first = Math.Clamp(page.FirstShownIndex + lines, 0, Math.Max(_items.Count - count, 0));
        var margin = count >= 3 ? 1 : 0;
        var lowest = first + (first > 0 ? margin : 0);
        var highest = first + count - 1 - (first + count < _items.Count ? margin : 0);
        page.FirstShownIndex = first;
        page.FocusedIndex = Math.Clamp(page.FocusedIndex, lowest, Math.Max(highest, lowest));
        FocusPage();
    }

    private void MoveFocus(int lines)
    {
        var page = _pages[^1];
        page.FocusedIndex = Math.Clamp(page.FocusedIndex + lines, 0, Math.Max(_items.Count - 1, 0));
        FocusPage();
    }

    private void HandleMenuKeyDown(in SDL_Event e)
    {
        var key = e.key;
        switch (key.scancode)
        {
            case SDL_Scancode.SDL_SCANCODE_ESCAPE or SDL_Scancode.SDL_SCANCODE_BACKSPACE when !key.repeat:
                Back();
                break;
            case SDL_Scancode.SDL_SCANCODE_LEFT:
                if (!TryChangeFocused(-1) && !key.repeat && _pages.Count > 1)
                {
                    Back();
                }

                break;
            case SDL_Scancode.SDL_SCANCODE_RIGHT:
                if (!TryChangeFocused(1) && !key.repeat)
                {
                    TryOpenFocused();
                }

                break;
            case SDL_Scancode.SDL_SCANCODE_PAGEUP:
                MoveFocus(1 - _shownLineCount);
                break;
            case SDL_Scancode.SDL_SCANCODE_PAGEDOWN:
                MoveFocus(_shownLineCount - 1);
                break;
            case SDL_Scancode.SDL_SCANCODE_HOME:
                MoveFocus(-_items.Count);
                break;
            case SDL_Scancode.SDL_SCANCODE_END:
                MoveFocus(_items.Count);
                break;
            default:
                // Up and Down move the focus, and Enter and Space press
                _ui.HandleEvent(e);
                break;
        }
    }

    private void HandleMenuGamepadButtonDown(in SDL_Event e, SDL_GamepadButton button)
    {
        switch (button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST:
                Back();
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT:
                if (!TryChangeFocused(-1) && _pages.Count > 1)
                {
                    Back();
                }

                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT:
                if (!TryChangeFocused(1))
                {
                    TryOpenFocused();
                }

                break;
            default:
                // Up and down move the focus, and the south button presses
                _ui.HandleEvent(e);
                break;
        }
    }

    private void Press(in DeveloperMenuItem item)
    {
        if (item.Command is not { } command)
        {
            Open(item);
            return;
        }

        var variable = command.Variable;
        if (variable == null)
        {
            // Its arguments are typed in the console
            if (command.RequiredParameterCount > 0)
            {
                OpenConsole($"{command.Name} ");
            }
            else
            {
                Run(command.Name);
            }

            return;
        }

        // Its name alone says its value
        if (variable.IsReadOnly)
        {
            Run(command.Name);
            return;
        }

        if (variable.Kind is CommandVariableKind.Boolean or CommandVariableKind.Choice && TryChange(command, 1))
        {
            return;
        }

        // A number or a text is typed, from what it is now. Left and Right change a number a step at a time
        var length = variable.TryFormat(_value, out var written) ? written : 0;
        OpenConsole($"{command.Name} {Quote(_value.AsSpan(0, length))}");
    }

    private void TryOpenFocused()
    {
        var page = _pages[^1];
        if (page.FocusedIndex < _items.Count && _items[page.FocusedIndex].Command == null)
        {
            Open(_items[page.FocusedIndex]);
        }
    }

    private void Open(in DeveloperMenuItem item)
    {
        if (item.Kind == DeveloperMenuItemKind.Console)
        {
            OpenConsole();
            return;
        }

        _pages.Add(new OpenPage(item.Path, false));
        FocusPage();
    }

    private bool TryChangeFocused(int direction)
    {
        var page = _pages[^1];
        return page.FocusedIndex < _items.Count && _items[page.FocusedIndex].Command is { } command && TryChange(command, direction);
    }

    // With the command, as if it was typed, so that it's logged
    private bool TryChange(Command command, int direction)
    {
        var variable = command.Variable;
        if (variable == null || variable.IsReadOnly)
        {
            return false;
        }

        switch (variable.Kind)
        {
            case CommandVariableKind.Boolean:
                Run(variable.GetBoolean() ? $"{command.Name} false" : $"{command.Name} true");
                return true;
            case CommandVariableKind.Number:
                Run(DeveloperMenuItem.SetLine(command, DeveloperMenuItem.Step(variable, variable.GetNumber(), direction)));
                return true;
            case CommandVariableKind.Choice when variable.Choices.Length > 0:
                var count = variable.Choices.Length;
                var index = variable.GetChoice();
                var next = index < 0 ? (direction > 0 ? 0 : count - 1) : (index + direction + count) % count;
                Run($"{command.Name} {variable.Choices[next]}");
                return true;
            case CommandVariableKind.Text:
            default:
                return false;
        }
    }

    private void Run(string line)
    {
        _isLastRun = _application.TryRunCommand(line, out var output);
        _lastLineText.SetString($"> {line}");
        _lastOutputText.SetString(output);
        _hasLast = true;
    }

    // The page's line with the focus gets it, as it had when the page was shown before
    private void FocusPage()
    {
        if (!IsConsoleOpen)
        {
            _ui.Focus(MenuPanel, _pages[^1].FocusedIndex + 1);
        }
    }

    // One argument, as the console splits a line: in quotes if it's empty or has spaces or quotes, with a \ before a quote or a \ in it
    private static string Quote(ReadOnlySpan<char> argument)
    {
        var isPlain = !argument.IsEmpty;
        foreach (var character in argument)
        {
            isPlain &= !char.IsWhiteSpace(character) && character is not ('"' or '\\');
        }

        if (isPlain)
        {
            return argument.ToString();
        }

        var quoted = new StringBuilder(argument.Length + 2).Append('"');
        foreach (var character in argument)
        {
            if (character is '"' or '\\')
            {
                quoted.Append('\\');
            }

            quoted.Append(character);
        }

        return quoted.Append('"').ToString();
    }
}
