// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

internal sealed record GpuVertexModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string TypeDeclaration,
    string FullyQualifiedTypeName,
    EquatableArray<GpuVertexFieldModel> Fields,
    EquatableArray<DiagnosticModel> Diagnostics);

internal sealed record GpuVertexFieldModel(
    string Name,
    string FullyQualifiedTypeName,
    string Format);

internal sealed record DiagnosticModel(
    string Id,
    string FilePath,
    TextSpan Span,
    LinePositionSpan LineSpan,
    EquatableArray<string> Arguments)
{
    public static DiagnosticModel Create(
        DiagnosticDescriptor descriptor,
        Location? location,
        params string[] arguments)
    {
        var lineSpan = location?.GetLineSpan() ?? default;
        return new DiagnosticModel(
            descriptor.Id,
            lineSpan.Path ?? string.Empty,
            location?.SourceSpan ?? default,
            lineSpan.Span,
            new EquatableArray<string>([.. arguments]));
    }

    public Diagnostic ToDiagnostic()
    {
        var descriptor = SourceGenerators.Diagnostics.All.First(x => x.Id == Id);
        var location = string.IsNullOrEmpty(FilePath) ? Location.None : Location.Create(FilePath, Span, LineSpan);
        return Diagnostic.Create(descriptor, location, [.. Arguments.Items]);
    }
}
