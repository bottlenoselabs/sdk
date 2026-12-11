// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal enum PluralCategory : byte
{
    Zero,
    One,
    Two,
    Few,
    Many,
    Other
}

internal enum PluralOperand : byte
{
    N,
    I,
    V,
    W,
    F,
    T,
    C,
    E
}

internal readonly record struct PluralRange(long First, long Last);

internal sealed record PluralRelation(
    PluralOperand Operand,
    long Modulus,
    bool IsNegated,
    IReadOnlyList<PluralRange> Ranges);

internal sealed record PluralRule(PluralCategory Category, IReadOnlyList<IReadOnlyList<PluralRelation>> Conditions);

internal sealed record PluralRules(IReadOnlyList<PluralRule> Rules)
{
    public static PluralRules OnlyOther { get; } = new([]);

    public PluralCategory Select(long number)
    {
        var whole = number == long.MinValue ? long.MaxValue : Math.Abs(number);
        for (var i = 0; i < Rules.Count; i++)
        {
            var rule = Rules[i];
            for (var j = 0; j < rule.Conditions.Count; j++)
            {
                if (IsTrue(rule.Conditions[j], whole))
                {
                    return rule.Category;
                }
            }
        }

        return PluralCategory.Other;
    }

    private static bool IsTrue(IReadOnlyList<PluralRelation> relations, long whole)
    {
        for (var i = 0; i < relations.Count; i++)
        {
            if (!IsTrue(relations[i], whole))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTrue(PluralRelation relation, long whole)
    {
        var value = relation.Operand is PluralOperand.N or PluralOperand.I ? whole : 0;
        if (relation.Modulus > 0)
        {
            value %= relation.Modulus;
        }

        var isInRanges = false;
        for (var i = 0; i < relation.Ranges.Count; i++)
        {
            var range = relation.Ranges[i];
            if (value >= range.First && value <= range.Last)
            {
                isInRanges = true;
                break;
            }
        }

        return isInRanges != relation.IsNegated;
    }
}
