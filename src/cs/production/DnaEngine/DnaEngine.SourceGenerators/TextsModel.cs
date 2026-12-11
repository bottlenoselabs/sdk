// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record TextsSourceFile(string Path, string Text);

internal sealed record TextsModel(
    string? Namespace,
    EquatableArray<TextModel> Texts,
    EquatableArray<DiagnosticModel> Diagnostics);

internal sealed record TextModel(
    string Id,
    EquatableArray<string> Members,
    EquatableArray<TextValueModel> Values);

internal sealed record TextValueModel(string Name, bool IsNumber);
