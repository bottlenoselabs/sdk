// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;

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

        if (type.IsValueType)
        {
            return null;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;
        if (space == "System.Collections" || space.StartsWith("System.Collections.", System.StringComparison.Ordinal) ||
            (space == "System.Text" && type.Name == "StringBuilder"))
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

    public static bool IsInAttribute(SyntaxNode node)
    {
        for (SyntaxNode? current = node; current != null; current = current.Parent)
        {
            if (current is Microsoft.CodeAnalysis.CSharp.Syntax.AttributeSyntax)
            {
                return true;
            }
        }

        return false;
    }
}
