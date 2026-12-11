// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using bottlenoselabs.DnaEngine;

namespace bottlenoselabs.Assetyard;

internal sealed class CldrPlurals
{
    public const string Root = "und";

    private const string RulePrefix = "pluralRule-count-";

    private const long CommonNumbers = 1000;

    private static readonly Lazy<CldrPlurals> LazyCardinals = new(() => Load("plurals.json", "plurals-type-cardinal"));
    private static readonly Lazy<CldrPlurals> LazyOrdinals = new(() => Load("ordinals.json", "plurals-type-ordinal"));

    private readonly Dictionary<string, Dictionary<PluralCategory, string>> _rules;
    private readonly ConcurrentDictionary<string, PluralRules> _parsedRules = new(StringComparer.Ordinal);

    private CldrPlurals(Dictionary<string, Dictionary<PluralCategory, string>> rules)
    {
        _rules = rules;
    }

    public static CldrPlurals Cardinals => LazyCardinals.Value;

    public static CldrPlurals Ordinals => LazyOrdinals.Value;

    public IEnumerable<string> Locales => _rules.Keys;

    public string? FindLocale(string language)
    {
        var locale = language;
        while (true)
        {
            if (_rules.ContainsKey(locale))
            {
                return locale;
            }

            var separator = locale.LastIndexOf('-', StringComparison.Ordinal);
            if (separator < 0)
            {
                return null;
            }

            locale = locale[..separator];
        }
    }

    public IReadOnlyDictionary<PluralCategory, string> GetRuleTexts(string locale)
    {
        return _rules[locale];
    }

    public PluralRules GetRules(string locale)
    {
        return _parsedRules.GetOrAdd(locale, ParseRules);
    }

    private PluralRules ParseRules(string locale)
    {
        var rules = new List<PluralRule>();
        foreach (var (category, text) in _rules[locale].OrderBy(x => x.Key))
        {
            if (category != PluralCategory.Other)
            {
                rules.Add(new PluralRule(category, ParseRule(text)));
            }
        }

        return new PluralRules(rules);
    }

    public IReadOnlyList<PluralCategory> GetCategories(string locale)
    {
        return [.. _rules[locale].Keys.Append(PluralCategory.Other).Distinct().Order()];
    }

    public bool IsCovered(
        string locale,
        PluralCategory category,
        IReadOnlySet<long> numbers)
    {
        var rules = GetRules(locale);
        for (long number = 0; number < CommonNumbers; number++)
        {
            if (rules.Select(number) == category && !numbers.Contains(number))
            {
                return false;
            }
        }

        return true;
    }

    internal static List<long> ReadWholeNumberSamples(string text, out bool isEndless)
    {
        const string integerMark = "@integer";
        var samples = new List<long>();
        isEndless = false;
        var start = text.IndexOf(integerMark, StringComparison.Ordinal);
        if (start < 0)
        {
            return samples;
        }

        start += integerMark.Length;
        var end = text.IndexOf("@decimal", start, StringComparison.Ordinal);
        var list = end < 0 ? text[start..] : text[start..end];
        foreach (var item in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (item is "…" or "...")
            {
                isEndless = true;
                continue;
            }

            if (item.Contains('c', StringComparison.Ordinal) || item.Contains('e', StringComparison.Ordinal))
            {
                continue;
            }

            var bounds = item.Split('~');
            var first = ParseNumber(bounds[0], text);
            var last = bounds.Length == 2 ? ParseNumber(bounds[1], text) : first;
            for (var number = first; number <= last; number++)
            {
                samples.Add(number);
            }
        }

        return samples;
    }

    internal static IReadOnlyList<IReadOnlyList<PluralRelation>> ParseRule(string text)
    {
        var sampleStart = text.IndexOf('@', StringComparison.Ordinal);
        var condition = sampleStart < 0 ? text : text[..sampleStart];
        var tokens = Tokenize(condition);
        var conditions = new List<IReadOnlyList<PluralRelation>>();
        var relations = new List<PluralRelation>();
        var index = 0;
        while (index < tokens.Count)
        {
            relations.Add(ParseRelation(tokens, ref index, text));
            if (index == tokens.Count)
            {
                break;
            }

            var conjunction = tokens[index++];
            if (conjunction == "or")
            {
                conditions.Add(relations);
                relations = [];
            }
            else if (conjunction != "and")
            {
                throw new InvalidDataException($"The plural rule '{text}' has '{conjunction}' where 'and' or 'or' goes.");
            }
        }

        if (relations.Count > 0)
        {
            conditions.Add(relations);
        }

        return conditions;
    }

    private static PluralRelation ParseRelation(
        List<string> tokens,
        ref int index,
        string text)
    {
        var operand = Next(tokens, ref index, text) switch
        {
            "n" => PluralOperand.N,
            "i" => PluralOperand.I,
            "v" => PluralOperand.V,
            "w" => PluralOperand.W,
            "f" => PluralOperand.F,
            "t" => PluralOperand.T,
            "c" => PluralOperand.C,
            "e" => PluralOperand.E,
            var other => throw new InvalidDataException($"The plural rule '{text}' has '{other}' where an operand goes.")
        };

        long modulus = 0;
        var token = Next(tokens, ref index, text);
        if (token == "%")
        {
            modulus = ParseNumber(Next(tokens, ref index, text), text);
            token = Next(tokens, ref index, text);
        }

        var isNegated = token switch
        {
            "=" => false,
            "!=" => true,
            _ => throw new InvalidDataException($"The plural rule '{text}' has '{token}' where = or != goes.")
        };

        var ranges = new List<PluralRange>();
        foreach (var item in Next(tokens, ref index, text).Split(','))
        {
            var bounds = item.Split("..");
            var first = ParseNumber(bounds[0], text);
            var last = bounds.Length == 2 ? ParseNumber(bounds[1], text) : first;
            if (bounds.Length > 2 || last < first)
            {
                throw new InvalidDataException($"The plural rule '{text}' has the range '{item}'.");
            }

            ranges.Add(new PluralRange(first, last));
        }

        return new PluralRelation(operand, modulus, isNegated, ranges);
    }

    private static List<string> Tokenize(string condition)
    {
        var tokens = new List<string>();
        foreach (var word in condition.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (word.StartsWith("!=", StringComparison.Ordinal) && word.Length > 2)
            {
                tokens.Add("!=");
                tokens.Add(word[2..]);
            }
            else
            {
                tokens.Add(word);
            }
        }

        return tokens;
    }

    private static string Next(
        List<string> tokens,
        ref int index,
        string text)
    {
        return index < tokens.Count ? tokens[index++] : throw new InvalidDataException($"The plural rule '{text}' ends too soon.");
    }

    private static long ParseNumber(string token, string text)
    {
        return long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new InvalidDataException($"The plural rule '{text}' has '{token}' where a whole number goes.");
    }

    private static CldrPlurals Load(string name, string type)
    {
        using var stream = typeof(CldrPlurals).Assembly.GetManifestResourceStream($"cldr/{name}")
            ?? throw new InvalidOperationException($"Assetyard has no CLDR {name} in it.");
        using var document = JsonDocument.Parse(stream);
        var rules = new Dictionary<string, Dictionary<PluralCategory, string>>(StringComparer.Ordinal);
        foreach (var locale in document.RootElement.GetProperty("supplemental").GetProperty(type).EnumerateObject())
        {
            var categories = new Dictionary<PluralCategory, string>();
            foreach (var rule in locale.Value.EnumerateObject())
            {
                if (rule.Name.StartsWith(RulePrefix, StringComparison.Ordinal) &&
                    Enum.TryParse<PluralCategory>(rule.Name[RulePrefix.Length..], ignoreCase: true, out var category))
                {
                    categories[category] = rule.Value.GetString() ?? string.Empty;
                }
            }

            rules[locale.Name] = categories;
        }

        return new CldrPlurals(rules);
    }
}
