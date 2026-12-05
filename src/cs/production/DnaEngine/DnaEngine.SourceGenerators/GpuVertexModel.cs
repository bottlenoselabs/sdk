// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     What <see cref="GpuVertexGenerator" /> needs from one <c>[GpuVertex]</c> struct: no symbols or syntax, so it compares by
///     value and the generator only runs again when it changes.
/// </summary>
internal sealed record GpuVertexModel(
    string HintName,
    string? Namespace,
    EquatableArray<string> ContainingTypeDeclarations,
    string TypeDeclaration,
    string FullyQualifiedTypeName,
    EquatableArray<GpuVertexFieldModel> Fields,
    EquatableArray<DiagnosticModel> Diagnostics);

/// <summary>
///     One field of a vertex type: one vertex element.
/// </summary>
internal sealed record GpuVertexFieldModel(
    string Name,
    string FullyQualifiedTypeName,
    string Format);

/// <summary>
///     A diagnostic, with its location as values instead of a <see cref="Location" />, which holds on to a syntax tree.
/// </summary>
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
