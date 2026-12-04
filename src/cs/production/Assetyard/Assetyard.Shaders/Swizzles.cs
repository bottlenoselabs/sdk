// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

/// <summary>
///     Some of a vector's values, as another vector: <c>color.XYZ</c>.
/// </summary>
public static class Swizzles
{
    /// <param name="vector">The vector.</param>
    extension(Vector3 vector)
    {
        /// <summary>Gets X and Y.</summary>
        public Vector2 XY => new(vector.X, vector.Y);

        /// <summary>Gets X and Z.</summary>
        public Vector2 XZ => new(vector.X, vector.Z);

        /// <summary>Gets Y and Z.</summary>
        public Vector2 YZ => new(vector.Y, vector.Z);
    }

    /// <param name="vector">The vector.</param>
    extension(Vector4 vector)
    {
        /// <summary>Gets X and Y.</summary>
        public Vector2 XY => new(vector.X, vector.Y);

        /// <summary>Gets Y and Z.</summary>
        public Vector2 YZ => new(vector.Y, vector.Z);

        /// <summary>Gets Z and W.</summary>
        public Vector2 ZW => new(vector.Z, vector.W);

        /// <summary>Gets X, Y and Z.</summary>
        public Vector3 XYZ => new(vector.X, vector.Y, vector.Z);
    }
}
