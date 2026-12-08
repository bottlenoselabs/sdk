// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace Diorama;

/// <summary>
///     How much there is to a model.
/// </summary>
/// <param name="LoadTime">How long it took to load, or <c>null</c> if hot reload did it.</param>
/// <param name="FileSize">The size of its file in bytes.</param>
/// <param name="TriangleCount">The number of triangles of its parts, without their levels of detail.</param>
/// <param name="VertexCount">The number of vertices.</param>
/// <param name="MeshSize">The size of its vertices and indices on the GPU, in bytes.</param>
/// <param name="TextureCount">The number of textures.</param>
/// <param name="TextureSize">The size of its textures on the GPU with their mipmaps, in bytes.</param>
internal sealed record ModelInfo(
    TimeSpan? LoadTime,
    long FileSize,
    int TriangleCount,
    int VertexCount,
    long MeshSize,
    int TextureCount,
    long TextureSize)
{
    public static ModelInfo Create(
        GpuModel model,
        string filePath,
        TimeSpan? loadTime)
    {
        // Materials can share textures. Those without one have one of 1 by 1
        var textures = model.Parts
            .Select(part => part.Material)
            .SelectMany(material => (GpuModelTexture[])
            [
                material.BaseColorTexture, material.EmissiveTexture, material.NormalTexture, material.MetallicRoughnessTexture, material.OcclusionTexture
            ])
            .Select(texture => texture.Texture)
            .Where(texture => texture.Width > 1 || texture.Height > 1)
            .Distinct()
            .ToArray();
        return new ModelInfo(
            loadTime,
            new FileInfo(filePath).Length,
            model.Parts.Sum(part => part.IndexCount) / 3,
            model.VertexCount,
            ((long)model.VertexCount * Unsafe.SizeOf<GpuModelVertex>()) + ((long)model.IndexCount * sizeof(uint)),
            textures.Length,
            textures.Sum(GetSize));
    }

    private static long GetSize(GpuTexture texture)
    {
        var size = 0L;
        for (var level = 0; level < texture.MipMapLevelsCount; level++)
        {
            // Models' textures have 4 bytes for each pixel
            size += (long)Math.Max(texture.Width >> level, 1) * Math.Max(texture.Height >> level, 1) * 4;
        }

        return size;
    }
}
