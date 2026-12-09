// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Models3D.Gltf;

namespace Diorama;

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
            size += (long)Math.Max(texture.Width >> level, 1) * Math.Max(texture.Height >> level, 1) * 4;
        }

        return size;
    }
}
