// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0012;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LargeCopyAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor Descriptor = GameCodeDescriptors.Create(
        "BLGAME0012",
        "Games don't copy large structs",
        "This copies '{0}', which is {1} bytes, more than the {2} that fit in registers: use ref, in or ref readonly, or mark it [AllowCopy]");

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

        var copies = new LargeCopies(GetAllowedTypes(context.Compilation));
        context.RegisterOperationAction(copies.AnalyzeArgument, OperationKind.Argument);
        context.RegisterOperationAction(copies.AnalyzeReturn, OperationKind.Return);
        context.RegisterOperationAction(copies.AnalyzeAssignment, OperationKind.SimpleAssignment);
        context.RegisterOperationAction(copies.AnalyzeVariable, OperationKind.VariableDeclarator);
    }

    private static ImmutableHashSet<ITypeSymbol> GetAllowedTypes(Compilation compilation)
    {
        var builder = ImmutableHashSet.CreateBuilder<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == LargeCopies.AllowCopyAttributeName &&
                attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is ITypeSymbol type)
            {
                builder.Add(type.OriginalDefinition);
            }
        }

        return builder.ToImmutable();
    }
}
