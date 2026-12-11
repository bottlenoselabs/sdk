// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal abstract record TextPart;

internal sealed record TextLiteral(string Text) : TextPart;

internal sealed record TextValue(string Name, bool IsNumber) : TextPart;

internal sealed record TextPound : TextPart;

internal sealed record TextPlural(
    string Name,
    bool IsOrdinal,
    long Offset,
    IReadOnlyList<TextPluralCase> Cases) : TextPart;

internal sealed record TextPluralCase(
    long? Number,
    string? Category,
    IReadOnlyList<TextPart> Parts);

internal sealed record TextSelect(string Name, IReadOnlyList<TextSelectCase> Cases) : TextPart;

internal sealed record TextSelectCase(string Keyword, IReadOnlyList<TextPart> Parts);

internal enum TextValueKind
{
    Text,
    Number
}

internal sealed record TextValueInfo(string Name, TextValueKind Kind);

internal sealed class TextSyntax
{
    public const string Other = "other";

    public const int MaximumDepth = 8;

    private static readonly string[] Categories = ["zero", "one", "two", "few", "many", Other];

    private readonly string _text;
    private int _index;

    private TextSyntax(string text)
    {
        _text = text;
    }

    public static IReadOnlyList<string> PluralCategories => Categories;

    public static IReadOnlyList<TextPart> Parse(string text, out string? error)
    {
        var syntax = new TextSyntax(text);
        var parts = syntax.ParseParts(0, isInPlural: false, out error);
        if (error == null && syntax._index < text.Length)
        {
            error = "It has a '}' without a '{' before it: to show a brace, put it in apostrophes, as '}'.";
        }

        return parts;
    }

    public static IReadOnlyList<TextValueInfo> FindValues(IReadOnlyList<TextPart> parts, out string? error)
    {
        var names = new List<string>();
        var kinds = new Dictionary<string, TextValueKind?>(StringComparer.Ordinal);
        error = null;
        AddValues(parts, names, kinds, ref error);
        return [.. names.Select(name => new TextValueInfo(name, kinds[name] ?? TextValueKind.Text))];
    }

    private static void AddValues(
        IReadOnlyList<TextPart> parts,
        List<string> names,
        Dictionary<string, TextValueKind?> kinds,
        ref string? error)
    {
        foreach (var part in parts)
        {
            switch (part)
            {
                case TextValue value:
                    AddValue(value.Name, value.IsNumber ? TextValueKind.Number : null, names, kinds, ref error);
                    break;
                case TextPlural plural:
                    AddValue(plural.Name, TextValueKind.Number, names, kinds, ref error);
                    foreach (var pluralCase in plural.Cases)
                    {
                        AddValues(pluralCase.Parts, names, kinds, ref error);
                    }

                    break;
                case TextSelect select:
                    AddValue(select.Name, TextValueKind.Text, names, kinds, ref error);
                    foreach (var selectCase in select.Cases)
                    {
                        AddValues(selectCase.Parts, names, kinds, ref error);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static void AddValue(
        string name,
        TextValueKind? kind,
        List<string> names,
        Dictionary<string, TextValueKind?> kinds,
        ref string? error)
    {
        if (!kinds.TryGetValue(name, out var existing))
        {
            names.Add(name);
            kinds[name] = kind;
            return;
        }

        if (kind == null)
        {
            return;
        }

        if (existing == null)
        {
            kinds[name] = kind;
            return;
        }

        if (existing != kind && error == null)
        {
            error = $"'{name}' is a number in one place and a choice of words in another: give them two names.";
        }
    }

    private List<TextPart> ParseParts(
        int depth,
        bool isInPlural,
        out string? error)
    {
        var parts = new List<TextPart>();
        var literal = new StringBuilder();
        error = null;
        while (_index < _text.Length)
        {
            var character = _text[_index];
            if (character == '\'')
            {
                ReadApostrophe(literal, isInPlural);
                continue;
            }

            if (character == '}')
            {
                break;
            }

            if (character == '#' && isInPlural)
            {
                AddLiteral(parts, literal);
                parts.Add(new TextPound());
                _index++;
                continue;
            }

            if (character != '{')
            {
                literal.Append(character);
                _index++;
                continue;
            }

            AddLiteral(parts, literal);
            _index++;
            var part = ParseValue(depth, out error);
            if (error != null)
            {
                return parts;
            }

            parts.Add(part!);
        }

        AddLiteral(parts, literal);
        return parts;
    }

    private void ReadApostrophe(StringBuilder literal, bool isInPlural)
    {
        var next = _index + 1 < _text.Length ? _text[_index + 1] : '\0';
        if (next == '\'')
        {
            literal.Append('\'');
            _index += 2;
            return;
        }

        if (next is not ('{' or '}') && !(next == '#' && isInPlural))
        {
            literal.Append('\'');
            _index++;
            return;
        }

        _index++;
        while (_index < _text.Length)
        {
            var character = _text[_index];
            if (character != '\'')
            {
                literal.Append(character);
                _index++;
                continue;
            }

            if (_index + 1 < _text.Length && _text[_index + 1] == '\'')
            {
                literal.Append('\'');
                _index += 2;
                continue;
            }

            _index++;
            return;
        }
    }

    private TextPart? ParseValue(int depth, out string? error)
    {
        SkipWhiteSpace();
        var name = ReadName();
        if (name.Length == 0)
        {
            error = _index < _text.Length && char.IsDigit(_text[_index])
                ? "Values have names, such as {count}, not numbers."
                : "A '{' starts a value, with its name, such as {count}: to show a brace, put it in apostrophes, as '{'.";
            return null;
        }

        SkipWhiteSpace();
        if (TrySkip('}'))
        {
            error = null;
            return new TextValue(name, IsNumber: false);
        }

        if (!TrySkip(','))
        {
            error = $"The value {{{name}}} ends with a '}}', or goes on with a ',' and what it is, such as {{{name}, plural, ...}}.";
            return null;
        }

        SkipWhiteSpace();
        var kind = ReadName();
        SkipWhiteSpace();
        switch (kind)
        {
            case "number":
                return ParseNumber(name, out error);
            case "plural":
            case "selectordinal":
                if (!TrySkip(','))
                {
                    error = $"A ',' and the cases come after {{{name}, {kind}: such as one {{# life}} other {{# lives}}.";
                    return null;
                }

                return ParsePlural(name, kind == "selectordinal", depth, out error);
            case "select":
                if (!TrySkip(','))
                {
                    error = $"A ',' and the cases come after {{{name}, select: such as female {{her}} male {{his}} other {{their}}.";
                    return null;
                }

                return ParseSelect(name, depth, out error);
            case "date":
            case "time":
            case "duration":
            case "spellout":
            case "ordinal":
            case "choice":
                error = $"{{{name}, {kind}}} isn't something texts can show yet: they show numbers, plurals, ordinals with selectordinal, and choices of words with select.";
                return null;
            default:
                error = kind.Length == 0
                    ? $"What {{{name}, ...}} is comes after the ',': number, plural, selectordinal or select."
                    : $"'{kind}' isn't a kind of value: use number, plural, selectordinal or select.";
                return null;
        }
    }

    private TextValue? ParseNumber(string name, out string? error)
    {
        if (TrySkip('}'))
        {
            error = null;
            return new TextValue(name, IsNumber: true);
        }

        if (TrySkip(','))
        {
            SkipWhiteSpace();
            var style = ReadName();
            SkipWhiteSpace();
            if (style == "integer" && TrySkip('}'))
            {
                error = null;
                return new TextValue(name, IsNumber: true);
            }
        }

        error = $"Texts show {{{name}, number}} as a whole number, and have no styles for it but integer.";
        return null;
    }

    private TextPlural? ParsePlural(
        string name,
        bool isOrdinal,
        int depth,
        out string? error)
    {
        SkipWhiteSpace();
        long offset = 0;
        if (TrySkipWord("offset:"))
        {
            SkipWhiteSpace();
            if (!TryReadWholeNumber(out offset))
            {
                error = $"offset: in {{{name}, plural, ...}} comes with a whole number, such as offset:1.";
                return null;
            }
        }

        var cases = new List<TextPluralCase>();
        var selectors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            SkipWhiteSpace();
            if (TrySkip('}'))
            {
                break;
            }

            if (_index >= _text.Length)
            {
                error = $"{{{name}, ...}} has no '}}' at its end.";
                return null;
            }

            long? number = null;
            string? category = null;
            string selector;
            if (TrySkip('='))
            {
                if (!TryReadWholeNumber(out var exactNumber))
                {
                    error = $"An '=' in {{{name}, ...}} comes with a whole number, such as =0.";
                    return null;
                }

                number = exactNumber;
                selector = "=" + exactNumber.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                category = ReadName();
                selector = category;
                if (Array.IndexOf(Categories, category) < 0)
                {
                    error = category.Length == 0
                        ? $"{{{name}, ...}} has something that isn't a case: they're zero, one, two, few, many, other, or a number such as =0."
                        : $"'{category}' isn't a case of {{{name}, ...}}: they're zero, one, two, few, many, other, or a number such as =0.";
                    return null;
                }
            }

            if (!selectors.Add(selector))
            {
                error = $"{{{name}, ...}} has the case {selector} twice.";
                return null;
            }

            var parts = ParseCase(name, selector, depth, isInPlural: true, out error);
            if (error != null)
            {
                return null;
            }

            cases.Add(new TextPluralCase(number, category, parts!));
        }

        if (!selectors.Contains(Other))
        {
            error = $"{{{name}, ...}} has no case other, for the numbers that no other case is for.";
            return null;
        }

        error = null;
        return new TextPlural(name, isOrdinal, offset, cases);
    }

    private TextSelect? ParseSelect(
        string name,
        int depth,
        out string? error)
    {
        var cases = new List<TextSelectCase>();
        var keywords = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            SkipWhiteSpace();
            if (TrySkip('}'))
            {
                break;
            }

            if (_index >= _text.Length)
            {
                error = $"{{{name}, select, ...}} has no '}}' at its end.";
                return null;
            }

            var keyword = ReadKeyword();
            if (keyword.Length == 0)
            {
                error = $"{{{name}, select, ...}} has something that isn't a case: they're words, such as female {{her}}.";
                return null;
            }

            if (!keywords.Add(keyword))
            {
                error = $"{{{name}, select, ...}} has the case {keyword} twice.";
                return null;
            }

            var parts = ParseCase(name, keyword, depth, isInPlural: false, out error);
            if (error != null)
            {
                return null;
            }

            cases.Add(new TextSelectCase(keyword, parts!));
        }

        if (!keywords.Contains(Other))
        {
            error = $"{{{name}, select, ...}} has no case other, for the words that no other case is for.";
            return null;
        }

        error = null;
        return new TextSelect(name, cases);
    }

    private List<TextPart>? ParseCase(
        string name,
        string selector,
        int depth,
        bool isInPlural,
        out string? error)
    {
        SkipWhiteSpace();
        if (!TrySkip('{'))
        {
            error = $"The case {selector} of {{{name}, ...}} has its words in braces, such as {selector} {{...}}.";
            return null;
        }

        if (depth + 1 >= MaximumDepth)
        {
            error = $"Texts nest at most {MaximumDepth} deep.";
            return null;
        }

        var parts = ParseParts(depth + 1, isInPlural, out error);
        if (error != null)
        {
            return null;
        }

        if (!TrySkip('}'))
        {
            error = $"The case {selector} of {{{name}, ...}} has no '}}' at its end.";
            return null;
        }

        return parts;
    }

    private static void AddLiteral(List<TextPart> parts, StringBuilder literal)
    {
        if (literal.Length == 0)
        {
            return;
        }

        parts.Add(new TextLiteral(literal.ToString()));
        literal.Clear();
    }

    private string ReadName()
    {
        var start = _index;
        if (_index < _text.Length && (char.IsLetter(_text[_index]) || _text[_index] == '_'))
        {
            _index++;
            while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] == '_'))
            {
                _index++;
            }
        }

        return _text.Substring(start, _index - start);
    }

    private string ReadKeyword()
    {
        var start = _index;
        while (_index < _text.Length && (char.IsLetterOrDigit(_text[_index]) || _text[_index] is '_' or '-'))
        {
            _index++;
        }

        return _text.Substring(start, _index - start);
    }

    private bool TryReadWholeNumber(out long number)
    {
        number = 0;
        var start = _index;
        while (_index < _text.Length && _text[_index] is >= '0' and <= '9')
        {
            var digit = _text[_index] - '0';
            if (number > (long.MaxValue - digit) / 10)
            {
                return false;
            }

            number = (number * 10) + digit;
            _index++;
        }

        var isFraction = _index + 1 < _text.Length && _text[_index] == '.' && _text[_index + 1] is >= '0' and <= '9';
        return _index > start && !isFraction;
    }

    private void SkipWhiteSpace()
    {
        while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
        {
            _index++;
        }
    }

    private bool TrySkip(char character)
    {
        if (_index < _text.Length && _text[_index] == character)
        {
            _index++;
            return true;
        }

        return false;
    }

    private bool TrySkipWord(string word)
    {
        if (string.CompareOrdinal(_text, _index, word, 0, word.Length) != 0)
        {
            return false;
        }

        _index += word.Length;
        return true;
    }
}
