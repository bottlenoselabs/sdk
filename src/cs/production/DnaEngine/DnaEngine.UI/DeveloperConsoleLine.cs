// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.UI;

// The line that's typed in the developer menu's console: editing it, going back to the lines that ran before, and completing a command's
// name or an argument with Tab. What's under the line, the hint, changes only when the line does, so drawing it each frame makes no garbage
internal sealed class DeveloperConsoleLine
{
    // How many lines that ran are kept, and how many candidates the hint shows
    private const int HistoryCapacity = 100;
    private const int ShownCandidateCount = 12;

    private const string EmptyHint = "Enter runs a command, Tab completes it, and Up goes back to those that ran. help lists them.";

    private readonly Commands _commands;
    private readonly List<string> _history = [];
    private readonly List<string> _candidates = [];
    private char[] _characters = new char[64];
    private int _length;

    // Which line of the history is shown, or the history's count for the one that's typed, which is kept while the others are shown
    private int _historyIndex;
    private string _typed = string.Empty;

    // Tab completes the word from where it starts, first as far as all the candidates go, then to each of them in turn
    private bool _isCompleting;
    private int _completionIndex = -1;
    private int _completionStart;
    private int _commandsVersion = -1;

    public DeveloperConsoleLine(Commands commands)
    {
        _commands = commands;
        UpdateHint();
    }

    /// <summary>
    ///     Gets what's typed.
    /// </summary>
    public ReadOnlySpan<char> Text => _characters.AsSpan(0, _length);

    /// <summary>
    ///     Gets where the caret is: before the character at this index.
    /// </summary>
    public int Caret { get; private set; }

    /// <summary>
    ///     Gets what's under the line: the candidates of Tab, or how the command that's typed is written and what it does.
    /// </summary>
    public string Hint { get; private set; } = EmptyHint;

    /// <summary>
    ///     Gets a value indicating whether the hint says why the line can't run, such as a command that isn't there.
    /// </summary>
    public bool IsHintAProblem { get; private set; }

    /// <summary>
    ///     Gets the lines that ran, from the oldest.
    /// </summary>
    public IReadOnlyList<string> History => _history;

    /// <summary>
    ///     Changes what's typed, with the caret at its end.
    /// </summary>
    /// <param name="text">What's typed now.</param>
    public void SetText(ReadOnlySpan<char> text)
    {
        _length = 0;
        Caret = 0;
        InsertCharacters(text);
        Changed();
    }

    /// <summary>
    ///     Types at the caret. Lines end where a new line or a tab is, as only one line is typed.
    /// </summary>
    /// <param name="text">What's typed, such as what the keyboard wrote, or what's pasted.</param>
    public void Insert(ReadOnlySpan<char> text)
    {
        var end = text.IndexOfAny('\r', '\n');
        InsertCharacters(end < 0 ? text : text[..end]);
        Changed();
    }

    /// <summary>
    ///     Deletes what's before the caret: a character, or a word.
    /// </summary>
    /// <param name="isWord">Whether to delete the word, and the spaces after it.</param>
    public void DeleteBackward(bool isWord)
    {
        var start = isWord ? FindWordBefore(Caret) : PreviousCharacter(Caret);
        Delete(start, Caret);
    }

    /// <summary>
    ///     Deletes what's after the caret: a character, or a word.
    /// </summary>
    /// <param name="isWord">Whether to delete the spaces and the word after the caret.</param>
    public void DeleteForward(bool isWord)
    {
        var end = isWord ? FindWordAfter(Caret) : NextCharacter(Caret);
        Delete(Caret, end);
    }

    /// <summary>
    ///     Moves the caret by a character or a word.
    /// </summary>
    /// <param name="direction">-1 to the left, 1 to the right.</param>
    /// <param name="isWord">Whether to move by a word.</param>
    public void MoveCaret(int direction, bool isWord)
    {
        Caret = direction < 0
            ? isWord ? FindWordBefore(Caret) : PreviousCharacter(Caret)
            : isWord ? FindWordAfter(Caret) : NextCharacter(Caret);
        StopCompleting();
    }

    /// <summary>
    ///     Moves the caret to the start or the end of the line.
    /// </summary>
    /// <param name="isEnd">Whether to the end.</param>
    public void MoveCaretTo(bool isEnd)
    {
        Caret = isEnd ? _length : 0;
        StopCompleting();
    }

    /// <summary>
    ///     Shows the line that ran before the one that's shown, or after it, from the history. After the newest is what was typed.
    /// </summary>
    /// <param name="direction">-1 for an older one, 1 for a newer one.</param>
    public void ShowHistory(int direction)
    {
        var index = Math.Clamp(_historyIndex + direction, 0, _history.Count);
        if (index == _historyIndex)
        {
            return;
        }

        if (_historyIndex == _history.Count)
        {
            _typed = Text.ToString();
        }

        _historyIndex = index;
        var text = index == _history.Count ? _typed : _history[index];
        _length = 0;
        Caret = 0;
        InsertCharacters(text);
        Changed(isHistoryKept: true);
    }

    /// <summary>
    ///     Takes the line to run it: it's added to the history, unless it's the same as the newest there, and the line is empty after.
    /// </summary>
    /// <returns>The line, or an empty string if nothing but spaces is typed.</returns>
    public string Submit()
    {
        var line = Text.Trim().ToString();
        if (line.Length > 0 && (_history.Count == 0 || _history[^1] != line))
        {
            if (_history.Count == HistoryCapacity)
            {
                _history.RemoveAt(0);
            }

            _history.Add(line);
        }

        _typed = string.Empty;
        _historyIndex = _history.Count;
        _length = 0;
        Caret = 0;
        Changed();
        return line;
    }

    /// <summary>
    ///     Completes the word at the caret, such as a command's name, or an argument that can only be a few things, such as an enum's
    ///     names. The first time, it goes as far as all the candidates go; then each time to the next of them, or the one before.
    /// </summary>
    /// <param name="isBackward">Whether to go to the candidate before, as Shift+Tab does.</param>
    /// <returns><c>true</c> if there was something to complete; otherwise, <c>false</c>.</returns>
    public bool Complete(bool isBackward)
    {
        if (_isCompleting && _candidates.Count > 0)
        {
            _completionIndex = _completionIndex < 0
                ? isBackward ? _candidates.Count - 1 : 0
                : (_completionIndex + (isBackward ? _candidates.Count - 1 : 1)) % _candidates.Count;
            ReplaceWord(_candidates[_completionIndex]);
            return true;
        }

        var word = FindWord(Text, Caret);
        _candidates.Clear();
        if (word.IsQuoted)
        {
            return false;
        }

        var prefix = Text[word.Start..Caret];
        if (word.Index == 0)
        {
            AddCommandNames(prefix);
        }
        else if (_commands.TryGet(FirstWord(Text), out var command) && word.Index <= command.Parameters.Length)
        {
            foreach (var choice in command.Parameters[word.Index - 1].Choices)
            {
                if (choice.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    _candidates.Add(choice);
                }
            }
        }

        if (_candidates.Count == 0)
        {
            return false;
        }

        _completionStart = word.Start;
        if (_candidates.Count == 1)
        {
            // Done: what's typed next is the next word
            ReplaceWord(_candidates[0]);
            if (Caret == _length || _characters[Caret] != ' ')
            {
                InsertCharacters(" ");
            }

            _candidates.Clear();
            Changed();
            return true;
        }

        var commonLength = CommonPrefixLength(_candidates);
        _isCompleting = true;
        _completionIndex = -1;
        if (commonLength > prefix.Length)
        {
            ReplaceWord(_candidates[0].AsSpan(0, commonLength));
        }
        else
        {
            _completionIndex = isBackward ? _candidates.Count - 1 : 0;
            ReplaceWord(_candidates[_completionIndex]);
        }

        return true;
    }

    /// <summary>
    ///     Updates the hint if the commands changed, such as when one is added.
    /// </summary>
    public void Refresh()
    {
        if (_commandsVersion != _commands.Version)
        {
            UpdateHint();
        }
    }

    // Where the word at the caret starts, and how many words are before it, as Commands splits a line into words: between spaces, or
    // between quotes with what's in them
    internal static (int Start, int Index, bool IsQuoted) FindWord(ReadOnlySpan<char> text, int caret)
    {
        var index = 0;
        var start = caret;
        var isInWord = false;
        var isQuoted = false;
        for (var i = 0; i < caret; i++)
        {
            var character = text[i];
            if (isQuoted)
            {
                if (character == '\\' && i + 1 < caret && text[i + 1] is '"' or '\\')
                {
                    i++;
                }
                else if (character == '"')
                {
                    isQuoted = false;
                }
            }
            else if (char.IsWhiteSpace(character))
            {
                if (isInWord)
                {
                    isInWord = false;
                    index++;
                }
            }
            else if (!isInWord)
            {
                isInWord = true;
                start = i;
                isQuoted = character == '"';
            }
        }

        if (!isInWord)
        {
            start = caret;
        }

        return (start, index, isInWord && text[start] == '"');
    }

    internal static ReadOnlySpan<char> FirstWord(ReadOnlySpan<char> text)
    {
        var trimmed = text.TrimStart();
        var end = trimmed.IndexOfAny(' ', '\t');
        return end < 0 ? trimmed : trimmed[..end];
    }

    private static int CommonPrefixLength(List<string> candidates)
    {
        var length = candidates[0].Length;
        for (var i = 1; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            length = Math.Min(length, candidate.Length);
            for (var j = 0; j < length; j++)
            {
                if (char.ToLowerInvariant(candidate[j]) != char.ToLowerInvariant(candidates[0][j]))
                {
                    length = j;
                    break;
                }
            }
        }

        return length;
    }

    private void AddCommandNames(ReadOnlySpan<char> prefix)
    {
        foreach (var command in _commands)
        {
            if (command.Name.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                _candidates.Add(command.Name);
            }
        }

        _candidates.Sort(StringComparer.OrdinalIgnoreCase);
    }

    private void ReplaceWord(ReadOnlySpan<char> word)
    {
        _length -= Caret - _completionStart;
        _characters.AsSpan(Caret, _length - _completionStart).CopyTo(_characters.AsSpan(_completionStart));
        Caret = _completionStart;
        InsertCharacters(word);
        UpdateHint();
    }

    private void InsertCharacters(ReadOnlySpan<char> text)
    {
        if (_length + text.Length > _characters.Length)
        {
            Array.Resize(ref _characters, Math.Max(_characters.Length * 2, _length + text.Length));
        }

        _characters.AsSpan(Caret, _length - Caret).CopyTo(_characters.AsSpan(Caret + text.Length));
        text.CopyTo(_characters.AsSpan(Caret));
        _length += text.Length;
        Caret += text.Length;

        // A tab is a space, so that a line's words are as Commands splits them
        _characters.AsSpan(Caret - text.Length, text.Length).Replace('\t', ' ');
    }

    private void Delete(int start, int end)
    {
        if (end <= start)
        {
            return;
        }

        _characters.AsSpan(end, _length - end).CopyTo(_characters.AsSpan(start));
        _length -= end - start;
        Caret = start;
        Changed();
    }

    // A character is one or two chars: those of an emoji, for example, go together
    private int PreviousCharacter(int index)
    {
        if (index == 0)
        {
            return 0;
        }

        return index >= 2 && char.IsLowSurrogate(_characters[index - 1]) && char.IsHighSurrogate(_characters[index - 2]) ? index - 2 : index - 1;
    }

    private int NextCharacter(int index)
    {
        if (index == _length)
        {
            return _length;
        }

        return index + 1 < _length && char.IsHighSurrogate(_characters[index]) && char.IsLowSurrogate(_characters[index + 1]) ? index + 2 : index + 1;
    }

    // To the start of the word before, past the spaces after it
    private int FindWordBefore(int index)
    {
        while (index > 0 && _characters[index - 1] == ' ')
        {
            index--;
        }

        while (index > 0 && _characters[index - 1] != ' ')
        {
            index--;
        }

        return index;
    }

    // To the end of the word after, past the spaces before it
    private int FindWordAfter(int index)
    {
        while (index < _length && _characters[index] == ' ')
        {
            index++;
        }

        while (index < _length && _characters[index] != ' ')
        {
            index++;
        }

        return index;
    }

    private void Changed(bool isHistoryKept = false)
    {
        StopCompleting();
        if (!isHistoryKept)
        {
            _historyIndex = _history.Count;
        }

        UpdateHint();
    }

    private void StopCompleting()
    {
        if (!_isCompleting)
        {
            return;
        }

        _isCompleting = false;
        _candidates.Clear();
        UpdateHint();
    }

    private void UpdateHint()
    {
        _commandsVersion = _commands.Version;
        IsHintAProblem = false;
        if (_candidates.Count > 1)
        {
            var candidates = new StringBuilder();
            for (var i = 0; i < Math.Min(_candidates.Count, ShownCandidateCount); i++)
            {
                candidates.Append(i == 0 ? string.Empty : "   ").Append(_candidates[i]);
            }

            if (_candidates.Count > ShownCandidateCount)
            {
                candidates.Append("   and ").Append(_candidates.Count - ShownCandidateCount).Append(" more");
            }

            Hint = candidates.ToString();
            return;
        }

        var name = FirstWord(Text);
        if (name.IsEmpty)
        {
            Hint = EmptyHint;
            return;
        }

        if (_commands.TryGet(name, out var command))
        {
            Hint = $"{command.Usage} - {command.Description}";
            return;
        }

        // The commands it could be, while their name is typed
        var count = 0;
        var names = new StringBuilder();
        foreach (var candidate in _commands)
        {
            if (!candidate.Name.AsSpan().StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (count < ShownCandidateCount)
            {
                names.Append(count == 0 ? string.Empty : "   ").Append(candidate.Name);
            }

            count++;
        }

        if (count > 0)
        {
            Hint = count > ShownCandidateCount ? names.Append("   and ").Append(count - ShownCandidateCount).Append(" more").ToString() : names.ToString();
            return;
        }

        IsHintAProblem = true;
        Hint = $"There's no command named '{name}'. help lists them.";
    }
}
