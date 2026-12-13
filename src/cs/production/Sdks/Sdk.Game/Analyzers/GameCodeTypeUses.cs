// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal sealed class GameCodeTypeUses(
    DiagnosticDescriptor descriptor,
    bool isNamingType,
    string? collectionExpressionSubject)
{
    private const string ThisType = "This type";

    public static void Register(
        CompilationStartAnalysisContext context,
        DiagnosticDescriptor descriptor,
        bool isNamingType = false,
        string? collectionExpressionSubject = null)
    {
        var uses = new GameCodeTypeUses(descriptor, isNamingType, collectionExpressionSubject);
        context.RegisterSyntaxNodeAction(
            uses.AnalyzeTypeSyntax,
            SyntaxKind.PredefinedType,
            SyntaxKind.IdentifierName,
            SyntaxKind.GenericName,
            SyntaxKind.QualifiedName,
            SyntaxKind.AliasQualifiedName,
            SyntaxKind.ArrayType);
        context.RegisterOperationAction(uses.AnalyzeInvocation, OperationKind.Invocation);
        context.RegisterOperationAction(uses.AnalyzeMemberReference, OperationKind.PropertyReference, OperationKind.FieldReference);
        context.RegisterOperationAction(uses.AnalyzeCollectionExpression, OperationKind.CollectionExpression);
    }

    private void AnalyzeTypeSyntax(SyntaxNodeAnalysisContext context)
    {
        var node = context.Node;
        if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax ||
            node.Parent is MemberAccessExpressionSyntax access && access.Name == node ||
            IsInUsingDirective(node) ||
            GameCodeTypes.IsInAttribute(node) ||
            node.Parent is NameEqualsSyntax or TypeConstraintSyntax or ArrayCreationExpressionSyntax ||
            GameCodeTypes.IsInObjectOverrideSignature(node) ||
            GameCodeTypes.IsConstantDeclaration(node))
        {
            return;
        }

        var type = node is ArrayTypeSyntax
            ? context.SemanticModel.GetTypeInfo(node, context.CancellationToken).Type
            : context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol as ITypeSymbol;
        if (type != null && IsFound(type))
        {
            GameCodeReports.Report(context, node, descriptor, isNamingType ? GetName(type) : ThisType);
        }
    }

    private void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!GameCodeTypes.IsLinq(method) && !IsFromThisAssembly(context, method) && !method.ReturnsVoid)
        {
            ReportResult(context, invocation.Syntax, method.ReturnType, method.Name);
        }
    }

    private void AnalyzeMemberReference(OperationAnalysisContext context)
    {
        var operation = (IMemberReferenceOperation)context.Operation;
        if (!IsFromThisAssembly(context, operation.Member) && operation.Type != null && !GameCodeTypes.IsInAttribute(operation.Syntax))
        {
            ReportResult(context, operation.Syntax, operation.Type, operation.Member.Name);
        }
    }

    private void AnalyzeCollectionExpression(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type != null && IsFound(operation.Type) && !GameCodeTypes.IsInAttribute(operation.Syntax))
        {
            GameCodeReports.Report(context, operation.Syntax, descriptor, collectionExpressionSubject ?? operation.Type.Name);
        }
    }

    private void ReportResult(
        OperationAnalysisContext context,
        SyntaxNode node,
        ITypeSymbol type,
        string member)
    {
        if (IsFound(type))
        {
            GameCodeReports.Report(context, node, descriptor, isNamingType ? GetName(type) : $"What '{member}' gives");
        }
    }

    private bool IsFound(ITypeSymbol type)
    {
        return GameCodeTypes.GetDescriptor(type) == descriptor;
    }

    private static string GetName(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }

    private static bool IsFromThisAssembly(
        OperationAnalysisContext context,
        ISymbol symbol)
    {
        return SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, context.Compilation.Assembly);
    }

    private static bool IsInUsingDirective(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            if (current is UsingDirectiveSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
