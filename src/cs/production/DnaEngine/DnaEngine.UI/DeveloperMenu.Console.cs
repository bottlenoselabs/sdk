// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Text;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

// The console: what the game logged, from the newest at the bottom, and a line to type a command in, which runs as Application.TryRunCommand
// runs it, so that it's logged with what it says. Up goes back to the lines that ran, and Tab completes a name or an argument
public sealed partial class DeveloperMenu
{
    private const int ConsolePanel = 2;

    // How much of the screen's height it takes, so that the game shows under it
    private const float ConsoleHeight = 0.5f;
    private const float MessageSpacing = 2;

    // A text for each message that's shown, made once, so that showing the messages makes no garbage. Message n has text n % LogTextCount,
    // so only a new message is laid out again
    private const int LogTextCount = 96;

    // The category of what's typed in the console, and what it says, as the application logs it
    private const string CommandCategory = "Command";

    private readonly GpuText?[] _logTexts = new GpuText?[LogTextCount];
    private readonly long[] _logTextNumbers = CreateLogTextNumbers();

    // The number of the message at the bottom, or -1 for the newest, as it changes
    private long _bottomMessage = -1;
    private int _shownMessageCount;
    private TimeSpan _caretTime;

    // Gives where the panel is, in points
    private RectangleF DescribeConsole(
        Vector2 screenSize,
        float scale,
        TimeSpan deltaTime)
    {
        _line.Refresh();
        _caretTime += deltaTime;
        var screenSizeInPoints = screenSize / scale;
        var height = MathF.Max(MathF.Floor((screenSizeInPoints.Y - (2 * Margin)) * ConsoleHeight), 160);
        var size = new Vector2(screenSizeInPoints.X - (2 * Margin), height);
        var innerSize = size - new Vector2(2 * PanelStyle.Padding);
        var logHeight = innerSize.Y - _lineHeight - _smallLineHeight - (2 * PanelStyle.Spacing);
        var position = new Vector2(Margin);
        _ui.Style = PanelStyle;
        _ui.BeginPanel(ConsolePanel, UIPlacement.OnScreen(position * scale, screenSize, scale), size);
        _ui.BeginBox(new Vector2(innerSize.X, logHeight), LogStyle, 0, UIAlignment.Start);
        DescribeLog(innerSize.X, logHeight);
        _ui.EndBox();
        DescribeTypedLine();
        _ui.Text(_line.Hint, SmallTextSize, _line.IsHintAProblem ? WarningColor : DimColor);
        _ui.EndPanel();
        return new RectangleF(position.X, position.Y, size.X, size.Y);
    }

    // From the bottom up, as many as fit. The top one can be cut off, at the panel's edge
    private void DescribeLog(float width, float height)
    {
        var history = _application.LogHistory;
        var addedCount = history.AddedCount;
        var oldest = addedCount - history.Count;
        var bottom = _bottomMessage < 0 ? addedCount - 1 : Math.Clamp(_bottomMessage, oldest, addedCount - 1);
        var top = height;
        var count = 0;
        for (var number = bottom; number >= oldest && top > 0 && count < LogTextCount - 1; number--)
        {
            if (!history.TryGet(number, out var message))
            {
                break;
            }

            var text = GetLogText(number, message, width);
            top -= text.Height;
            _ui.PlaceNextAt(new Vector2(0, top));
            _ui.Text(text, GetColor(message));
            top -= MessageSpacing;
            count++;
        }

        _shownMessageCount = count;
    }

    // What's typed, after a prompt, with the caret, which blinks
    private void DescribeTypedLine()
    {
        var text = _line.Text;
        var caret = _line.Caret;
        var isCaretShown = _caretTime.TotalSeconds % 1 < 0.6;
        _ui.BeginRow(0);
        _ui.Text("> ", color: AccentColor);
        _ui.Text(text[..caret]);
        _ui.Box(new Vector2(2, _lineHeight), isCaretShown ? CaretStyle : HiddenCaretStyle);
        _ui.Text(text[caret..]);
        _ui.EndRow();
    }

    // The message's text, which is only laid out again when the message at its place in the history changes
    private GpuText GetLogText(
        long number,
        in LogHistoryEntry message,
        float width)
    {
        var slot = (int)(number % LogTextCount);
        var text = _logTexts[slot] ??= CreateText(SmallTextSize);
        text.WrapWidth = width;
        if (_logTextNumbers[slot] == number)
        {
            return text;
        }

        _logTextNumbers[slot] = number;
        if (message.Category == CommandCategory)
        {
            text.SetString(message.Message);
        }
        else
        {
            // The last part of the logger's name, such as Application for bottlenoselabs.DnaEngine.Application
            var category = message.Category.AsSpan();
            category = category[(category.LastIndexOf('.') + 1)..];
            text.SetString($"{category}: {message.Message}");
        }

        return text;
    }

    private static Rgba32F GetColor(in LogHistoryEntry message)
    {
        return message.Level switch
        {
            LogLevel.Trace or LogLevel.Debug => DimColor,
            LogLevel.Warning => WarningColor,
            LogLevel.Error or LogLevel.Critical => ErrorColor,
            _ when message.Category == CommandCategory && message.Message.StartsWith("> ", StringComparison.Ordinal) => AccentColor,
            _ => TextColor
        };
    }

    private static long[] CreateLogTextNumbers()
    {
        var numbers = new long[LogTextCount];
        Array.Fill(numbers, -1);
        return numbers;
    }

    private void HandleConsoleKeyDown(in SDL_KeyboardEvent key)
    {
        _caretTime = TimeSpan.Zero;
        var modifiers = (KeyboardModifiers)key.mod.Data;
        var isWord = (modifiers & (KeyboardModifiers.Control | KeyboardModifiers.Alt)) != 0;

        // On macOS, Command and Left or Right go to the start or the end of the line
        var isLineEdge = (modifiers & KeyboardModifiers.Gui) != 0;
        switch (key.scancode)
        {
            case SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_KP_ENTER:
                RunLine();
                return;
            case SDL_Scancode.SDL_SCANCODE_ESCAPE:
                Back();
                return;
            case SDL_Scancode.SDL_SCANCODE_BACKSPACE:
                _line.DeleteBackward(isWord);
                return;
            case SDL_Scancode.SDL_SCANCODE_DELETE:
                _line.DeleteForward(isWord);
                return;
            case SDL_Scancode.SDL_SCANCODE_LEFT when isLineEdge:
            case SDL_Scancode.SDL_SCANCODE_HOME:
                _line.MoveCaretTo(isEnd: false);
                return;
            case SDL_Scancode.SDL_SCANCODE_RIGHT when isLineEdge:
            case SDL_Scancode.SDL_SCANCODE_END:
                _line.MoveCaretTo(isEnd: true);
                return;
            case SDL_Scancode.SDL_SCANCODE_LEFT:
                _line.MoveCaret(-1, isWord);
                return;
            case SDL_Scancode.SDL_SCANCODE_RIGHT:
                _line.MoveCaret(1, isWord);
                return;
            case SDL_Scancode.SDL_SCANCODE_UP:
                _line.ShowHistory(-1);
                return;
            case SDL_Scancode.SDL_SCANCODE_DOWN:
                _line.ShowHistory(1);
                return;
            case SDL_Scancode.SDL_SCANCODE_TAB:
                _line.Complete(isBackward: (modifiers & KeyboardModifiers.Shift) != 0);
                return;
            case SDL_Scancode.SDL_SCANCODE_PAGEUP:
                ScrollConsole(Math.Max(_shownMessageCount - 1, 1));
                return;
            case SDL_Scancode.SDL_SCANCODE_PAGEDOWN:
                ScrollConsole(-Math.Max(_shownMessageCount - 1, 1));
                return;
            default:
                HandleConsoleShortcut((KeyboardKey)key.key.Data, modifiers);
                return;
        }
    }

    // By the key that the keyboard's language has where the letter is: Ctrl+V or Command+V pastes, and Ctrl+A, Ctrl+E and Ctrl+U go to
    // the start, go to the end, and delete the line, as in terminals
    private void HandleConsoleShortcut(KeyboardKey key, KeyboardModifiers modifiers)
    {
        var isControl = (modifiers & KeyboardModifiers.Control) != 0;
        switch (key)
        {
            case KeyboardKey.V when isControl || (modifiers & KeyboardModifiers.Gui) != 0:
                _line.Insert(Clipboard.GetText());
                break;
            case KeyboardKey.A when isControl:
                _line.MoveCaretTo(isEnd: false);
                break;
            case KeyboardKey.E when isControl:
                _line.MoveCaretTo(isEnd: true);
                break;
            case KeyboardKey.U when isControl:
                _line.SetText(string.Empty);
                break;
            default:
                break;
        }
    }

    // A gamepad can't type, but it can run a line that a page put there, or one that ran before
    private void HandleConsoleGamepadButtonDown(SDL_GamepadButton button)
    {
        switch (button)
        {
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST:
                Back();
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH:
                RunLine();
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP:
                _line.ShowHistory(-1);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN:
                _line.ShowHistory(1);
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER:
                ScrollConsole(Math.Max(_shownMessageCount - 1, 1));
                break;
            case SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER:
                ScrollConsole(-Math.Max(_shownMessageCount - 1, 1));
                break;
            default:
                break;
        }
    }

    // The history is shown from its newest message again, which the line and what it says are
    private void RunLine()
    {
        var line = _line.Submit();
        if (line.Length > 0)
        {
            _ = _application.TryRunCommand(line, out _);
        }

        _bottomMessage = -1;
    }

    // By messages: up to older ones, or down to newer ones. At the newest, it stays there as messages are added
    private void ScrollConsole(int messages)
    {
        var history = _application.LogHistory;
        var newest = history.AddedCount - 1;
        var oldest = history.AddedCount - history.Count;
        var bottom = _bottomMessage < 0 ? newest : _bottomMessage;
        bottom = Math.Clamp(bottom - messages, oldest, Math.Max(newest, oldest));
        _bottomMessage = bottom >= newest ? -1 : bottom;
    }

    private void ShowConsole(string? line)
    {
        if (!IsConsoleOpen)
        {
            _pages.Add(new OpenPage(_pages[^1].Path, true));
        }

        if (line != null)
        {
            _line.SetText(line);
        }

        _bottomMessage = -1;
        _caretTime = TimeSpan.Zero;
    }
}
