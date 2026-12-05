// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Marks a <c>partial</c> struct as a vertex type. At compile time, the SDL package's source generator makes it implement
///     <see cref="IGpuVertex" />, with one vertex element per instance field, in declaration order: so
///     <see cref="GpuGraphicsPipelineOptions.SetVertexAttributes{TVertex}" /> needs no reflection, and works with NativeAOT.
/// </summary>
/// <remarks>
///     <para>
///         Supported field types: <see cref="float" />, <see cref="int" />, <see cref="uint" />, <see cref="Vector2" />,
///         <see cref="Vector3" />, <see cref="Vector4" />, <see cref="Rgba8U" /> (normalized: 0 to 255 become 0 to 1 in the
///         shader), and <see cref="Rgba32F" />. Other field types, auto-properties and non-partial structs are compile errors.
///     </para>
/// </remarks>
/// <example>
///     <code>
///     [GpuVertex]
///     internal partial struct Vertex
///     {
///         public Vector3 Position;
///         public Rgba8U Color;
///     }
///     </code>
/// </example>
[PublicAPI]
[AttributeUsage(AttributeTargets.Struct, Inherited = false)]
public sealed class GpuVertexAttribute : Attribute;
