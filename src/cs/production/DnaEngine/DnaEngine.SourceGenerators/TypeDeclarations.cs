// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     What the generators need to add to a type that's declared in the game's code: how to declare it again, as a <c>partial</c> type,
///     and a name for the file.
/// </summary>
internal static class TypeDeclarations
{
    /// <summary>
    ///     Gets the keyword that declares a type, such as <c>record struct</c>.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The keyword.</returns>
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

    /// <summary>
    ///     Puts <c>@</c> before a name that's a keyword, such as <c>event</c>, so that it's a name in C#.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The name, as it's written in C#.</returns>
    public static string EscapeIdentifier(string name)
    {
        return SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(name)) ? "@" + name : name;
    }

    /// <summary>
    ///     Gets a declaration of a type that isn't <c>partial</c>, which a generator can't add to.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>The declaration, or <c>null</c> if each of the type's declarations is partial.</returns>
    public static TypeDeclarationSyntax? FindNotPartial(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        return type.DeclaringSyntaxReferences
            .Select(x => x.GetSyntax(cancellationToken))
            .OfType<TypeDeclarationSyntax>()
            .FirstOrDefault(x => !x.Modifiers.Any(SyntaxKind.PartialKeyword));
    }

    /// <summary>
    ///     Gets the declarations of the types that a type is in, from the outermost, such as <c>partial class Mesh&lt;T&gt;</c>.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The declarations.</returns>
    public static EquatableArray<string> ContainingTypeDeclarations(INamedTypeSymbol type)
    {
        var declarations = new List<string>();
        for (var containingType = type.ContainingType; containingType != null; containingType = containingType.ContainingType)
        {
            declarations.Insert(0, $"partial {Keyword(containingType)} {containingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}");
        }

        return new EquatableArray<string>([.. declarations]);
    }

    /// <summary>
    ///     Gets the name of the file that a generator adds for a type, which is unique for the type.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="suffix">What the file is for, such as <c>GpuVertex</c>.</param>
    /// <returns>The file's name.</returns>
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
