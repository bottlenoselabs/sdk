// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Modeling.Blender;

/// <summary>
///     Smooth randomness, for hills, rocks and leaves. The same position always gives the same value.
/// </summary>
public static class Noise
{
    /// <summary>
    ///     Gets gradient noise, also called Perlin noise: about -1 to 1, and 0 at whole numbers, with bumps about 1 apart. Multiply the
    ///     position to change their size.
    /// </summary>
    public static float Get(Vector3 position)
    {
        var cell = new Vector3(MathF.Floor(position.X), MathF.Floor(position.Y), MathF.Floor(position.Z));
        var offset = position - cell;
        // Flat at both ends, so cells join smoothly
        var t = offset * offset * offset * ((offset * ((offset * 6) - new Vector3(15))) + new Vector3(10));
        var result = 0f;
        for (var i = 0; i < 8; i++)
        {
            var corner = new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
            var weight = Vector3.One - t + (corner * ((2 * t) - Vector3.One));
            result += weight.X * weight.Y * weight.Z * Vector3.Dot(GetGradient(cell + corner), offset - corner);
        }

        return result;
    }

    // One of the 12 directions from the middle of a cube to the middles of its edges
    private static Vector3 GetGradient(Vector3 corner)
    {
        unchecked
        {
            var hash = ((uint)(int)corner.X * 0x8DA6B343) ^ ((uint)(int)corner.Y * 0xD8163841) ^ ((uint)(int)corner.Z * 0xCB1AB31F);
            hash = (hash ^ (hash >> 15)) * 0x2C1B3C6D;
            hash = (hash ^ (hash >> 12)) * 0x297A2D39;
            hash ^= hash >> 15;
            var first = (hash & 1) == 0 ? 1 : -1;
            var second = (hash & 2) == 0 ? 1 : -1;
            return ((hash >> 2) % 3) switch
            {
                0 => new Vector3(first, second, 0),
                1 => new Vector3(first, 0, second),
                _ => new Vector3(0, first, second)
            };
        }
    }
}
