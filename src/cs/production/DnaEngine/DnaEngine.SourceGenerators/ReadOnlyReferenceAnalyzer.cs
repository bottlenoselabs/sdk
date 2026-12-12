// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ReadOnlyReferenceAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Diagnostics.ChangesACopy];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var canChangeItsStruct = method is { IsStatic: false, IsReadOnly: false, IsOverride: false, IsImplicitlyDeclared: false, MethodKind: MethodKind.Ordinary } &&
                                 method.ContainingType is { IsValueType: true, IsReadOnly: false, TypeKind: TypeKind.Struct };
        if (!canChangeItsStruct || invocation.Instance is not { } instance || !IsReadOnlyReference(instance))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Diagnostics.ChangesACopy,
            invocation.Syntax.GetLocation(),
            method.Name,
            method.ContainingType.Name));
    }

    private static bool IsReadOnlyReference(IOperation operation)
    {
        while (true)
        {
            switch (operation)
            {
                case IParenthesizedOperation parenthesized:
                    operation = parenthesized.Operand;
                    continue;
                case IFieldReferenceOperation { Instance: { Type.IsValueType: true } owner }:
                    operation = owner;
                    continue;
                case IInvocationOperation invocation:
                    return invocation.TargetMethod.RefKind == RefKind.RefReadOnly;
                case IPropertyReferenceOperation property:
                    return property.Property.RefKind == RefKind.RefReadOnly;
                case ILocalReferenceOperation local:
                    return local.Local.RefKind == RefKind.RefReadOnly;
                case IParameterReferenceOperation parameter:
                    return parameter.Parameter.RefKind is RefKind.In or RefKind.RefReadOnlyParameter;
                default:
                    return false;
            }
        }
    }
}
