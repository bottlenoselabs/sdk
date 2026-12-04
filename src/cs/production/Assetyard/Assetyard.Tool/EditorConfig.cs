// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Assetyard;

/// <summary>
///     Reads the .editorconfig files for a shader, so its warnings are the same as in an editor.
/// </summary>
internal static class EditorConfig
{
    /// <summary>
    ///     Gets the options for each file, from the .editorconfig files in its folder and those above it.
    /// </summary>
    public static Dictionary<SyntaxTree, AnalyzerConfigOptionsResult> Read(IEnumerable<SyntaxTree> trees)
    {
        var files = trees.Where(tree => tree.FilePath.Length > 0).ToList();
        var configPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            for (var folder = Path.GetDirectoryName(file.FilePath); folder != null; folder = Path.GetDirectoryName(folder))
            {
                var configPath = Path.Combine(folder, ".editorconfig");
                if (File.Exists(configPath))
                {
                    configPaths.Add(configPath);
                }
            }
        }

        // It stops at a file with `root = true` itself
        var configs = AnalyzerConfigSet.Create(configPaths.Select(path => AnalyzerConfig.Parse(File.ReadAllText(path), path)).ToList());
        return files.ToDictionary(file => file, file => configs.GetOptionsForSourcePath(file.FilePath));
    }
}

/// <summary>
///     The options of analyzers, such as <c>assetyard_shader_max_calculations</c>.
/// </summary>
internal sealed class EditorConfigOptions(IReadOnlyDictionary<SyntaxTree, AnalyzerConfigOptionsResult> files) : AnalyzerConfigOptionsProvider
{
    public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(ImmutableDictionary<string, string>.Empty);

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
    {
        return files.TryGetValue(tree, out var options) ? new Options(options.AnalyzerOptions) : GlobalOptions;
    }

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
    {
        return GlobalOptions;
    }

    private sealed class Options(ImmutableDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            return values.TryGetValue(key, out value);
        }
    }
}

/// <summary>
///     The severities of warnings: <c>dotnet_diagnostic.(ID).severity</c>.
/// </summary>
internal sealed class EditorConfigSeverities(IReadOnlyDictionary<SyntaxTree, AnalyzerConfigOptionsResult> files) : SyntaxTreeOptionsProvider
{
    public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken)
    {
        return GeneratedKind.Unknown;
    }

    public override bool TryGetDiagnosticValue(
        SyntaxTree tree,
        string diagnosticId,
        CancellationToken cancellationToken,
        out ReportDiagnostic severity)
    {
        severity = ReportDiagnostic.Default;
        return files.TryGetValue(tree, out var options) && options.TreeOptions.TryGetValue(diagnosticId, out severity);
    }

    public override bool TryGetGlobalDiagnosticValue(
        string diagnosticId,
        CancellationToken cancellationToken,
        out ReportDiagnostic severity)
    {
        severity = ReportDiagnostic.Default;
        return false;
    }
}
