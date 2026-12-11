// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal static class TextsLanguages
{
    public const string DirectoryName = "Texts";

    public const string SettingsName = "settings";

    public const string FirstLanguageSetting = "firstLanguage";

    public static string? ToLanguage(string name)
    {
        var subtags = name.Split('-');
        if (subtags.Length is < 1 or > 3 || !IsLetters(subtags[0], 2, 3))
        {
            return null;
        }

        var language = ToLower(subtags[0]);
        var next = 1;
        if (next < subtags.Length && IsLetters(subtags[next], 4, 4))
        {
            language += "-" + char.ToUpperInvariant(subtags[next][0]) + ToLower(subtags[next].Substring(1));
            next++;
        }

        if (next < subtags.Length && (IsLetters(subtags[next], 2, 2) || IsDigits(subtags[next], 3)))
        {
            language += "-" + subtags[next].ToUpperInvariant();
            next++;
        }

        return next == subtags.Length ? language : null;
    }

    public static string? FindFirstLanguage(
        IReadOnlyCollection<string> languages,
        IReadOnlyList<TextsJsonEntry>? settings,
        out string? error)
    {
        var setting = settings?.FirstOrDefault(x => x.Key == FirstLanguageSetting);
        if (setting == null)
        {
            if (languages.Count == 1)
            {
                error = null;
                return languages.First();
            }

            error = languages.Count == 0
                ? null
                : $"Say which language the game is written in first, and the others are translated from, in {DirectoryName}/{SettingsName}.json: {{ \"{FirstLanguageSetting}\": \"{languages.OrderBy(x => x, StringComparer.Ordinal).First()}\" }}";
            return null;
        }

        var first = ToLanguage(setting.Value);
        if (first == null || !languages.Contains(first, StringComparer.Ordinal))
        {
            error = $"The first language, '{setting.Value}', has no file in {DirectoryName}: {setting.Value}.json.";
            return null;
        }

        error = null;
        return first;
    }

    private static string ToLower(string text)
    {
        return new string([.. text.Select(char.ToLowerInvariant)]);
    }

    private static bool IsLetters(
        string text,
        int minimumLength,
        int maximumLength)
    {
        return text.Length >= minimumLength && text.Length <= maximumLength && text.All(x => x is >= 'a' and <= 'z' or >= 'A' and <= 'Z');
    }

    private static bool IsDigits(string text, int length)
    {
        return text.Length == length && text.All(x => x is >= '0' and <= '9');
    }
}
