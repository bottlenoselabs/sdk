// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Analyzers;

/// <summary>
///     Warns about XML documentation that says nothing. The compiler has the other checks, such as that public code has documentation, but an
///     empty summary is enough for it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DocumentationAnalyzer : DiagnosticAnalyzer
{
    private const string Category = "bottlenoselabs.Sdk";
    private const string HelpLink = "https://github.com/bottlenoselabs/sdk/blob/main/docs/reference.md#xml-documentation";
    private const string Summary = "summary";

    private static readonly DiagnosticDescriptor EmptyElement = new(
        "BLSTYLE0101",
        "XML documentation should have text",
        "<{0}> has no text: write it, or leave the element out",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink);

    private static readonly DiagnosticDescriptor NoSummary = new(
        "BLSTYLE0102",
        "XML documentation should have a summary",
        "The documentation has no <summary>, which is what editors show first",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLink);

    // Not <exception> or <seealso>: which one it is can be enough
    private static readonly ImmutableHashSet<string> ElementsWithText = [Summary, "remarks", "param", "typeparam", "returns", "value"];

    // They bring a summary from somewhere else
    private static readonly ImmutableHashSet<string> ElementsWithSummary = [Summary, "inheritdoc", "include"];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [EmptyElement, NoSummary];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Analyze);
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var trivia in root.DescendantTrivia())
        {
            if (trivia.GetStructure() is DocumentationCommentTriviaSyntax documentation)
            {
                Analyze(context, documentation);
            }
        }
    }

    private static void Analyze(SyntaxTreeAnalysisContext context, DocumentationCommentTriviaSyntax documentation)
    {
        var elements = documentation.Content.Where(node => GetName(node) != null).ToList();
        foreach (var element in elements)
        {
            var name = GetName(element)!;
            if (ElementsWithText.Contains(name) && !HasText(element))
            {
                context.ReportDiagnostic(Diagnostic.Create(EmptyElement, element.GetLocation(), name));
            }
        }

        // Extension blocks only have parameters to document. By its text, because this version of Roslyn doesn't have the final syntax for them
        var isExtensionBlock = documentation.ParentTrivia.Token.ValueText == "extension";
        if (elements.Count > 0 && !isExtensionBlock && !elements.Any(element => ElementsWithSummary.Contains(GetName(element)!)))
        {
            context.ReportDiagnostic(Diagnostic.Create(NoSummary, elements[0].GetLocation()));
        }
    }

    private static string? GetName(XmlNodeSyntax node)
    {
        return node switch
        {
            XmlElementSyntax element => element.StartTag.Name.LocalName.ValueText,
            XmlEmptyElementSyntax element => element.Name.LocalName.ValueText,
            _ => null
        };
    }

    // Or a reference, such as <see cref="..." />, which editors show as text
    private static bool HasText(XmlNodeSyntax node)
    {
        return node is XmlElementSyntax element && element.Content.Any(child => child switch
        {
            XmlTextSyntax text => text.TextTokens.Any(token => !string.IsNullOrWhiteSpace(token.ValueText)),
            XmlElementSyntax => HasText(child),
            XmlEmptyElementSyntax or XmlCDataSectionSyntax => true,
            _ => false
        });
    }
}
