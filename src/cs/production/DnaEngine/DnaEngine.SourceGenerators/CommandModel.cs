// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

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

internal sealed record CommandMemberModel(
    CommandTypeModel Type,
    string Name,
    bool IsDeveloper,
    string FilePath,
    TextSpan Span,
    LinePositionSpan LineSpan,
    string Source,
    EquatableArray<DiagnosticModel> Diagnostics);

internal sealed record CommandProviderModel(
    CommandTypeModel Type,
    EquatableArray<CommandSourceModel> Commands,
    EquatableArray<DiagnosticModel> Diagnostics);

internal sealed record CommandSourceModel(
    string Source,
    bool IsDeveloper);
