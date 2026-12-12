// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal readonly record struct GltfBounds(Vector3 Min, Vector3 Max)
{
    public static GltfBounds Empty => new(new Vector3(float.PositiveInfinity), new Vector3(float.NegativeInfinity));

    public bool IsEmpty => Min.X > Max.X || Min.Y > Max.Y || Min.Z > Max.Z;

    public GltfBounds With(Vector3 position)
    {
        return new GltfBounds(Vector3.Min(Min, position), Vector3.Max(Max, position));
    }

    public GltfBounds With(GltfBounds other)
    {
        return new GltfBounds(Vector3.Min(Min, other.Min), Vector3.Max(Max, other.Max));
    }

    public GltfBounds GrownBy(GltfBounds offsets)
    {
        return new GltfBounds(Min + offsets.Min, Max + offsets.Max);
    }

    public GltfBounds ScaledBy(float scale)
    {
        return scale >= 0 ? new GltfBounds(Min * scale, Max * scale) : new GltfBounds(Max * scale, Min * scale);
    }

    public GltfBounds GrownByRoundedWeights()
    {
        const float largestError = 2f / ushort.MaxValue;
        return IsEmpty ? this : new GltfBounds(Min - (Vector3.Abs(Min) * largestError), Max + (Vector3.Abs(Max) * largestError));
    }

    public GltfBounds MovedBy(in Matrix4x4 matrix)
    {
        var center = (Min + Max) / 2;
        var halfSize = (Max - Min) / 2;
        var movedCenter = Vector3.Transform(center, matrix);
        var movedHalfSize = new Vector3(
            (MathF.Abs(matrix.M11) * halfSize.X) + (MathF.Abs(matrix.M21) * halfSize.Y) + (MathF.Abs(matrix.M31) * halfSize.Z),
            (MathF.Abs(matrix.M12) * halfSize.X) + (MathF.Abs(matrix.M22) * halfSize.Y) + (MathF.Abs(matrix.M32) * halfSize.Z),
            (MathF.Abs(matrix.M13) * halfSize.X) + (MathF.Abs(matrix.M23) * halfSize.Y) + (MathF.Abs(matrix.M33) * halfSize.Z));
        return new GltfBounds(movedCenter - movedHalfSize, movedCenter + movedHalfSize);
    }
}
