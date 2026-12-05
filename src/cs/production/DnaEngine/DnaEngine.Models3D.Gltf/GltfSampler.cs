// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     How to read a texture. Files can leave everything out: then it's smooth and repeats.
/// </summary>
internal readonly record struct GltfSampler(
    GpuSamplerFilterMode Magnification,
    GpuSamplerFilterMode Minification,
    GpuSamplerMipmapMode Mipmap,
    bool HasMipmaps,
    GpuSamplerAddressMode AddressU,
    GpuSamplerAddressMode AddressV);
