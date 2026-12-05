// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

/// <summary>
///     What an animation does to one property of one node.
/// </summary>
/// <param name="Node">The node's index.</param>
/// <param name="Property">What changes.</param>
/// <param name="Interpolation">How it changes between keyframes.</param>
/// <param name="Times">The times of the keyframes in seconds, in order. At least one.</param>
/// <param name="Values">A value for each time; with cubic splines, three: the tangent before it, the value, and the tangent after it.</param>
/// <param name="MorphTarget">With <see cref="GltfProperty.MorphWeight" />, the index of the morph target. The weight is the values' X.</param>
internal sealed record GltfChannel(
    int Node,
    GltfProperty Property,
    GltfInterpolation Interpolation,
    float[] Times,
    Vector4[] Values,
    int MorphTarget = 0)
{
    /// <summary>
    ///     Gets the value at a time. Before the first keyframe it's the first one's, and after the last, the last one's.
    /// </summary>
    public Vector4 Sample(float time)
    {
        var last = Times.Length - 1;
        if (!(time > Times[0]))
        {
            return GetValue(0);
        }

        if (time >= Times[last])
        {
            return GetValue(last);
        }

        // The keyframe before the time, or at it
        var i = Array.BinarySearch(Times, time);
        i = i < 0 ? ~i - 1 : i;
        var length = Times[i + 1] - Times[i];
        var amount = length > 0 ? (time - Times[i]) / length : 0;
        switch (Interpolation)
        {
            case GltfInterpolation.Step:
                return GetValue(i);
            case GltfInterpolation.CubicSpline:
                var (squared, cubed) = (amount * amount, amount * amount * amount);
                var value = (GetValue(i) * ((2 * cubed) - (3 * squared) + 1)) +
                            (Values[(i * 3) + 2] * length * (cubed - (2 * squared) + amount)) +
                            (GetValue(i + 1) * ((3 * squared) - (2 * cubed))) +
                            (Values[(i + 1) * 3] * length * (cubed - squared));
                return Property == GltfProperty.Rotation ? Vector4.Normalize(value) : value;
            default:
                return Property == GltfProperty.Rotation
                    ? Quaternion.Slerp(GetValue(i).AsQuaternion(), GetValue(i + 1).AsQuaternion(), amount).AsVector4()
                    : Vector4.Lerp(GetValue(i), GetValue(i + 1), amount);
        }
    }

    private Vector4 GetValue(int i)
    {
        return Values[Interpolation == GltfInterpolation.CubicSpline ? (i * 3) + 1 : i];
    }
}
