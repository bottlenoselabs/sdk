// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal static class TypeDeclarations
{
    public static string Keyword(INamedTypeSymbol type)
    {
        return (type.TypeKind, type.IsRecord) switch
        {
            (TypeKind.Struct, true) => "record struct",
            (TypeKind.Struct, false) => "struct",
            (TypeKind.Interface, _) => "interface",
            (_, true) => "record",
            _ => "class"
        };
    }

    public static string EscapeIdentifier(string name)
    {
        return SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(name)) ? "@" + name : name;
    }

    public static TypeDeclarationSyntax? FindNotPartial(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        return type.DeclaringSyntaxReferences
            .Select(x => x.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(x => !x.Modifiers.Any(SyntaxKind.PartialKeyword));
    }

    public static EquatableArray<string> ContainingTypeDeclarations(INamedTypeSymbol type)
    {
        var declarations = new List<string>();
        for (var containingType = type.ContainingType; containingType != null; containingType = containingType.ContainingType)
        {
            declarations.Insert(0, $"partial {Keyword(containingType)} {containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}");
        }

        return new EquatableArray<string>([.. declarations]);
    }

    public static string HintName(INamedTypeSymbol type, string suffix)
    {
        var hintName = new StringBuilder(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat).Replace("global::", string.Empty));
        foreach (var character in new[] { '<', '>', ',', ' ' })
        {
            hintName.Replace(character, '_');
        }

        return hintName.Append('.').Append(suffix).Append(".g.cs").ToString();
    }
}
