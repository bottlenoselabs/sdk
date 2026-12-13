// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0003;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StringAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0003",
        "Games don't use C# strings",
        "{0} is a C# string, which the garbage collector keeps: use UTF-8, such as \"text\"u8, StringName, StringFixedSize or StringDynamicSize");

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
        context.RegisterOperationAction(AnalyzeLiteral, OperationKind.Literal);
        context.RegisterOperationAction(AnalyzeInterpolatedString, OperationKind.InterpolatedString);
        context.RegisterOperationAction(AnalyzeNameOf, OperationKind.NameOf);
    }

    private static void AnalyzeLiteral(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type?.SpecialType == SpecialType.System_String && !GameCodeTypes.IsInAttribute(operation.Syntax) &&
            !GameCodeTypes.IsConstantDeclaration(operation.Syntax))
        {
            GameCodeReports.Report(context, operation.Syntax, Descriptor, "This literal");
        }
    }

    private static void AnalyzeInterpolatedString(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax))
        {
            GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, "This interpolated string");
        }
    }

    private static void AnalyzeNameOf(OperationAnalysisContext context)
    {
        if (!GameCodeTypes.IsInAttribute(context.Operation.Syntax))
        {
            GameCodeReports.Report(context, context.Operation.Syntax, Descriptor, "nameof");
        }
    }
}
