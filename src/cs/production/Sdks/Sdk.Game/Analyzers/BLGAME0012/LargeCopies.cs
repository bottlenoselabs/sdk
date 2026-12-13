// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers.BLGAME0012;

internal sealed class LargeCopies(ImmutableHashSet<ITypeSymbol> allowedTypes)
{
    public const string AllowCopyAttributeName = "bottlenoselabs.Sdk.Game.Dna.Framework.Diagnostics.AllowCopyAttribute";
    public const int MaximumSize = 16;

    public void AnalyzeArgument(OperationAnalysisContext context)
    {
        var argument = (IArgumentOperation)context.Operation;
        if (argument.ArgumentKind == ArgumentKind.Explicit && argument.Parameter is { RefKind: RefKind.None } && IsExistingValue(argument.Value))
        {
            Check(context, argument.Syntax, argument.Value.Type);
        }
    }

    public void AnalyzeReturn(OperationAnalysisContext context)
    {
        var operation = (IReturnOperation)context.Operation;
        if (operation.ReturnedValue is { } value && context.ContainingSymbol is IMethodSymbol { ReturnsByRef: false, ReturnsByRefReadonly: false } &&
            IsExistingValue(value))
        {
            Check(context, value.Syntax, value.Type);
        }
    }

    public void AnalyzeAssignment(OperationAnalysisContext context)
    {
        var assignment = (ISimpleAssignmentOperation)context.Operation;
        if (!assignment.IsRef && IsExistingValue(assignment.Value))
        {
            Check(context, assignment.Syntax, assignment.Value.Type);
        }
    }

    public void AnalyzeVariable(OperationAnalysisContext context)
    {
        var declarator = (IVariableDeclaratorOperation)context.Operation;
        if (declarator.Symbol.RefKind != RefKind.None)
        {
            return;
        }

        if (declarator.Parent is IForEachLoopOperation)
        {
            Check(context, declarator.Syntax, declarator.Symbol.Type);
            return;
        }

        if ((declarator.Initializer ?? (declarator.Parent as IVariableDeclarationOperation)?.Initializer) is { } initializer &&
            IsExistingValue(initializer.Value))
        {
            Check(context, declarator.Syntax, initializer.Value.Type);
        }
    }

    private static bool IsExistingValue(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } or IParenthesizedOperation)
        {
            operation = operation is IConversionOperation conversion ? conversion.Operand : ((IParenthesizedOperation)operation).Operand;
        }

        return operation switch
        {
            ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation => true,
            IInlineArrayAccessOperation => true,
            IInstanceReferenceOperation { Type.IsValueType: true } => true,
            IInvocationOperation invocation => invocation.TargetMethod.ReturnsByRef || invocation.TargetMethod.ReturnsByRefReadonly,
            IPropertyReferenceOperation property => property.Property.ReturnsByRef || property.Property.ReturnsByRefReadonly,
            _ => false
        };
    }

    private void Check(
        OperationAnalysisContext context,
        SyntaxNode node,
        ITypeSymbol? type)
    {
        if (type is not { IsValueType: true } || type.TypeKind == TypeKind.Enum || type.SpecialType != SpecialType.None || IsAllowed(type) ||
            !TypeLayouts.TryGet(type, out var layout) || layout.Size <= MaximumSize)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            LargeCopyAnalyzer.Descriptor,
            node.GetLocation(),
            type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            layout.Size,
            MaximumSize));
    }

    private bool IsAllowed(ITypeSymbol type)
    {
        if (allowedTypes.Contains(type.OriginalDefinition))
        {
            return true;
        }

        foreach (var attribute in type.OriginalDefinition.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == AllowCopyAttributeName)
            {
                return true;
            }
        }

        return false;
    }
}
