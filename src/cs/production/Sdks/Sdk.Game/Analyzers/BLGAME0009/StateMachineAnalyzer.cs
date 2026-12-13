// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0009;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StateMachineAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0009",
        "Games don't use async or iterators",
        "{0} makes a state machine on the garbage collector's heap: use jobs, or a struct enumerator");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Descriptor];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (!GameCodeOptions.IsEnabled(context.Options))
        {
            return;
        }

        GameCodeTypeUses.Register(context, Descriptor);
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
        context.RegisterOperationAction(AnalyzeLocalFunction, OperationKind.LocalFunction);
        context.RegisterOperationAction(AnalyzeAwait, OperationKind.Await);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (GetStateMachine(method) is { } kind)
        {
            GameCodeReports.Report(context, method, Descriptor, $"The {kind} '{method.Name}'");
        }
    }

    private static void AnalyzeLocalFunction(OperationAnalysisContext context)
    {
        var method = ((ILocalFunctionOperation)context.Operation).Symbol;
        if (GetStateMachine(method) is { } kind)
        {
            GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, $"The {kind} '{method.Name}'");
        }
    }

    private static void AnalyzeAwait(OperationAnalysisContext context)
    {
        GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, "This await");
    }

    private static string? GetStateMachine(IMethodSymbol method)
    {
        if (method.IsAsync)
        {
            return "async method";
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (IsIterator(reference.GetSyntax()))
            {
                return "iterator";
            }
        }

        return null;
    }

    private static bool IsIterator(SyntaxNode function)
    {
        foreach (var child in function.ChildNodes())
        {
            foreach (var node in child.DescendantNodesAndSelf(static x => x is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)))
            {
                if (node is YieldStatementSyntax)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
