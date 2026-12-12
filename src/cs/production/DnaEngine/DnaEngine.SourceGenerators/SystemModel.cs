// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record SystemModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string TypeDeclaration,
    EquatableArray<SystemParameterModel> Parameters,
    EquatableArray<SystemFilterModel> Filters,
    EquatableArray<JobDataFieldModel> Fields,
    EquatableArray<DiagnosticModel> Diagnostics);

internal enum SystemParameterKind
{
    Entity,

    Changes,

    Column,

    Singleton,

    Sparse
}

internal sealed record SystemParameterModel(
    SystemParameterKind Kind,
    string TypeName,
    bool IsWrite,
    bool IsByReference);

internal enum SystemFilterKind
{
    With,
    Without,
    Changed
}

internal sealed record SystemFilterModel(
    string TypeName,
    SystemFilterKind Kind,
    bool IsSparse);
