// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[Generator(LanguageNames.CSharp)]
public sealed class TextsGenerator : IIncrementalGenerator
{
    public const string TextsMetadata = "build_metadata.AdditionalFiles.DnaEngineTexts";

    private const string RootNamespaceProperty = "build_property.RootNamespace";
    private const string ClassName = "Texts";
    private const string Translations = "global::bottlenoselabs.DnaEngine.Application.Current.Translations";
    private const string Span = "global::System.ReadOnlySpan<char>";
    private const string ValuesSuffix = "_Values";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(static pair => pair.Right.GetOptions(pair.Left).TryGetValue(TextsMetadata, out var value) &&
                string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
            .Select(static (pair, cancellationToken) => new TextsSourceFile(
                pair.Left.Path,
                pair.Left.GetText(cancellationToken)?.ToString() ?? string.Empty))
            .Collect();
        var rootNamespace = context.AnalyzerConfigOptionsProvider
            .Select(static (options, _) => options.GlobalOptions.TryGetValue(RootNamespaceProperty, out var value) ? value : null);
        var model = files.Combine(rootNamespace)
            .Select(static (pair, _) => CreateModel(pair.Left, pair.Right));

        context.RegisterSourceOutput(model, static (sourceContext, textsModel) => Emit(sourceContext, textsModel));
    }

    internal static TextsModel? CreateModel(ImmutableArray<TextsSourceFile> files, string? rootNamespace)
    {
        if (files.IsDefaultOrEmpty)
        {
            return null;
        }

        var diagnostics = ImmutableArray.CreateBuilder<DiagnosticModel>();
        var languages = new Dictionary<string, TextsSourceFile>(StringComparer.Ordinal);
        TextsSourceFile? settingsFile = null;
        foreach (var file in files.OrderBy(x => x.Path, StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(file.Path);
            if (name == TextsLanguages.SettingsName)
            {
                settingsFile = file;
            }
            else if (TextsLanguages.ToLanguage(name) is { } language && !languages.ContainsKey(language))
            {
                languages[language] = file;
            }
        }

        var @namespace = string.IsNullOrWhiteSpace(rootNamespace) ? null : rootNamespace;
        IReadOnlyList<TextsJsonEntry>? settings = null;
        if (settingsFile != null)
        {
            settings = TextsJson.Read(settingsFile.Text, out var settingsError);
            if (settingsError != null)
            {
                diagnostics.Add(Create(Diagnostics.TextsFileUnreadable, settingsFile, settingsError.Position, settingsError.Message));
                return new TextsModel(@namespace, default, new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
            }
        }

        var firstLanguage = TextsLanguages.FindFirstLanguage(languages.Keys, settings, out var error);
        if (firstLanguage == null)
        {
            if (error != null)
            {
                var file = settingsFile ?? languages.Values.First();
                diagnostics.Add(Create(Diagnostics.TextsFirstLanguageUnknown, file, default, error));
            }

            return new TextsModel(@namespace, default, new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
        }

        var firstFile = languages[firstLanguage];
        var entries = TextsJson.Read(firstFile.Text, out var jsonError);
        if (jsonError != null)
        {
            diagnostics.Add(Create(Diagnostics.TextsFileUnreadable, firstFile, jsonError.Position, jsonError.Message));
            return new TextsModel(@namespace, default, new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
        }

        var texts = ImmutableArray.CreateBuilder<TextModel>();
        var idsOfMembers = new Dictionary<string, string>(StringComparer.Ordinal);
        var idsOfGroups = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var members = ToMembers(entry.Key, out var nameError);
            if (members == null)
            {
                diagnostics.Add(Create(Diagnostics.InvalidTextName, firstFile, entry.Position, entry.Key, nameError!));
                continue;
            }

            var memberPath = string.Join(".", members);
            if (idsOfMembers.TryGetValue(memberPath, out var otherId) || idsOfGroups.TryGetValue(memberPath, out otherId))
            {
                diagnostics.Add(Create(Diagnostics.DuplicateTextName, firstFile, entry.Position, otherId, entry.Key, memberPath));
                continue;
            }

            var group = FindLeafGroup(members, idsOfMembers);
            if (group != null)
            {
                diagnostics.Add(Create(Diagnostics.DuplicateTextName, firstFile, entry.Position, idsOfMembers[group], entry.Key, group));
                continue;
            }

            var parts = TextSyntax.Parse(entry.Value, out var syntaxError);
            var values = syntaxError == null ? TextSyntax.FindValues(parts, out syntaxError) : [];
            if (syntaxError != null)
            {
                diagnostics.Add(Create(Diagnostics.InvalidText, firstFile, entry.Position, entry.Key, syntaxError));
                continue;
            }

            idsOfMembers[memberPath] = entry.Key;
            for (var i = 1; i < members.Count; i++)
            {
                var groupPath = string.Join(".", members.Take(i));
                if (!idsOfGroups.ContainsKey(groupPath))
                {
                    idsOfGroups[groupPath] = entry.Key;
                }
            }

            texts.Add(new TextModel(
                entry.Key,
                new EquatableArray<string>([.. members]),
                new EquatableArray<TextValueModel>([.. values.Select(x => new TextValueModel(x.Name, x.Kind == TextValueKind.Number))])));
        }

        return new TextsModel(@namespace, new EquatableArray<TextModel>(texts.ToImmutable()), new EquatableArray<DiagnosticModel>(diagnostics.ToImmutable()));
    }

    internal static IReadOnlyList<string>? ToMembers(string id, out string? error)
    {
        var members = new List<string>();
        foreach (var segment in id.Split('.'))
        {
            if (segment.Length == 0)
            {
                error = "its parts between dots have words in them, such as menu.start.";
                return null;
            }

            if (!char.IsLetter(segment[0]))
            {
                error = $"'{segment}' starts with a letter, so that it can be a name in code.";
                return null;
            }

            var member = new StringBuilder(segment.Length);
            var isWordStart = true;
            foreach (var character in segment)
            {
                if (character is '_' or '-')
                {
                    isWordStart = true;
                    continue;
                }

                if (!char.IsLetterOrDigit(character))
                {
                    error = $"it has '{character}', and names of texts have letters, digits, and _, - or . between words.";
                    return null;
                }

                member.Append(isWordStart ? char.ToUpperInvariant(character) : character);
                isWordStart = false;
            }

            var name = member.ToString();
            var container = members.Count == 0 ? ClassName : members[members.Count - 1];
            if (name == container)
            {
                error = $"it's {name} in code, the same name as the class it's in.";
                return null;
            }

            members.Add(name);
        }

        error = null;
        return members;
    }

    private static string? FindLeafGroup(IReadOnlyList<string> members, Dictionary<string, string> idsOfMembers)
    {
        for (var i = 1; i < members.Count; i++)
        {
            var group = string.Join(".", members.Take(i));
            if (idsOfMembers.ContainsKey(group))
            {
                return group;
            }
        }

        return null;
    }

    private static DiagnosticModel Create(
        DiagnosticDescriptor descriptor,
        TextsSourceFile file,
        TextsJsonPosition position,
        params string[] arguments)
    {
        var start = new LinePosition(position.Line, position.Column);
        var end = new LinePosition(position.Line, position.Column + position.Length);
        return new DiagnosticModel(
            descriptor.Id,
            file.Path,
            new TextSpan(position.Offset, position.Length),
            new LinePositionSpan(start, end),
            new EquatableArray<string>([.. arguments]));
    }

    private static void Emit(SourceProductionContext context, TextsModel? model)
    {
        if (model == null)
        {
            return;
        }

        foreach (var diagnostic in model.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("#nullable enable");
        source.AppendLine();
        if (model.Namespace != null)
        {
            source.Append("namespace ").Append(model.Namespace).AppendLine(";");
            source.AppendLine();
        }

        source.Append("internal static partial class ").AppendLine(ClassName);
        source.AppendLine("{");
        EmitGroup(source, model.Texts.Items, 0, 1);
        source.AppendLine("}");
        context.AddSource("Texts.g.cs", source.ToString());
    }

    private static void EmitGroup(
        StringBuilder source,
        ImmutableArray<TextModel> texts,
        int depth,
        int indentLevel)
    {
        var indent = new string(' ', indentLevel * 4);
        var isFirst = true;
        foreach (var text in texts.Where(x => x.Members.Count == depth + 1))
        {
            if (!isFirst)
            {
                source.AppendLine();
            }

            isFirst = false;
            EmitText(source, text, indent);
        }

        foreach (var group in texts.Where(x => x.Members.Count > depth + 1).GroupBy(x => x.Members.Items[depth], StringComparer.Ordinal))
        {
            if (!isFirst)
            {
                source.AppendLine();
            }

            isFirst = false;
            source.Append(indent).Append("public static partial class ").AppendLine(group.Key);
            source.Append(indent).AppendLine("{");
            EmitGroup(source, [.. group], depth + 1, indentLevel + 1);
            source.Append(indent).AppendLine("}");
        }
    }

    private static void EmitText(
        StringBuilder source,
        TextModel text,
        string indent)
    {
        var name = text.Members.Items[text.Members.Count - 1];
        var id = SymbolDisplay(text.Id);
        if (text.Values.Count == 0)
        {
            source.Append(indent).Append("public static ").Append(Span).Append(' ').Append(name)
                .Append(" => ").Append(Translations).Append(".Get(").Append(id).AppendLine(");");
            return;
        }

        var values = text.Values.Items;
        var parameters = string.Join(", ", values.Select(x => $"{(x.IsNumber ? "long" : Span)} {TypeDeclarations.EscapeIdentifier(x.Name)}"));
        var arguments = string.Join(", ", values.Select(x => TypeDeclarations.EscapeIdentifier(x.Name)));
        var valuesType = name + ValuesSuffix;
        source.Append(indent).Append("public static ").Append(Span).Append(' ').Append(name).Append('(').Append(parameters).AppendLine(")");
        source.Append(indent).AppendLine("{");
        source.Append(indent).Append("    return ").Append(Translations).Append(".Format(").Append(id)
            .Append(", new ").Append(valuesType).Append('(').Append(arguments).AppendLine("));");
        source.Append(indent).AppendLine("}");
        source.AppendLine();
        source.Append(indent).Append("private readonly ref struct ").Append(valuesType).AppendLine(" : global::bottlenoselabs.DnaEngine.ITextValues");
        source.Append(indent).AppendLine("{");
        for (var i = 0; i < values.Length; i++)
        {
            source.Append(indent).Append("    private readonly ").Append(values[i].IsNumber ? "long" : Span).Append(" _value").Append(i).AppendLine(";");
        }

        source.AppendLine();
        source.Append(indent).Append("    public ").Append(valuesType).Append('(').Append(parameters).AppendLine(")");
        source.Append(indent).AppendLine("    {");
        for (var i = 0; i < values.Length; i++)
        {
            source.Append(indent).Append("        _value").Append(i).Append(" = ").Append(TypeDeclarations.EscapeIdentifier(values[i].Name)).AppendLine(";");
        }

        source.Append(indent).AppendLine("    }");
        source.AppendLine();
        EmitGetter(source, indent, "long GetNumber", values, isNumber: true, "0");
        source.AppendLine();
        EmitGetter(source, indent, Span + " GetText", values, isNumber: false, "default");
        source.Append(indent).AppendLine("}");
    }

    private static void EmitGetter(
        StringBuilder source,
        string indent,
        string signature,
        ImmutableArray<TextValueModel> values,
        bool isNumber,
        string fallback)
    {
        source.Append(indent).Append("    public ").Append(signature).AppendLine("(int index)");
        source.Append(indent).AppendLine("    {");
        source.Append(indent).AppendLine("        switch (index)");
        source.Append(indent).AppendLine("        {");
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i].IsNumber == isNumber)
            {
                source.Append(indent).Append("            case ").Append(i.ToString(CultureInfo.InvariantCulture)).Append(": return _value").Append(i).AppendLine(";");
            }
        }

        source.Append(indent).Append("            default: return ").Append(fallback).AppendLine(";");
        source.Append(indent).AppendLine("        }");
        source.Append(indent).AppendLine("    }");
    }

    private static string SymbolDisplay(string text)
    {
        return Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, quote: true);
    }
}
