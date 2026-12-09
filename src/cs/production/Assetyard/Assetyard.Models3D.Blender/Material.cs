// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Models3D.Blender;

public sealed class Material(string name, Vector3 color)
{
    private AlphaMode? _alphaMode;

    public string Name { get; } = name;

    public Vector3 Color { get; set; } = color;

    public string? Texture { get; set; }

    public float Opacity { get; set; } = 1;

    public AlphaMode AlphaMode
    {
        get => _alphaMode ?? (Opacity < 1 ? AlphaMode.Blend : AlphaMode.Opaque);
        set => _alphaMode = value;
    }

    public float AlphaCutoff { get; set; } = 0.5f;

    public string? NormalTexture { get; set; }

    public float NormalStrength { get; set; } = 1;

    public bool IsTextureSharp { get; set; }

    public float Roughness { get; set; } = 0.8f;

    public string? RoughnessTexture { get; set; }

    public float Metallic { get; set; }

    public string? MetallicTexture { get; set; }

    public string? OcclusionTexture { get; set; }

    public Vector3 Emissive { get; set; }

    public string? EmissiveTexture { get; set; }
}
