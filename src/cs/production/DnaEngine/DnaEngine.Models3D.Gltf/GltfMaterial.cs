// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class GltfMaterial
{
    public string Name { get; init; } = string.Empty;

    public Rgba32F BaseColor { get; init; } = new(1, 1, 1, 1);

    public float Metallic { get; init; } = 1;

    public float Roughness { get; init; } = 1;

    public Vector3 Emissive { get; init; }

    public float NormalScale { get; init; } = 1;

    public float OcclusionStrength { get; init; } = 1;

    public GpuModelAlphaMode AlphaMode { get; init; }

    public float AlphaCutoff { get; init; } = 0.5f;

    public bool IsDoubleSided { get; init; }

    public GltfMaterialTextures Sources { get; init; } = new(null, null, null, null, null);
}
