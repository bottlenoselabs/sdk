// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0007;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DelegateAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0007",
        "Games don't use delegates or lambdas",
        "{0} is a delegate, which the garbage collector keeps: use a function pointer, delegate*, to a static method");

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
        context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        context.RegisterOperationAction(AnalyzeDelegateCreation, OperationKind.DelegateCreation);
        context.RegisterOperationAction(AnalyzeAnonymousFunction, OperationKind.AnonymousFunction);
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Delegate && GameCodeTypes.IsDeclaredByCode(type))
        {
            GameCodeReports.Report(context, type, Descriptor, $"'{type.Name}'");
        }
    }

    private static void AnalyzeDelegateCreation(OperationAnalysisContext context)
    {
        var target = ((IDelegateCreationOperation)context.Operation).Target;
        var subject = target is IMethodReferenceOperation reference ? $"'{reference.Method.Name}' as a delegate" : "This lambda";
        GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, subject);
    }

    private static void AnalyzeAnonymousFunction(OperationAnalysisContext context)
    {
        if (context.Operation.Parent is not IDelegateCreationOperation)
        {
            GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, "This lambda");
        }
    }
}
