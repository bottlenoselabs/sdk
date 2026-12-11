// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed record TextMessage(IReadOnlyList<TextMessage.Part> Parts)
{
    public static TextMessage Empty { get; } = new([]);

    public string? Literal { get; } = Parts switch
    {
        [] => string.Empty,
        [LiteralPart literal] => literal.Text,
        _ => null
    };

    internal abstract record Part;

    internal sealed record LiteralPart(string Text) : Part;

    internal sealed record TextPart(int Value) : Part;

    internal sealed record NumberPart(int Value) : Part;

    internal sealed record PoundPart : Part;

    internal sealed record PluralPart(
        int Value,
        bool IsOrdinal,
        long Offset,
        IReadOnlyList<PluralNumberCase> Numbers,
        IReadOnlyList<PluralCategoryCase> Categories) : Part
    {
        public TextMessage Find(long number, PluralCategory category)
        {
            for (var i = 0; i < Numbers.Count; i++)
            {
                if (Numbers[i].Number == number)
                {
                    return Numbers[i].Message;
                }
            }

            TextMessage? other = null;
            for (var i = 0; i < Categories.Count; i++)
            {
                var categoryCase = Categories[i];
                if (categoryCase.Category == category)
                {
                    return categoryCase.Message;
                }

                if (categoryCase.Category == PluralCategory.Other)
                {
                    other = categoryCase.Message;
                }
            }

            return other ?? Empty;
        }
    }

    internal sealed record PluralNumberCase(long Number, TextMessage Message);

    internal sealed record PluralCategoryCase(PluralCategory Category, TextMessage Message);

    internal sealed record SelectPart(int Value, IReadOnlyList<SelectCase> Cases) : Part
    {
        public const string Other = "other";

        public TextMessage Find(ReadOnlySpan<char> keyword)
        {
            TextMessage? other = null;
            for (var i = 0; i < Cases.Count; i++)
            {
                var selectCase = Cases[i];
                if (keyword.SequenceEqual(selectCase.Keyword))
                {
                    return selectCase.Message;
                }

                if (selectCase.Keyword == Other)
                {
                    other = selectCase.Message;
                }
            }

            return other ?? Empty;
        }
    }

    internal sealed record SelectCase(string Keyword, TextMessage Message);
}
