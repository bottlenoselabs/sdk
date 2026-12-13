// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultAnalyzer : DiagnosticAnalyzer
{
    private static readonly ImmutableArray<string> ResultTypeNames =
    [
        "bottlenoselabs.Sdk.Game.Dna.Framework.Results.Result",
        "bottlenoselabs.Sdk.Game.Dna.Framework.Results.Result`1",
        "bottlenoselabs.DnaEngine.CommandResult"
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.ResultIgnored];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(StartCompilation);
    }

    private static void StartCompilation(CompilationStartAnalysisContext context)
    {
        var resultTypes = ImmutableArray.CreateBuilder<INamedTypeSymbol>();
        foreach (var name in ResultTypeNames)
        {
            if (context.Compilation.GetTypeByMetadataName(name) is { } type)
            {
                resultTypes.Add(type);
            }
        }

        if (resultTypes.Count == 0)
        {
            return;
        }

        var types = resultTypes.ToImmutable();
        context.RegisterOperationAction(operationContext => AnalyzeStatement(operationContext, types), OperationKind.ExpressionStatement);
    }

    private static void AnalyzeStatement(OperationAnalysisContext context, ImmutableArray<INamedTypeSymbol> resultTypes)
    {
        var operation = ((IExpressionStatementOperation)context.Operation).Operation;
        while (operation is IConditionalAccessOperation conditionalAccess)
        {
            operation = conditionalAccess.WhenNotNull;
        }

        if (operation is not IInvocationOperation invocation || invocation.Type is not INamedTypeSymbol type)
        {
            return;
        }

        foreach (var resultType in resultTypes)
        {
            if (SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, resultType))
            {
                context.ReportDiagnostic(Diagnostic.Create(Diagnostics.ResultIgnored, invocation.Syntax.GetLocation(), invocation.TargetMethod.Name));
                return;
            }
        }
    }
}
