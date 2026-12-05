// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     A texture of a <see cref="GpuModelMaterial" />, and how to read it. Bind it with
///     <see cref="GpuModelExtensions.BindModelTexture" />. The model disposes it.
/// </summary>
/// <param name="Texture">The texture.</param>
/// <param name="Sampler">How to read it: whether it repeats, and whether it's smooth or has sharp pixels.</param>
[PublicAPI]
public sealed record GpuModelTexture(GpuTexture Texture, GpuSampler Sampler);
