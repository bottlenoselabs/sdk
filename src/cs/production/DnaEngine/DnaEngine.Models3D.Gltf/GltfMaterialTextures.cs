// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     The textures of a material in the .glb file; <c>null</c> for those it doesn't have.
/// </summary>
internal sealed record GltfMaterialTextures(
    GltfTexture? BaseColor,
    GltfTexture? MetallicRoughness,
    GltfTexture? Emissive,
    GltfTexture? Normal,
    GltfTexture? Occlusion);
