// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     Where a node is, relative to its parent.
/// </summary>
internal record struct GltfTransform(
    Vector3 Translation,
    Quaternion Rotation,
    Vector3 Scale)
{
    public static GltfTransform Lerp(
        in GltfTransform from,
        in GltfTransform to,
        float amount)
    {
        return new GltfTransform(
            Vector3.Lerp(from.Translation, to.Translation, amount),
            Quaternion.Slerp(from.Rotation, to.Rotation, amount),
            Vector3.Lerp(from.Scale, to.Scale, amount));
    }

    public readonly Matrix4x4 ToMatrix()
    {
        return Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromQuaternion(Rotation) * Matrix4x4.CreateTranslation(Translation);
    }
}
