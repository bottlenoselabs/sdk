// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0008;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BoxingAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0008",
        "Games don't box values",
        "Converting '{0}' to '{1}' boxes it on the garbage collector's heap: use a generic type parameter");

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

        context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
    }

    private static void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conversion = (IConversionOperation)context.Operation;
        if (conversion.GetConversion().IsBoxing && conversion.Operand.Type is { } from && conversion.Type is { } to &&
            !GameCodeTypes.IsInAttribute(conversion.Syntax))
        {
            GameCodeReports.Report(
                context,
                conversion.Operand.Syntax,
                Descriptor,
                from.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                to.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
        }
    }
}
