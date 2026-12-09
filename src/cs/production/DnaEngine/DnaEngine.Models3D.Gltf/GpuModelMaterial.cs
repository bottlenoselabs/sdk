// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

[PublicAPI]
public sealed class GpuModelMaterial
{
    internal GpuModelMaterial()
    {
    }

    public string Name { get; internal init; } = string.Empty;

    public Rgba32F BaseColor { get; internal init; } = new(1, 1, 1, 1);

    public GpuModelTexture BaseColorTexture { get; internal set; } = null!;

    public float Metallic { get; internal init; } = 1;

    public float Roughness { get; internal init; } = 1;

    public GpuModelTexture MetallicRoughnessTexture { get; internal set; } = null!;

    public Vector3 Emissive { get; internal init; }

    public GpuModelTexture EmissiveTexture { get; internal set; } = null!;

    public float NormalScale { get; internal init; } = 1;

    public GpuModelTexture NormalTexture { get; internal set; } = null!;

    public float OcclusionStrength { get; internal init; } = 1;

    public GpuModelTexture OcclusionTexture { get; internal set; } = null!;

    public GpuModelAlphaMode AlphaMode { get; internal init; }

    public float AlphaCutoff { get; internal init; } = 0.5f;

    public bool IsDoubleSided { get; internal init; }

    internal GltfMaterialTextures Sources { get; init; } = new(null, null, null, null, null);
}
