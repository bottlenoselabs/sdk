// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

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
            return GameCodeDescriptors.Array;
        }

        if (type.SpecialType == SpecialType.System_String)
        {
            return GameCodeDescriptors.String;
        }

        if (type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic)
        {
            return GameCodeDescriptors.Object;
        }

        if (type.TypeKind == TypeKind.Delegate)
        {
            return GameCodeDescriptors.Delegate;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (space == "System.Collections.Immutable")
        {
            return GameCodeDescriptors.Collection;
        }

        if (type.IsValueType)
        {
            return null;
        }

        var isComparer = space == "System.Collections.Generic" && type.Name is "EqualityComparer" or "Comparer";
        if ((space == "System.Collections" || space.StartsWith("System.Collections.", System.StringComparison.Ordinal) ||
            (space == "System.Text" && type.Name == "StringBuilder")) && !isComparer)
        {
            return GameCodeDescriptors.Collection;
        }

        return space == "System.Threading.Tasks" ? GameCodeDescriptors.StateMachine : null;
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
