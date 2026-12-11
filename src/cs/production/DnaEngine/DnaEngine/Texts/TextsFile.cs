// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record TextsFile(
    string Language,
    PluralRules Cardinals,
    PluralRules Ordinals,
    IReadOnlyList<TextsFile.Text> Texts)
{
    public const string Directory = "Texts";

    public const string Extension = ".texts";

    public const int Version = 1;

    public const int MaximumDepth = 16;

    public const int MaximumValues = 256;

    private const string Damaged = "The cooked texts are damaged.";

    private static ReadOnlySpan<byte> Magic => "TEXT"u8;

    public static string GetPath(string language)
    {
        return $"{Directory}/{language}{Extension}";
    }

    public static bool TryRead(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out TextsFile? file,
        [NotNullWhen(false)] out string? error)
    {
        file = null;
        if (!data.Span.StartsWith(Magic))
        {
            error = "It isn't a file of cooked texts.";
            return false;
        }

        error = Damaged;
        var reader = new CookedFileReader(data, Magic.Length);
        if (!reader.TryReadInt32(out var version))
        {
            return false;
        }

        if (version != Version)
        {
            error = $"They're cooked texts of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook them again.";
            return false;
        }

        if (!reader.TryReadString(out var language) ||
            !TryReadRules(ref reader, out var cardinals) ||
            !TryReadRules(ref reader, out var ordinals) ||
            !reader.TryReadCount(reader.Remaining, out var count))
        {
            return false;
        }

        var texts = new Text[count];
        for (var i = 0; i < texts.Length; i++)
        {
            if (!reader.TryReadString(out var id) || !TryReadMessage(ref reader, 0, out var message))
            {
                return false;
            }

            texts[i] = new Text(id, message);
        }

        if (reader.Remaining != 0)
        {
            return false;
        }

        file = new TextsFile(language, cardinals, ordinals, texts);
        error = null;
        return true;
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(Language);
        WriteRules(writer, Cardinals);
        WriteRules(writer, Ordinals);
        writer.Write(Texts.Count);
        foreach (var text in Texts)
        {
            writer.Write(text.Id);
            WriteMessage(writer, text.Message);
        }
    }

    private static void WriteRules(BinaryWriter writer, PluralRules rules)
    {
        writer.Write(rules.Rules.Count);
        foreach (var rule in rules.Rules)
        {
            writer.Write((byte)rule.Category);
            writer.Write(rule.Conditions.Count);
            foreach (var condition in rule.Conditions)
            {
                writer.Write(condition.Count);
                foreach (var relation in condition)
                {
                    writer.Write((byte)relation.Operand);
                    writer.Write(relation.Modulus);
                    writer.Write(relation.IsNegated);
                    writer.Write(relation.Ranges.Count);
                    foreach (var range in relation.Ranges)
                    {
                        writer.Write(range.First);
                        writer.Write(range.Last);
                    }
                }
            }
        }
    }

    private static void WriteMessage(BinaryWriter writer, TextMessage message)
    {
        writer.Write(message.Parts.Count);
        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case TextMessage.LiteralPart literal:
                    writer.Write((byte)PartKind.Literal);
                    writer.Write(literal.Text);
                    break;
                case TextMessage.TextPart text:
                    writer.Write((byte)PartKind.Text);
                    writer.Write(text.Value);
                    break;
                case TextMessage.NumberPart number:
                    writer.Write((byte)PartKind.Number);
                    writer.Write(number.Value);
                    break;
                case TextMessage.PoundPart:
                    writer.Write((byte)PartKind.Pound);
                    break;
                case TextMessage.PluralPart plural:
                    writer.Write((byte)PartKind.Plural);
                    writer.Write(plural.Value);
                    writer.Write(plural.IsOrdinal);
                    writer.Write(plural.Offset);
                    writer.Write(plural.Numbers.Count);
                    foreach (var numberCase in plural.Numbers)
                    {
                        writer.Write(numberCase.Number);
                        WriteMessage(writer, numberCase.Message);
                    }

                    writer.Write(plural.Categories.Count);
                    foreach (var categoryCase in plural.Categories)
                    {
                        writer.Write((byte)categoryCase.Category);
                        WriteMessage(writer, categoryCase.Message);
                    }

                    break;
                case TextMessage.SelectPart select:
                    writer.Write((byte)PartKind.Select);
                    writer.Write(select.Value);
                    writer.Write(select.Cases.Count);
                    foreach (var selectCase in select.Cases)
                    {
                        writer.Write(selectCase.Keyword);
                        WriteMessage(writer, selectCase.Message);
                    }

                    break;
                default:
                    Debug.Fail($"Texts have no part {part.GetType().Name}.");
                    break;
            }
        }
    }

    private static bool TryReadRules(ref CookedFileReader reader, [NotNullWhen(true)] out PluralRules? rules)
    {
        rules = null;
        if (!reader.TryReadCount((int)PluralCategory.Other, out var ruleCount))
        {
            return false;
        }

        var ruleList = new PluralRule[ruleCount];
        for (var i = 0; i < ruleList.Length; i++)
        {
            if (!TryReadCategory(ref reader, out var category) ||
                category == PluralCategory.Other ||
                !reader.TryReadCount(reader.Remaining, out var conditionCount))
            {
                return false;
            }

            var conditions = new PluralRelation[conditionCount][];
            for (var j = 0; j < conditions.Length; j++)
            {
                if (!reader.TryReadCount(reader.Remaining, out var relationCount))
                {
                    return false;
                }

                var relations = new PluralRelation[relationCount];
                for (var k = 0; k < relations.Length; k++)
                {
                    if (!TryReadRelation(ref reader, out var relation))
                    {
                        return false;
                    }

                    relations[k] = relation;
                }

                conditions[j] = relations;
            }

            ruleList[i] = new PluralRule(category, conditions);
        }

        rules = new PluralRules(ruleList);
        return true;
    }

    private static bool TryReadRelation(ref CookedFileReader reader, [NotNullWhen(true)] out PluralRelation? relation)
    {
        relation = null;
        if (!reader.TryReadByte(out var operand) ||
            operand > (byte)PluralOperand.E ||
            !reader.TryReadInt64(out var modulus) ||
            modulus < 0 ||
            !reader.TryReadByte(out var isNegated) ||
            isNegated > 1 ||
            !reader.TryReadCount(reader.Remaining, out var rangeCount))
        {
            return false;
        }

        var ranges = new PluralRange[rangeCount];
        for (var i = 0; i < ranges.Length; i++)
        {
            if (!reader.TryReadInt64(out var first) || !reader.TryReadInt64(out var last) || last < first)
            {
                return false;
            }

            ranges[i] = new PluralRange(first, last);
        }

        relation = new PluralRelation((PluralOperand)operand, modulus, isNegated == 1, ranges);
        return true;
    }

    private static bool TryReadCategory(ref CookedFileReader reader, out PluralCategory category)
    {
        category = PluralCategory.Other;
        if (!reader.TryReadByte(out var value) || value > (byte)PluralCategory.Other)
        {
            return false;
        }

        category = (PluralCategory)value;
        return true;
    }

    private static bool TryReadMessage(
        ref CookedFileReader reader,
        int depth,
        [NotNullWhen(true)] out TextMessage? message)
    {
        message = null;
        if (depth > MaximumDepth || !reader.TryReadCount(reader.Remaining, out var count))
        {
            return false;
        }

        var parts = new TextMessage.Part[count];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!reader.TryReadByte(out var kind) || !TryReadPart(ref reader, (PartKind)kind, depth, out var part))
            {
                return false;
            }

            parts[i] = part;
        }

        message = new TextMessage(parts);
        return true;
    }

    private static bool TryReadPart(
        ref CookedFileReader reader,
        PartKind kind,
        int depth,
        [NotNullWhen(true)] out TextMessage.Part? part)
    {
        part = null;
        switch (kind)
        {
            case PartKind.Literal:
                if (!reader.TryReadString(out var text))
                {
                    return false;
                }

                part = new TextMessage.LiteralPart(text);
                return true;
            case PartKind.Text:
            case PartKind.Number:
                if (!TryReadValue(ref reader, out var value))
                {
                    return false;
                }

                part = kind == PartKind.Text ? new TextMessage.TextPart(value) : new TextMessage.NumberPart(value);
                return true;
            case PartKind.Pound:
                part = new TextMessage.PoundPart();
                return true;
            case PartKind.Plural:
                return TryReadPlural(ref reader, depth, out part);
            case PartKind.Select:
                return TryReadSelect(ref reader, depth, out part);
            default:
                return false;
        }
    }

    private static bool TryReadPlural(
        ref CookedFileReader reader,
        int depth,
        [NotNullWhen(true)] out TextMessage.Part? part)
    {
        part = null;
        if (!TryReadValue(ref reader, out var value) ||
            !reader.TryReadByte(out var isOrdinal) ||
            isOrdinal > 1 ||
            !reader.TryReadInt64(out var offset) ||
            !reader.TryReadCount(reader.Remaining, out var numberCount))
        {
            return false;
        }

        var numbers = new TextMessage.PluralNumberCase[numberCount];
        for (var i = 0; i < numbers.Length; i++)
        {
            if (!reader.TryReadInt64(out var number) || !TryReadMessage(ref reader, depth + 1, out var message))
            {
                return false;
            }

            numbers[i] = new TextMessage.PluralNumberCase(number, message);
        }

        if (!reader.TryReadCount((int)PluralCategory.Other + 1, out var categoryCount))
        {
            return false;
        }

        var categories = new TextMessage.PluralCategoryCase[categoryCount];
        var hasOther = false;
        for (var i = 0; i < categories.Length; i++)
        {
            if (!TryReadCategory(ref reader, out var category) || !TryReadMessage(ref reader, depth + 1, out var message))
            {
                return false;
            }

            hasOther |= category == PluralCategory.Other;
            categories[i] = new TextMessage.PluralCategoryCase(category, message);
        }

        if (!hasOther)
        {
            return false;
        }

        part = new TextMessage.PluralPart(value, isOrdinal == 1, offset, numbers, categories);
        return true;
    }

    private static bool TryReadSelect(
        ref CookedFileReader reader,
        int depth,
        [NotNullWhen(true)] out TextMessage.Part? part)
    {
        part = null;
        if (!TryReadValue(ref reader, out var value) || !reader.TryReadCount(reader.Remaining, out var count))
        {
            return false;
        }

        var cases = new TextMessage.SelectCase[count];
        var hasOther = false;
        for (var i = 0; i < cases.Length; i++)
        {
            if (!reader.TryReadString(out var keyword) || !TryReadMessage(ref reader, depth + 1, out var message))
            {
                return false;
            }

            hasOther |= keyword == TextMessage.SelectPart.Other;
            cases[i] = new TextMessage.SelectCase(keyword, message);
        }

        if (!hasOther)
        {
            return false;
        }

        part = new TextMessage.SelectPart(value, cases);
        return true;
    }

    private static bool TryReadValue(ref CookedFileReader reader, out int value)
    {
        return reader.TryReadInt32(out value) && value >= 0 && value < MaximumValues;
    }

    internal sealed record Text(string Id, TextMessage Message);

    private enum PartKind : byte
    {
        Literal,
        Text,
        Number,
        Pound,
        Plural,
        Select
    }
}
