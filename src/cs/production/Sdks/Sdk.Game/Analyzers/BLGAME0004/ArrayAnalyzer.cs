// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0004;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArrayAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0004",
        "Games don't use arrays",
        "{0} is an array, which the garbage collector keeps: use Span<T>, an [InlineArray] struct or memory from an allocator");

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

        GameCodeTypeUses.Register(context, Descriptor, collectionExpressionSubject: "This collection expression");
        context.RegisterOperationAction(AnalyzeArrayCreation, OperationKind.ArrayCreation);
        context.RegisterOperationAction(AnalyzeArgument, OperationKind.Argument);
    }

    private static void AnalyzeArrayCreation(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax) && !context.Operation.IsImplicit)
        {
            GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, "This");
        }
    }

    private static void AnalyzeArgument(OperationAnalysisContext context)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.ArgumentKind == ArgumentKind.ParamArray && !GameCodeTypes.IsInAttribute(argument.Syntax))
        {
            var name = argument.Parameter?.ContainingSymbol.Name ?? string.Empty;
            GameCodeReports.Report(context, argument.Syntax, Descriptor, $"The params argument of '{name}'");
        }
    }
}
