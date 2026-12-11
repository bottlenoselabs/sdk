// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Concurrent;
using System.Text;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.SourceGenerators;

namespace bottlenoselabs.Assetyard;

internal static class TextsCooker
{
    private const string JsonExtension = ".json";

    private const int MostIdsDescribed = 10;

    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> CharactersOfProjects = new(StringComparer.Ordinal);

    public static string GetRawDirectory(AssetProject project)
    {
        return Path.Combine(project.RawPath, TextsLanguages.DirectoryName);
    }

    public static bool IsTexts(AssetProject project, string path)
    {
        return path.EndsWith(JsonExtension, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.GetDirectoryName(path), GetRawDirectory(project), StringComparison.Ordinal);
    }

    public static (int Cooked, int Failed, IReadOnlyList<string> ChangedLanguages) Cook(AssetProject project)
    {
        var compiled = Compile(project, out var changedLanguages);
        var cookedDirectory = Path.Combine(project.CookedPath, TextsFile.Directory);
        if (compiled.Error != null)
        {
            Log.Failed(project, compiled.ErrorPath!, $"  {compiled.Error}");
            return (0, 1, changedLanguages);
        }

        if (compiled.Languages == null)
        {
            return (DeleteCooked(project, cookedDirectory, []), 0, changedLanguages);
        }

        var cooked = 0;
        foreach (var texts in compiled.Texts)
        {
            var cookedPath = Path.Combine(project.CookedPath, TextsFile.GetPath(texts.File.Language));
            if (Write(cookedPath, texts.File.Write))
            {
                cooked++;
                Log.Cooked(project, texts.RawPath, project.Relative(cookedPath), Describe(texts.Warnings));
            }
            else
            {
                Log.Unchanged(project, texts.RawPath);
            }
        }

        if (Write(Path.Combine(project.CookedPath, LanguagesFile.Path), compiled.Languages.Write))
        {
            cooked++;
        }

        cooked += DeleteCooked(project, cookedDirectory, compiled.Languages.Languages);
        return (cooked, 0, changedLanguages);
    }

    internal static CompiledTexts Compile(AssetProject project, out IReadOnlyList<string> changedLanguages)
    {
        var texts = Read(project);
        changedLanguages = UpdateCharacters(project, texts);
        if (texts.Error != null)
        {
            return new CompiledTexts([], null, texts.Error, texts.ErrorPath);
        }

        if (texts.FirstLanguage == null)
        {
            return new CompiledTexts([], null, null, null);
        }

        var firstLanguage = texts.FirstLanguage;
        var firstTexts = CompileFirstLanguage(firstLanguage, texts.Files[firstLanguage], out var firstWarnings);
        var compiled = new List<LanguageTexts>();
        foreach (var (language, file) in texts.Files.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            List<string> warnings;
            IReadOnlyList<TextsFile.Text> messages;
            if (language == firstLanguage)
            {
                warnings = firstWarnings;
                messages = [.. firstTexts.Select(x => new TextsFile.Text(x.Id, x.Message))];
            }
            else
            {
                messages = CompileTranslation(language, file, firstLanguage, firstTexts, out warnings);
            }

            var textsFile = new TextsFile(language, GetRules(language, CldrPlurals.Cardinals), GetRules(language, CldrPlurals.Ordinals), messages);
            compiled.Add(new LanguageTexts(file.Path, textsFile, warnings));
        }

        var languages = new LanguagesFile(firstLanguage, [.. texts.Files.Keys.Order(StringComparer.Ordinal)]);
        return new CompiledTexts(compiled, languages, null, null);
    }

    public static Dictionary<int, SortedSet<string>> ReadCharacters(AssetProject project, IReadOnlyCollection<string>? languages)
    {
        var characters = new Dictionary<int, SortedSet<string>>();
        var texts = Read(project);
        foreach (var (language, file) in texts.Files)
        {
            if (languages != null && !languages.Contains(language, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var rune in GetCharacters(file).EnumerateRunes())
            {
                if (!characters.TryGetValue(rune.Value, out var languagesOfCharacter))
                {
                    languagesOfCharacter = new SortedSet<string>(StringComparer.Ordinal);
                    characters[rune.Value] = languagesOfCharacter;
                }

                languagesOfCharacter.Add(language);
            }
        }

        return characters;
    }

    private static RawTexts Read(AssetProject project)
    {
        var directory = GetRawDirectory(project);
        var files = new Dictionary<string, RawFile>(StringComparer.Ordinal);
        if (!Directory.Exists(directory))
        {
            return new RawTexts(files, null, null, null);
        }

        IReadOnlyList<TextsJsonEntry>? settings = null;
        var settingsPath = Path.Combine(directory, TextsLanguages.SettingsName + JsonExtension);
        foreach (var path in Directory.EnumerateFiles(directory, "*" + JsonExtension).Order(StringComparer.Ordinal))
        {
            if (AssetProject.IsHidden(path))
            {
                continue;
            }

            var json = File.ReadAllText(path);
            var entries = TextsJson.Read(json, out var jsonError);
            if (string.Equals(path, settingsPath, StringComparison.Ordinal))
            {
                if (jsonError != null)
                {
                    return new RawTexts(files, null, Describe(path, jsonError), path);
                }

                settings = entries;
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(path);
            var language = TextsLanguages.ToLanguage(name);
            if (language == null)
            {
                return new RawTexts(
                    files,
                    null,
                    $"{name}{JsonExtension} isn't named after a language: name texts files after the language they're in, such as en.json, fr.json or pt-BR.json.",
                    path);
            }

            if (files.ContainsKey(language))
            {
                return new RawTexts(files, null, $"There are two files of texts in {language}.", path);
            }

            files[language] = new RawFile(path, entries, jsonError);
        }

        var firstLanguage = TextsLanguages.FindFirstLanguage(files.Keys, settings, out var error);
        if (error != null)
        {
            return new RawTexts(files, null, error, settings != null ? settingsPath : directory);
        }

        if (settings != null && settings.FirstOrDefault(x => x.Key != TextsLanguages.FirstLanguageSetting) is { } unknown)
        {
            return new RawTexts(
                files,
                null,
                $"{TextsLanguages.SettingsName}{JsonExtension} has \"{unknown.Key}\", which isn't a setting of texts: only \"{TextsLanguages.FirstLanguageSetting}\" is.",
                settingsPath);
        }

        if (firstLanguage != null && files[firstLanguage].Error is { } firstError)
        {
            var file = files[firstLanguage];
            return new RawTexts(files, null, Describe(file.Path, firstError), file.Path);
        }

        return new RawTexts(files, firstLanguage, null, null);
    }

    private static List<CompiledText> CompileFirstLanguage(
        string language,
        RawFile file,
        out List<string> warnings)
    {
        warnings = [];
        var compiled = new List<CompiledText>();
        foreach (var entry in file.Entries)
        {
            var parts = TextSyntax.Parse(entry.Value, out var error);
            IReadOnlyList<TextValueInfo> values = [];
            if (error == null)
            {
                values = TextSyntax.FindValues(parts, out error);
            }

            if (error != null)
            {
                warnings.Add($"{Where(file, entry)}: \"{entry.Key}\": {error} It shows as it's written.");
                compiled.Add(new CompiledText(entry.Key, [], new TextMessage([new TextMessage.LiteralPart(entry.Value)])));
                continue;
            }

            CheckPlurals(language, entry, file, parts, warnings);
            compiled.Add(new CompiledText(entry.Key, values, Compile(parts, values)));
        }

        return compiled;
    }

    private static List<TextsFile.Text> CompileTranslation(
        string language,
        RawFile file,
        string firstLanguage,
        List<CompiledText> firstTexts,
        out List<string> warnings)
    {
        warnings = [];
        if (file.Error != null)
        {
            warnings.Add($"{Describe(file.Path, file.Error)} Its texts show in {firstLanguage}.");
        }

        var entries = file.Entries.ToDictionary(x => x.Key, StringComparer.Ordinal);
        var compiled = new List<TextsFile.Text>();
        var missing = new List<string>();
        foreach (var first in firstTexts)
        {
            if (!entries.TryGetValue(first.Id, out var entry))
            {
                missing.Add(first.Id);
                compiled.Add(new TextsFile.Text(first.Id, first.Message));
                continue;
            }

            var parts = TextSyntax.Parse(entry.Value, out var error);
            if (error == null)
            {
                error = CheckValues(parts, first.Values, firstLanguage);
            }

            if (error != null)
            {
                warnings.Add($"{Where(file, entry)}: \"{entry.Key}\": {error} It shows in {firstLanguage}.");
                compiled.Add(new TextsFile.Text(first.Id, first.Message));
                continue;
            }

            CheckPlurals(language, entry, file, parts, warnings);
            compiled.Add(new TextsFile.Text(first.Id, Compile(parts, first.Values)));
        }

        if (missing.Count > 0)
        {
            warnings.Add($"It has no translation of {DescribeIds(missing)}, so they show in {firstLanguage}.");
        }

        var firstIds = firstTexts.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        var extra = file.Entries.Where(x => !firstIds.Contains(x.Key)).Select(x => x.Key).ToList();
        if (extra.Count > 0)
        {
            warnings.Add($"It has {DescribeIds(extra)}, which {firstLanguage} doesn't have, so the game can't show them.");
        }

        return compiled;
    }

    private static string? CheckValues(
        IReadOnlyList<TextPart> parts,
        IReadOnlyList<TextValueInfo> firstValues,
        string firstLanguage)
    {
        foreach (var part in parts)
        {
            var error = part switch
            {
                TextValue value => CheckValue(value.Name, value.IsNumber ? TextValueKind.Number : null, firstValues, firstLanguage),
                TextPlural plural => CheckValue(plural.Name, TextValueKind.Number, firstValues, firstLanguage) ??
                    plural.Cases.Select(x => CheckValues(x.Parts, firstValues, firstLanguage)).FirstOrDefault(x => x != null),
                TextSelect select => CheckValue(select.Name, TextValueKind.Text, firstValues, firstLanguage) ??
                    select.Cases.Select(x => CheckValues(x.Parts, firstValues, firstLanguage)).FirstOrDefault(x => x != null),
                _ => null
            };
            if (error != null)
            {
                return error;
            }
        }

        return null;
    }

    private static string? CheckValue(
        string name,
        TextValueKind? kind,
        IReadOnlyList<TextValueInfo> firstValues,
        string firstLanguage)
    {
        var first = firstValues.FirstOrDefault(x => x.Name == name);
        if (first == null)
        {
            var names = firstValues.Count == 0 ? "none" : string.Join(", ", firstValues.Select(x => $"{{{x.Name}}}"));
            return $"It has {{{name}}}, which isn't a value of the text in {firstLanguage}: its values are {names}.";
        }

        if (kind != null && kind != first.Kind)
        {
            return first.Kind == TextValueKind.Number
                ? $"It uses {{{name}}} as a choice of words, and in {firstLanguage} it's a number."
                : $"It uses {{{name}}} as a number, and in {firstLanguage} it's a choice of words.";
        }

        return null;
    }

    private static void CheckPlurals(
        string language,
        TextsJsonEntry entry,
        RawFile file,
        IReadOnlyList<TextPart> parts,
        List<string> warnings)
    {
        foreach (var part in parts)
        {
            switch (part)
            {
                case TextPlural plural:
                    CheckPlural(language, plural, $"{Where(file, entry)}: \"{entry.Key}\"", warnings);

                    foreach (var pluralCase in plural.Cases)
                    {
                        CheckPlurals(language, entry, file, pluralCase.Parts, warnings);
                    }

                    break;
                case TextSelect select:
                    foreach (var selectCase in select.Cases)
                    {
                        CheckPlurals(language, entry, file, selectCase.Parts, warnings);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static void CheckPlural(
        string language,
        TextPlural plural,
        string where,
        List<string> warnings)
    {
        var plurals = plural.IsOrdinal ? CldrPlurals.Ordinals : CldrPlurals.Cardinals;
        var locale = plurals.FindLocale(language) ?? CldrPlurals.Root;
        var categories = plurals.GetCategories(locale);
        var kind = plural.IsOrdinal ? "ordinals" : "plurals";
        var names = string.Join(", ", categories.Select(ToName));
        var cases = plural.Cases.Where(x => x.Category != null).Select(x => ToCategory(x.Category!)).ToList();
        var unused = cases.Where(x => !categories.Contains(x)).ToList();
        if (unused.Count > 0)
        {
            warnings.Add($"{where}: {string.Join(", ", unused.Select(ToName))} never applies in {language}, whose {kind} are {names}.");
        }

        var numbers = plural.Cases.Where(x => x.Number != null).Select(x => x.Number!.Value - plural.Offset).ToHashSet();
        var lacking = categories
            .Where(x => x != PluralCategory.Other && !cases.Contains(x) && !plurals.IsCovered(locale, x, numbers))
            .ToList();
        if (lacking.Count > 0)
        {
            warnings.Add($"{where}: {{{plural.Name}, ...}} has no case {string.Join(", ", lacking.Select(ToName))}, which {language} has for its {kind}, so other shows in its place.");
        }
    }

    private static string ToName(PluralCategory category)
    {
        return TextSyntax.PluralCategories[(int)category];
    }

    private static TextMessage Compile(IReadOnlyList<TextPart> parts, IReadOnlyList<TextValueInfo> values)
    {
        var compiled = new List<TextMessage.Part>();
        foreach (var part in parts)
        {
            compiled.Add(part switch
            {
                TextLiteral literal => new TextMessage.LiteralPart(literal.Text),
                TextValue value => IndexOf(values, value.Name) is var index && values[index].Kind == TextValueKind.Number
                    ? new TextMessage.NumberPart(index)
                    : new TextMessage.TextPart(index),
                TextPound => new TextMessage.PoundPart(),
                TextPlural plural => new TextMessage.PluralPart(
                    IndexOf(values, plural.Name),
                    plural.IsOrdinal,
                    plural.Offset,
                    [.. plural.Cases.Where(x => x.Number != null).Select(x => new TextMessage.PluralNumberCase(x.Number!.Value, Compile(x.Parts, values)))],
                    [.. plural.Cases.Where(x => x.Category != null).Select(x => new TextMessage.PluralCategoryCase(ToCategory(x.Category!), Compile(x.Parts, values)))]),
                TextSelect select => new TextMessage.SelectPart(
                    IndexOf(values, select.Name),
                    [.. select.Cases.Select(x => new TextMessage.SelectCase(x.Keyword, Compile(x.Parts, values)))]),
                _ => throw new InvalidOperationException($"Texts have no part {part.GetType().Name}.")
            });
        }

        return new TextMessage(compiled);
    }

    private static int IndexOf(IReadOnlyList<TextValueInfo> values, string name)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i].Name == name)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"The text has no value {name}.");
    }

    private static PluralCategory ToCategory(string category)
    {
        return Enum.Parse<PluralCategory>(category, ignoreCase: true);
    }

    private static PluralRules GetRules(string language, CldrPlurals plurals)
    {
        var locale = plurals.FindLocale(language);
        return locale == null ? PluralRules.OnlyOther : plurals.GetRules(locale);
    }

    private static string GetCharacters(RawFile file)
    {
        var characters = new StringBuilder();
        foreach (var entry in file.Entries)
        {
            var parts = TextSyntax.Parse(entry.Value, out var error);
            if (error != null)
            {
                characters.Append(entry.Value);
                continue;
            }

            AddCharacters(parts, characters);
        }

        return characters.ToString();
    }

    private static void AddCharacters(IReadOnlyList<TextPart> parts, StringBuilder characters)
    {
        foreach (var part in parts)
        {
            switch (part)
            {
                case TextLiteral literal:
                    characters.Append(literal.Text);
                    break;
                case TextValue { IsNumber: true }:
                case TextPound:
                    characters.Append("-0123456789");
                    break;
                case TextPlural plural:
                    foreach (var pluralCase in plural.Cases)
                    {
                        AddCharacters(pluralCase.Parts, characters);
                    }

                    break;
                case TextSelect select:
                    foreach (var selectCase in select.Cases)
                    {
                        AddCharacters(selectCase.Parts, characters);
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private static List<string> UpdateCharacters(AssetProject project, RawTexts texts)
    {
        var current = texts.Files.ToDictionary(x => x.Key, x => GetCharacters(x.Value), StringComparer.Ordinal);
        var previous = CharactersOfProjects.GetValueOrDefault(project.RawPath);
        CharactersOfProjects[project.RawPath] = current;
        if (previous == null)
        {
            return [];
        }

        return current.Keys.Union(previous.Keys)
            .Where(language => !SameCharacters(current.GetValueOrDefault(language), previous.GetValueOrDefault(language)))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static bool SameCharacters(string? a, string? b)
    {
        return ToSet(a).SetEquals(ToSet(b));

        static HashSet<int> ToSet(string? text)
        {
            return text == null ? [] : text.EnumerateRunes().Select(x => x.Value).ToHashSet();
        }
    }

    private static int DeleteCooked(
        AssetProject project,
        string cookedDirectory,
        IReadOnlyCollection<string> languages)
    {
        if (!Directory.Exists(cookedDirectory))
        {
            return 0;
        }

        var languagesName = Path.GetFileName(LanguagesFile.Path);
        var kept = languages.Select(x => x + TextsFile.Extension).ToHashSet(StringComparer.Ordinal);
        var deleted = 0;
        foreach (var path in Directory.EnumerateFiles(cookedDirectory, "*" + TextsFile.Extension))
        {
            var name = Path.GetFileName(path);
            if (kept.Contains(name) || (name == languagesName && languages.Count > 0))
            {
                continue;
            }

            File.Delete(path);
            deleted++;
            if (name != languagesName)
            {
                Log.Deleted(project, Path.Combine(GetRawDirectory(project), Path.GetFileNameWithoutExtension(name) + JsonExtension), "texts were");
            }
        }

        return deleted;
    }

    private static bool Write(string cookedPath, Action<Stream> write)
    {
        using var stream = new MemoryStream();
        write(stream);
        var bytes = stream.ToArray();
        if (File.Exists(cookedPath) && File.ReadAllBytes(cookedPath).AsSpan().SequenceEqual(bytes))
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cookedPath)!);
        var temporaryPath = cookedPath + Cooker.TemporaryExtension;
        File.WriteAllBytes(temporaryPath, bytes);
        File.Move(temporaryPath, cookedPath, overwrite: true);
        return true;
    }

    private static string Describe(string path, TextsJsonError error)
    {
        return $"{Path.GetFileName(path)}:{error.Position.Line + 1}:{error.Position.Column + 1}: {error.Message}";
    }

    private static string? Describe(IReadOnlyList<string> warnings)
    {
        return warnings.Count == 0 ? null : string.Join(Environment.NewLine, warnings.Select(x => "  " + x));
    }

    private static string DescribeIds(List<string> ids)
    {
        var described = string.Join(", ", ids.Take(MostIdsDescribed).Select(x => $"\"{x}\""));
        return ids.Count > MostIdsDescribed ? $"{described} and {ids.Count - MostIdsDescribed} more" : described;
    }

    private static string Where(RawFile file, TextsJsonEntry entry)
    {
        return $"{Path.GetFileName(file.Path)}:{entry.Position.Line + 1}";
    }

    internal sealed record LanguageTexts(
        string RawPath,
        TextsFile File,
        IReadOnlyList<string> Warnings);

    internal sealed record CompiledTexts(
        IReadOnlyList<LanguageTexts> Texts,
        LanguagesFile? Languages,
        string? Error,
        string? ErrorPath);

    private sealed record RawFile(
        string Path,
        IReadOnlyList<TextsJsonEntry> Entries,
        TextsJsonError? Error);

    private sealed record RawTexts(
        Dictionary<string, RawFile> Files,
        string? FirstLanguage,
        string? Error,
        string? ErrorPath);

    private sealed record CompiledText(
        string Id,
        IReadOnlyList<TextValueInfo> Values,
        TextMessage Message);
}
