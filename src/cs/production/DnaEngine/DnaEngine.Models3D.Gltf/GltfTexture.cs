// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     An image of a .glb file, and how to read it.
/// </summary>
/// <param name="Image">The index of the image in <see cref="GltfModel.Images" />.</param>
/// <param name="Sampler">How to read it.</param>
internal sealed record GltfTexture(int Image, GltfSampler Sampler);
