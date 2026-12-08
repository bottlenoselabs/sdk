// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     An image file inside a .glb file: PNG or JPEG, or a texture that Assetyard compressed.
/// </summary>
/// <param name="Name">The image's name, or its number when it has none.</param>
/// <param name="File">The image file.</param>
/// <param name="IsCookedTexture">Whether it's a <c>.texture</c> file that Assetyard cooked, which the GPU reads as it is.</param>
internal sealed record GltfImage(
    string Name,
    ReadOnlyMemory<byte> File,
    bool IsCookedTexture = false);
