// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed class TextTail(int maximumLineCount, int maximumLineLength)
{
    private readonly Lock _lock = new();
    private readonly Queue<string> _lines = new();
    private readonly StringBuilder _line = new();
    private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
    private readonly char[] _characters = new char[1024];

    public void Add(ReadOnlySpan<byte> bytes)
    {
        lock (_lock)
        {
            while (!bytes.IsEmpty)
            {
                _decoder.Convert(bytes, _characters, flush: false, out var bytesUsed, out var charactersUsed, out _);
                bytes = bytes[bytesUsed..];
                AddCharacters(_characters.AsSpan(0, charactersUsed));
                if (bytesUsed == 0)
                {
                    break;
                }
            }
        }
    }

    public IReadOnlyList<string> GetLines()
    {
        lock (_lock)
        {
            var lines = new List<string>(_lines);
            if (_line.Length > 0)
            {
                lines.Add(_line.ToString());
            }

            return lines;
        }
    }

    private void AddCharacters(ReadOnlySpan<char> characters)
    {
        foreach (var character in characters)
        {
            if (character == '\n')
            {
                EndLine();
            }
            else if (character != '\r' && _line.Length < maximumLineLength)
            {
                _ = _line.Append(character);
            }
        }
    }

    private void EndLine()
    {
        _lines.Enqueue(_line.ToString());
        _ = _line.Clear();
        while (_lines.Count > maximumLineCount)
        {
            _ = _lines.Dequeue();
        }
    }
}
