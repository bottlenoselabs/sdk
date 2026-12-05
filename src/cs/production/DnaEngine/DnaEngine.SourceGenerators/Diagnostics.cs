// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.SourceGenerators;

/// <summary>
///     The diagnostics of DNA Engine's source generators.
/// </summary>
internal static class Diagnostics
{
    private const string Category = "bottlenoselabs.DnaEngine";

    public static readonly DiagnosticDescriptor VertexTypeNotPartial = new(
        "BLDNA0001",
        "Vertex type must be partial",
        "'{0}' must be partial: [GpuVertex] adds its vertex layout to it at compile time",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor UnsupportedFieldType = new(
        "BLDNA0002",
        "Unsupported vertex field type",
        "Vertex field '{0}' has type '{1}', which has no vertex format: use float, int, uint, Vector2, Vector3, Vector4, Rgba8U or Rgba32F",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor AutoProperty = new(
        "BLDNA0003",
        "Vertex data in an auto-property",
        "Vertex type '{0}' keeps '{1}' in an auto-property: use a field instead",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoFields = new(
        "BLDNA0004",
        "Vertex type has no fields",
        "Vertex type '{0}' has no instance fields: add one per vertex element, such as a position",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor GenericVertexType = new(
        "BLDNA0005",
        "Generic vertex type",
        "Vertex type '{0}' is generic, which [GpuVertex] doesn't support",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly ImmutableArray<DiagnosticDescriptor> All =
        [VertexTypeNotPartial, UnsupportedFieldType, AutoProperty, NoFields, GenericVertexType];
}
