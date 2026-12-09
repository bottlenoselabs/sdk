// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.Assetyard.Shaders;

public static class Swizzles
{
    extension(Vector3 vector)
    {
        public Vector2 XY => new(vector.X, vector.Y);

        public Vector2 XZ => new(vector.X, vector.Z);

        public Vector2 YZ => new(vector.Y, vector.Z);
    }

    extension(Vector4 vector)
    {
        public Vector2 XY => new(vector.X, vector.Y);

        public Vector2 YZ => new(vector.Y, vector.Z);

        public Vector2 ZW => new(vector.Z, vector.W);

        public Vector3 XYZ => new(vector.X, vector.Y, vector.Z);
    }
}
