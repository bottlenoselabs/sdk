// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed record GltfChannel(
    int Node,
    GltfProperty Property,
    GltfInterpolation Interpolation,
    float[] Times,
    Vector4[] Values,
    int MorphTarget = 0)
{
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
