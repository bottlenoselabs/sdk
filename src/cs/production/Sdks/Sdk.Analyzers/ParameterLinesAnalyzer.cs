// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterLinesAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "BLSTYLE0001";

    private const string MaximumOption = "csharp_max_formal_parameters_on_line";
    private const string PrimaryConstructorMaximumOption = "csharp_max_primary_constructor_parameters_on_line";
    private const int DefaultMaximum = 2;

    private static readonly DiagnosticDescriptor Descriptor = new(
        DiagnosticId,
        "Parameters should each be on their own line",
        "'{0}' has {1} parameters, and {2} is the most for one line: put each on its own line",
        "bottlenoselabs.Sdk",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md#parameters-on-their-own-lines");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Descriptor];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Analyze);
    }

    internal static bool IsOnNewLine(ParameterSyntax parameter)
    {
        var separator = parameter.GetFirstToken().GetPreviousToken();
        var lines = parameter.SyntaxTree.GetText().Lines;
        return lines.GetLineFromPosition(separator.SpanStart).LineNumber != lines.GetLineFromPosition(parameter.SpanStart).LineNumber;
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Tree);
        var otherMaximum = GetMaximum(options, MaximumOption);
        var primaryConstructorMaximum = GetMaximum(options, PrimaryConstructorMaximumOption);
        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var list in root.DescendantNodes().OfType<BaseParameterListSyntax>())
        {
            var parameters = list.Parameters;
            var maximum = list.Parent is TypeDeclarationSyntax ? primaryConstructorMaximum : otherMaximum;
            if (parameters.Count > maximum && GetName(list.Parent) is { } name && !parameters.All(IsOnNewLine))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptor, name.GetLocation(), name.ValueText, parameters.Count, maximum));
            }
        }
    }

    private static SyntaxToken? GetName(SyntaxNode? declaration)
    {
        return declaration switch
        {
            TypeDeclarationSyntax type => type.Identifier,
            DelegateDeclarationSyntax type => type.Identifier,
            ConstructorDeclarationSyntax constructor => constructor.Identifier,
            MethodDeclarationSyntax method => method.Identifier,
            LocalFunctionStatementSyntax function => function.Identifier,
            IndexerDeclarationSyntax indexer => indexer.ThisKeyword,
            OperatorDeclarationSyntax @operator => @operator.OperatorToken,
            _ => null
        };
    }

    private static int GetMaximum(AnalyzerConfigOptions options, string name)
    {
        return options.TryGetValue(name, out var value) &&
               int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var maximum)
            ? maximum
            : DefaultMaximum;
    }
}
