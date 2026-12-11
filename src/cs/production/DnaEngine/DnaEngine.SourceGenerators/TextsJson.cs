// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record TextsJsonEntry(
    string Key,
    string Value,
    TextsJsonPosition Position);

internal readonly record struct TextsJsonPosition(
    int Offset,
    int Length,
    int Line,
    int Column);

internal sealed record TextsJsonError(string Message, TextsJsonPosition Position);

internal sealed class TextsJson
{
    private readonly string _json;
    private int _index;
    private int _line;
    private int _lineStart;

    private TextsJson(string json)
    {
        _json = json;
        if (json.Length > 0 && json[0] == '﻿')
        {
            _index = 1;
            _lineStart = 1;
        }
    }

    public static IReadOnlyList<TextsJsonEntry> Read(string json, out TextsJsonError? error)
    {
        var reader = new TextsJson(json);
        var entries = new List<TextsJsonEntry>();
        error = reader.ReadObject(entries);
        return entries;
    }

    private TextsJsonError? ReadObject(List<TextsJsonEntry> entries)
    {
        SkipWhiteSpace();
        if (!IsAt('{'))
        {
            return Fail("A texts file is a JSON object, which starts with '{'.");
        }

        _index++;
        SkipWhiteSpace();
        if (IsAt('}'))
        {
            _index++;
            return CheckEnd();
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            SkipWhiteSpace();
            var keyPosition = Here(0);
            if (!IsAt('"'))
            {
                return Fail("Here comes the name of a text, in quotes.");
            }

            var keyError = ReadString(out var key);
            if (keyError != null)
            {
                return keyError;
            }

            keyPosition = keyPosition with { Length = _index - keyPosition.Offset };
            if (!keys.Add(key))
            {
                return new TextsJsonError($"There are two texts named '{key}'.", keyPosition);
            }

            SkipWhiteSpace();
            if (!IsAt(':'))
            {
                return Fail($"A ':' comes after the name '{key}', then its text.");
            }

            _index++;
            SkipWhiteSpace();
            if (IsAt('{') || IsAt('['))
            {
                return Fail($"'{key}' is a text, in quotes. Texts aren't nested: to group them, give them names with dots, such as \"menu.start\".");
            }

            if (!IsAt('"'))
            {
                return Fail($"'{key}' is a text, in quotes, even when it's a number.");
            }

            var valueError = ReadString(out var value);
            if (valueError != null)
            {
                return valueError;
            }

            entries.Add(new TextsJsonEntry(key, value, keyPosition));
            SkipWhiteSpace();
            if (IsAt(','))
            {
                _index++;
                continue;
            }

            if (IsAt('}'))
            {
                _index++;
                return CheckEnd();
            }

            return Fail("A ',' comes between texts, and a '}' after the last.");
        }
    }

    private TextsJsonError? CheckEnd()
    {
        SkipWhiteSpace();
        return _index < _json.Length ? Fail("The texts file goes on after its last '}'.") : null;
    }

    private TextsJsonError? ReadString(out string value)
    {
        value = string.Empty;
        _index++;
        var builder = new StringBuilder();
        while (_index < _json.Length)
        {
            var character = _json[_index];
            if (character == '"')
            {
                _index++;
                value = builder.ToString();
                return null;
            }

            if (character is '\n' or '\r')
            {
                return Fail("A text in quotes ends on the line it starts on: write a new line as \\n.");
            }

            if (character != '\\')
            {
                builder.Append(character);
                _index++;
                continue;
            }

            if (_index + 1 >= _json.Length)
            {
                break;
            }

            var escaped = _json[_index + 1];
            switch (escaped)
            {
                case '"':
                case '\\':
                case '/':
                    builder.Append(escaped);
                    break;
                case 'b':
                    builder.Append('\b');
                    break;
                case 'f':
                    builder.Append('\f');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'u':
                    var code = _index + 6 <= _json.Length ? ReadHexadecimal(_index + 2) : -1;
                    if (code < 0)
                    {
                        return Fail("A \\u comes with four hexadecimal digits, such as \\u00e9 for é.");
                    }

                    builder.Append((char)code);
                    _index += 4;
                    break;
                default:
                    return Fail($"\\{escaped} isn't a JSON escape: write a backslash as \\\\.");
            }

            _index += 2;
        }

        return Fail("A text in quotes has no closing quote.");
    }

    private int ReadHexadecimal(int start)
    {
        var code = 0;
        for (var i = start; i < start + 4; i++)
        {
            var character = _json[i];
            int digit = character switch
            {
                >= '0' and <= '9' => character - '0',
                >= 'a' and <= 'f' => character - 'a' + 10,
                >= 'A' and <= 'F' => character - 'A' + 10,
                _ => -1
            };
            if (digit < 0)
            {
                return -1;
            }

            code = (code * 16) + digit;
        }

        return code;
    }

    private void SkipWhiteSpace()
    {
        while (_index < _json.Length)
        {
            var character = _json[_index];
            if (character == '\n')
            {
                _line++;
                _lineStart = _index + 1;
            }
            else if (character is not (' ' or '\t' or '\r'))
            {
                return;
            }

            _index++;
        }
    }

    private bool IsAt(char character)
    {
        return _index < _json.Length && _json[_index] == character;
    }

    private TextsJsonPosition Here(int length)
    {
        return new TextsJsonPosition(_index, length, _line, _index - _lineStart);
    }

    private TextsJsonError Fail(string message)
    {
        return new TextsJsonError(message, Here(_index < _json.Length ? 1 : 0));
    }
}
