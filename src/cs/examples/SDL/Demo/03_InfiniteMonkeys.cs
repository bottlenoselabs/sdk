// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/demo/03-infinite-monkeys of SDL: see README.md
using System.Globalization;
using System.Text;
using bottlenoselabs.DnaEngine;
using Microsoft.Extensions.Logging;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Demo;

/// <summary>
///     Monkeys that hit random keys until they've typed a text. Add <c>--monkeys</c> and a number for more or fewer of them, and the path of a
///     text file for another text.
/// </summary>
internal sealed partial class InfiniteMonkeys(Game game) : RendererExample(game)
{
    private const int CharacterSize = Renderer2D.DebugTextCharacterSize;

    // The rows below the text
    private const int OtherRowsCount = 4;

    // From the first letter to the last button before caps lock. It has all that type something, and a few others
    private const KeyboardButton FirstButton = KeyboardButton.A;
    private const KeyboardButton LastButton = KeyboardButton.Slash;

    private const string DefaultText =
        """
        Jabberwocky, by Lewis Carroll

        'Twas brillig, and the slithy toves
              Did gyre and gimble in the wabe:
        All mimsy were the borogoves,
              And the mome raths outgrabe.

        "Beware the Jabberwock, my son!
              The jaws that bite, the claws that catch!
        Beware the Jubjub bird, and shun
              The frumious Bandersnatch!"

        He took his vorpal sword in hand;
              Long time the manxome foe he sought-
        So rested he by the Tumtum tree
              And stood awhile in thought.

        And, as in uffish thought he stood,
              The Jabberwock, with eyes of flame,
        Came whiffling through the tulgey wood,
              And burbled as it came!

        One, two! One, two! And through and through
              The vorpal blade went snicker-snack!
        He left it dead, and with its head
              He went galumphing back.

        "And hast thou slain the Jabberwock?
              Come to my arms, my beamish boy!
        O frabjous day! Callooh! Callay!"
              He chortled in his joy.

        'Twas brillig, and the slithy toves
              Did gyre and gimble in the wabe:
        All mimsy were the borogoves,
              And the mome raths outgrabe.

        """;

    private int _monkeysCount = 100;
    private byte[] _text = [];
    private int _typedLength;
    private TimeSpan? _endTime;
    private Size _windowSize;
    private int _columnsCount;

    // The last rows of what's typed. When it's full, the next row takes the place of the oldest one
    private List<Rune>[] _rows = [];
    private int _row;

    // The last character that each monkey got right. If there are many monkeys, several share a place
    private Rune[] _monkeyCharacters = [];

    public override bool TryStart()
    {
        // As many rows and columns as the window has room for
        Renderer.SetLogicalSize(0, 0, LogicalPresentation.Disabled);

        var arguments = Game.Arguments;
        if (arguments is ["--monkeys", ..])
        {
            if (arguments.Length < 2 || !int.TryParse(arguments[1], CultureInfo.InvariantCulture, out _monkeysCount))
            {
                LogUsage(Game.Logger);
                return false;
            }

            arguments = arguments[2..];
        }

        if (arguments.Length == 0)
        {
            // Git can have changed the ends of the lines in this file
            _text = Encoding.UTF8.GetBytes(DefaultText.ReplaceLineEndings("\n"));
            return true;
        }

        if (!Game.FileSystem.TryLoadFile(Path.GetFullPath(arguments[0]), out var file))
        {
            return false;
        }

        using (file)
        {
            _text = file.Bytes.ToArray();
            return true;
        }
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        if (Game.Window.SizeInPixels != _windowSize)
        {
            _windowSize = Game.Window.SizeInPixels;
            ClearRows();
        }

        for (var monkey = 0; monkey < _monkeysCount && TryFindNextCharacter(out var character); monkey++)
        {
            // All monkeys try the same character, until one gets it right
            if (HitRandomKey() != (KeyboardKey)character.Value)
            {
                continue;
            }

            TypeNextCharacter();
            if (_monkeyCharacters.Length > 0)
            {
                _monkeyCharacters[monkey % _monkeyCharacters.Length] = character;
            }
        }

        if (_typedLength == _text.Length)
        {
            _endTime ??= Time;
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        var y = 0;
        if (_rows.Length > 0)
        {
            Renderer.DrawColor = Rgba8U.White;
            var firstRow = Math.Max(_row - _rows.Length + 1, 0);
            for (var i = 0; i < _rows.Length; i++)
            {
                DrawRow(_rows[(firstRow + i) % _rows.Length], i);
            }

            var time = _endTime ?? Time;
            DrawRow($"Monkeys: {_monkeysCount} - {(int)time.TotalHours}H:{time.Minutes}M:{time.Seconds}S", _rows.Length + 1);
            DrawRow(_monkeyCharacters, _rows.Length + 2);
            y = (_rows.Length + 3) * CharacterSize;
        }

        // How much is done
        Renderer.DrawColor = new Rgba8U(0, 255, 0, 255);
        var progress = _text.Length == 0 ? 0 : (float)_typedLength / _text.Length;
        Renderer.RenderRectangleFill(new RectangleF(0, y, progress * _columnsCount * CharacterSize, CharacterSize));
        Renderer.Present();
    }

    private void ClearRows()
    {
        var rowsCount = Math.Max((_windowSize.Height / CharacterSize) - OtherRowsCount, 0);
        _columnsCount = _windowSize.Width / CharacterSize;
        _row = 0;
        _rows = new List<Rune>[_columnsCount > 0 ? rowsCount : 0];
        for (var i = 0; i < _rows.Length; i++)
        {
            _rows[i] = [];
        }

        _monkeyCharacters = new Rune[_rows.Length > 0 ? _columnsCount : 0];
        Array.Fill(_monkeyCharacters, new Rune(' '));
    }

    // Returns false if the text is done
    private bool TryFindNextCharacter(out Rune character)
    {
        while (_typedLength < _text.Length)
        {
            _ = Rune.DecodeFromUtf8(_text.AsSpan(_typedLength), out character, out _);
            if (CanMonkeyType(character))
            {
                return true;
            }

            // The monkeys get this one for free
            TypeNextCharacter();
        }

        character = default;
        return false;
    }

    private static bool CanMonkeyType(Rune character)
    {
        // Monkeys can hold shift, but nothing else
        return Keyboard.TryGetButton((KeyboardKey)character.Value, out var button, out var modifiers) &&
               button is >= FirstButton and <= LastButton &&
               (modifiers & ~KeyboardModifiers.Shift) == KeyboardModifiers.None;
    }

    private static KeyboardKey HitRandomKey()
    {
        var button = FirstButton + SDL_rand(LastButton - FirstButton + 1);
        var modifiers = SDL_rand(2) == 0 ? KeyboardModifiers.None : KeyboardModifiers.Shift;
        return Keyboard.GetKey(button, modifiers);
    }

    private void TypeNextCharacter()
    {
        _ = Rune.DecodeFromUtf8(_text.AsSpan(_typedLength), out var character, out var length);
        _typedLength += length;
        if (_rows.Length == 0)
        {
            return;
        }

        var row = _rows[_row % _rows.Length];
        var isEndOfLine = character.Value == '\n';
        if (!isEndOfLine)
        {
            row.Add(character);
        }

        if (isEndOfLine || row.Count == _columnsCount)
        {
            _row++;
            _rows[_row % _rows.Length].Clear();
        }
    }

    private void DrawRow(IEnumerable<Rune> characters, int row)
    {
        DrawRow(string.Concat(characters), row);
    }

    private void DrawRow(string text, int row)
    {
        Renderer.RenderDebugText(text, 0, row * CharacterSize);
    }

    [LoggerMessage(LogLevel.Error, "Usage: InfiniteMonkeys [--monkeys N] [file.txt]")]
    private static partial void LogUsage(ILogger logger);
}
