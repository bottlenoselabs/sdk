// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using bottlenoselabs.Assetyard.Shaders.Analyzers;
using bottlenoselabs.Sdk.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads a shader in C# and the files it includes, and compiles them, without building a project: with this process's own .NET, and
///     the bottlenoselabs.Assetyard.Shaders next to it.
/// </summary>
internal static partial class ShaderSource
{
    // What the .NET SDK adds to a single-file C# app
    private const string ImplicitUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    // The feature is for the lines that start with #:, which are for the .NET SDK and editors
    private static readonly CSharpParseOptions ParseOptions =
        new CSharpParseOptions(LanguageVersion.Latest).WithFeatures([new KeyValuePair<string, string>("FileBasedProgram", "true")]);

    // The ones that the bottlenoselabs.Assetyard.Shaders package has for editors
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers = [new ShaderAnalyzer(), new ParameterLinesAnalyzer(), new DocumentationAnalyzer()];

    private static readonly Lazy<MetadataReference[]> References = new(() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator)
        .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) ||
                       Path.GetFileName(path) == "Assetyard.Shaders.dll")
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToArray());

    /// <summary>
    ///     Gets the full paths of the files that a shader includes with #:include, and that those include, whether they're there or not.
    /// </summary>
    public static IReadOnlyList<string> GetIncludes(string path)
    {
        var paths = new List<string> { path };
        for (var i = 0; i < paths.Count; i++)
        {
            if (i > 0 && !File.Exists(paths[i]))
            {
                continue;
            }

            foreach (Match include in Includes().Matches(File.ReadAllText(paths[i])))
            {
                var includedPath = Path.GetFullPath(include.Groups[1].Value.Trim(), Path.GetDirectoryName(paths[i])!);
                if (!paths.Contains(includedPath, StringComparer.OrdinalIgnoreCase))
                {
                    paths.Add(includedPath);
                }
            }
        }

        return paths[1..];
    }

    /// <summary>
    ///     Translates a shader to HLSL, with the analyzers' warnings about it, each on a line. Throws <see cref="InvalidDataException" /> with
    ///     the errors: those of the compiler, of the analyzers, and warnings that .editorconfig makes errors.
    /// </summary>
    public static (string Hlsl, string? Warnings) Translate(string path)
    {
        var compilation = Compile(path);
        ThrowOnErrors(compilation.GetDiagnostics());

        var diagnostics = Analyze(compilation);
        ThrowOnErrors(diagnostics);

        var shaderTree = compilation.SyntaxTrees.First(tree => tree.FilePath == path);
        var shader = ShaderTranslator.FindShaders(compilation.GetSemanticModel(shaderTree), CancellationToken.None).Single();
        var translation = ShaderTranslator.Translate(compilation, shader, Path.GetFileName(path));
        var warnings = diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning).ToList();
        return (translation.Hlsl, warnings.Count == 0 ? null : Format(warnings));
    }

    /// <summary>
    ///     Gets what the analyzers say about a shader, with the options in the .editorconfig files.
    /// </summary>
    public static IReadOnlyList<Diagnostic> Analyze(CSharpCompilation compilation)
    {
        var editorConfig = EditorConfig.Read(compilation.SyntaxTrees);
        return compilation
            .WithOptions(compilation.Options.WithSyntaxTreeOptionsProvider(new EditorConfigSeverities(editorConfig)))
            .WithAnalyzers(Analyzers, new AnalyzerOptions([], new EditorConfigOptions(editorConfig)))
            .GetAnalyzerDiagnosticsAsync()
            .GetAwaiter()
            .GetResult();
    }

    /// <summary>
    ///     Reads a shader with the files it includes, whether there are errors in them or not.
    /// </summary>
    public static CSharpCompilation Compile(string path)
    {
        var trees = new List<SyntaxTree>();
        foreach (var file in GetIncludes(path).Prepend(path))
        {
            if (!File.Exists(file))
            {
                throw new InvalidDataException($"  {path}: error: it includes {file}, which isn't there");
            }

            trees.Add(CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(file), Encoding.UTF8), ParseOptions, file));
        }

        trees.Add(CSharpSyntaxTree.ParseText(ImplicitUsings, ParseOptions));
        return CSharpCompilation.Create(
            "Shader",
            trees,
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static void ThrowOnErrors(IEnumerable<Diagnostic> diagnostics)
    {
        var errors = diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidDataException(Format(errors));
        }
    }

    // As the HLSL compiler writes its errors
    private static string Format(IEnumerable<Diagnostic> diagnostics)
    {
        var lines = diagnostics
            .Select(diagnostic => (Position: diagnostic.Location.GetLineSpan(), Diagnostic: diagnostic))
            .OrderBy(item => item.Position.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Position.StartLinePosition)
            .Select(item =>
            {
                var start = item.Position.StartLinePosition;
                var severity = item.Diagnostic.Severity == DiagnosticSeverity.Error ? "error" : "warning";
                return $"  {item.Position.Path}:{start.Line + 1}:{start.Character + 1}: {severity}: {item.Diagnostic.Id}: {item.Diagnostic.GetMessage(CultureInfo.InvariantCulture)}";
            });
        return string.Join(Environment.NewLine, lines);
    }

    [GeneratedRegex(@"^#:include[ \t]+([^\r\n]+)", RegexOptions.Multiline)]
    private static partial Regex Includes();
}
