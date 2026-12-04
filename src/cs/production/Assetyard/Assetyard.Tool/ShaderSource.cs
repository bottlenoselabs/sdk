// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
    ///     Compiles a shader. Throws <see cref="InvalidDataException" /> with the compiler's errors.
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
        var compilation = CSharpCompilation.Create(
            "Shader",
            trees,
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidDataException(string.Join(
                Environment.NewLine,
                errors.Select(error => Format(error.Location, $"{error.Id}: {error.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"))));
        }

        return compilation;
    }

    /// <summary>
    ///     Creates the exception for something in the shader that's wrong.
    /// </summary>
    public static InvalidDataException CreateError(Location location, string message)
    {
        return new InvalidDataException(Format(location, message));
    }

    // As the HLSL compiler writes its errors
    private static string Format(Location location, string message)
    {
        var position = location.GetLineSpan();
        return $"  {position.Path}:{position.StartLinePosition.Line + 1}:{position.StartLinePosition.Character + 1}: error: {message}";
    }

    [GeneratedRegex(@"^#:include[ \t]+([^\r\n]+)", RegexOptions.Multiline)]
    private static partial Regex Includes();
}
