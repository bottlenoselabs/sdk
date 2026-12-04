// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.Sdk.Analyzers;

/// <summary>
///     Puts each parameter of a declaration on its own line. Changes only the spaces and line breaks before parameters.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ParameterLinesCodeFixProvider))]
[Shared]
public sealed class ParameterLinesCodeFixProvider : CodeFixProvider
{
    private const string Title = "Put each parameter on its own line";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => [ParameterLinesAnalyzer.DiagnosticId];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider()
    {
        return FixAllProvider.Create(async (context, document, diagnostics) =>
        {
            return await FixAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false);
        });
    }

    /// <inheritdoc />
    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var action = CodeAction.Create(Title, cancellationToken => FixAsync(context.Document, context.Diagnostics, cancellationToken), Title);
        context.RegisterCodeFix(action, context.Diagnostics);
        return Task.CompletedTask;
    }

    private static async Task<Document> FixAsync(
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var options = await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        var indentation = options.GetOption(FormattingOptions.UseTabs, LanguageNames.CSharp)
            ? "\t"
            : new string(' ', options.GetOption(FormattingOptions.IndentationSize, LanguageNames.CSharp));
        var changes = diagnostics
            .Select(diagnostic => root!.FindToken(diagnostic.Location.SourceSpan.Start).Parent!)
            .SelectMany(declaration => GetChanges(declaration, text, indentation));
        return document.WithText(text.WithChanges(changes.OrderBy(change => change.Span.Start)));
    }

    private static IEnumerable<TextChange> GetChanges(
        SyntaxNode declaration,
        SourceText text,
        string indentation)
    {
        var list = declaration.ChildNodes().OfType<BaseParameterListSyntax>().Single();
        var parameterIndentation = GetIndentation(declaration, text) + indentation;
        foreach (var parameter in list.Parameters)
        {
            // Right after the parenthesis or comma, so a comment there stays with its parameter
            var start = parameter.GetFirstToken().GetPreviousToken().Span.End;
            var lineBreak = GetLineBreak(text);
            if (ParameterLinesAnalyzer.IsOnNewLine(parameter))
            {
                // Only its indentation
                start = text.Lines.GetLineFromPosition(parameter.SpanStart).Start;
                lineBreak = string.Empty;
            }

            var end = start + CountSpaces(text, start);
            yield return new TextChange(TextSpan.FromBounds(start, end), lineBreak + parameterIndentation);
        }
    }

    // That of the line where the declaration starts, after its attributes
    private static string GetIndentation(SyntaxNode declaration, SourceText text)
    {
        var firstToken = declaration.ChildNodesAndTokens().First(child => !child.IsKind(SyntaxKind.AttributeList));
        var lineStart = text.Lines.GetLineFromPosition(firstToken.SpanStart).Start;
        return text.ToString(new TextSpan(lineStart, CountSpaces(text, lineStart)));
    }

    private static int CountSpaces(SourceText text, int start)
    {
        var end = start;
        while (end < text.Length && (text[end] is ' ' or '\t'))
        {
            end++;
        }

        return end - start;
    }

    // The file's own
    private static string GetLineBreak(SourceText text)
    {
        var firstLine = text.Lines[0];
        return firstLine.End == firstLine.EndIncludingLineBreak ? "\n" : text.ToString(TextSpan.FromBounds(firstLine.End, firstLine.EndIncludingLineBreak));
    }
}
