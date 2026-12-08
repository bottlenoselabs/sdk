// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     What <see cref="CommandGenerator" /> needs from a class with commands: no symbols or syntax, so it compares by value and the
///     generator only runs again when it changes. Each of the class's commands has one, which are all the same.
/// </summary>
/// <param name="HintName">The generated file's name.</param>
/// <param name="Namespace">The namespace, or <c>null</c> for the global one.</param>
/// <param name="ContainingTypeDeclarations">The declarations of the types it's in, from the outermost.</param>
/// <param name="TypeDeclaration">Its own declaration, such as <c>partial class Game</c>.</param>
/// <param name="FullyQualifiedTypeName">Its name, with <c>global::</c> and its namespace.</param>
/// <param name="Name">Its name alone, for diagnostics.</param>
/// <param name="IsSealed">Whether it's sealed, so that no class can add to its commands.</param>
/// <param name="HasBaseCommands">Whether a class it derives from has commands, which it adds to.</param>
/// <param name="Diagnostics">Why the generator can't add to it, such as that it isn't partial.</param>
internal sealed record CommandTypeModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string TypeDeclaration,
    string FullyQualifiedTypeName,
    string Name,
    bool IsSealed,
    bool HasBaseCommands,
    EquatableArray<DiagnosticModel> Diagnostics);

/// <summary>
///     A method or a property with <c>[DeveloperCommand]</c> or <c>[GameCommand]</c>.
/// </summary>
/// <param name="Type">Its class.</param>
/// <param name="Name">The command's name, or an empty string if it has none that works.</param>
/// <param name="IsDeveloper">Whether it's a developer command.</param>
/// <param name="FilePath">The file it's declared in, which with <paramref name="Span" /> orders the commands as they're declared.</param>
/// <param name="Span">Where it's declared.</param>
/// <param name="LineSpan">Where it's declared, in lines.</param>
/// <param name="Source">The code that adds the command, or an empty string if it can't be one.</param>
/// <param name="Diagnostics">Why it can't be one.</param>
internal sealed record CommandMemberModel(
    CommandTypeModel Type,
    string Name,
    bool IsDeveloper,
    string FilePath,
    TextSpan Span,
    LinePositionSpan LineSpan,
    string Source,
    EquatableArray<DiagnosticModel> Diagnostics);

/// <summary>
///     The commands of a class, in the order they're declared: one generated file.
/// </summary>
/// <param name="Type">The class.</param>
/// <param name="Commands">The commands that work.</param>
/// <param name="Diagnostics">The errors of the class and of its commands.</param>
internal sealed record CommandProviderModel(
    CommandTypeModel Type,
    EquatableArray<CommandSourceModel> Commands,
    EquatableArray<DiagnosticModel> Diagnostics);

/// <summary>
///     The code that adds a command.
/// </summary>
/// <param name="Source">The code, without indentation.</param>
/// <param name="IsDeveloper">Whether it's a developer command, which only builds with them add.</param>
internal sealed record CommandSourceModel(
    string Source,
    bool IsDeveloper);
