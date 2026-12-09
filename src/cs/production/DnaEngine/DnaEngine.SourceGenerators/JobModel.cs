// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record JobModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string TypeDeclaration,
    EquatableArray<string> Interfaces,
    EquatableArray<JobDataFieldModel> Fields,
    EquatableArray<DiagnosticModel> Diagnostics);

internal sealed record JobDataFieldModel(
    string Name,
    bool IsWrite);
