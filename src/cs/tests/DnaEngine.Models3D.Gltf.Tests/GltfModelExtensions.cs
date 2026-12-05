// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

/// <summary>
///     A model's vertices and indices each in one array, as they are on the GPU.
/// </summary>
internal static class GltfModelExtensions
{
    // The tests get them for each vertex
    private static readonly ConditionalWeakTable<GltfModel, GpuModelVertex[]> VerticesByModel = [];
    private static readonly ConditionalWeakTable<GltfModel, uint[]> IndicesByModel = [];

    extension(GltfModel model)
    {
        public GpuModelVertex[] Vertices => VerticesByModel.GetValue(model, key => [.. key.VertexArrays.SelectMany(array => array)]);

        public uint[] Indices => IndicesByModel.GetValue(model, key => [.. key.IndexArrays.SelectMany(array => array)]);
    }
}
