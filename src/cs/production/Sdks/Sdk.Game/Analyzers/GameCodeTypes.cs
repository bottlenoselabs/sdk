// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0002;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0003;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0004;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0005;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0007;
using bottlenoselabs.Sdk.Game.Analyzers.BLGAME0009;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.Sdk.Game.Analyzers;

internal static class GameCodeTypes
{
    public static DiagnosticDescriptor? GetDescriptor(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol)
        {
            return ArrayAnalyzer.Descriptor;
        }

        if (type.SpecialType == SpecialType.System_String)
        {
            return StringAnalyzer.Descriptor;
        }

        if (type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic)
        {
            return ObjectAnalyzer.Descriptor;
        }

        if (type.TypeKind == TypeKind.Delegate)
        {
            return DelegateAnalyzer.Descriptor;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (space == "System.Collections.Immutable")
        {
            return CollectionAnalyzer.Descriptor;
        }

        if (type.IsValueType)
        {
            return null;
        }

        var isComparer = space == "System.Collections.Generic" && type.Name is "EqualityComparer" or "Comparer";
        if ((space == "System.Collections" || space.StartsWith("System.Collections.", System.StringComparison.Ordinal) ||
            (space == "System.Text" && type.Name == "StringBuilder")) && !isComparer)
        {
            return CollectionAnalyzer.Descriptor;
        }

        return space == "System.Threading.Tasks" ? StateMachineAnalyzer.Descriptor : null;
    }

    public static bool IsLinq(IMethodSymbol method)
    {
        return method.ContainingNamespace?.ToDisplayString().StartsWith("System.Linq", System.StringComparison.Ordinal) == true;
    }

    public static bool IsDeclaredByCode(INamedTypeSymbol type)
    {
        if (type.IsImplicitlyDeclared)
        {
            return false;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsAttribute(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (current.Name == "Attribute" && current.ContainingNamespace?.ToDisplayString() == "System")
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsInObjectOverrideSignature(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            if (current is BlockSyntax or ArrowExpressionClauseSyntax or TypeDeclarationSyntax)
            {
                return false;
            }

            if (current is MethodDeclarationSyntax method)
            {
                return method.Modifiers.Any(SyntaxKind.OverrideKeyword) &&
                       method.Identifier.ValueText is "Equals" or "GetHashCode";
            }
        }

        return false;
    }

    public static bool IsConstantDeclaration(SyntaxNode node)
    {
        for (var current = node.Parent; current != null; current = current.Parent)
        {
            switch (current)
            {
                case FieldDeclarationSyntax field:
                    return field.Modifiers.Any(SyntaxKind.ConstKeyword);
                case LocalDeclarationStatementSyntax local:
                    return local.IsConst;
                case BlockSyntax or TypeDeclarationSyntax or ArrowExpressionClauseSyntax:
                    return false;
            }
        }

        return false;
    }

    public static bool IsInAttribute(SyntaxNode node)
    {
        for (SyntaxNode? current = node; current != null; current = current.Parent)
        {
            if (current is AttributeSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
