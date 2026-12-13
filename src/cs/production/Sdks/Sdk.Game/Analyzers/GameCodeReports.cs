// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal static class GameCodeReports
{
    public static void Report(
        SymbolAnalysisContext context,
        ISymbol symbol,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        foreach (var location in symbol.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, location, arguments));
            }
        }
    }

    public static void Report(
        SyntaxNodeAnalysisContext context,
        SyntaxNode node,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        context.ReportDiagnostic(Diagnostic.Create(descriptor, node.GetLocation(), arguments));
    }

    public static void Report(
        OperationAnalysisContext context,
        SyntaxNode node,
        DiagnosticDescriptor descriptor,
        params object[] arguments)
    {
        context.ReportDiagnostic(Diagnostic.Create(descriptor, node.GetLocation(), arguments));
    }
}
