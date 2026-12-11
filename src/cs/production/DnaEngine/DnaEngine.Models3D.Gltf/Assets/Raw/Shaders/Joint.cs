// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.Assetyard.Shaders;
using static bottlenoselabs.Assetyard.Shaders.Shader;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal record struct Joint(
    Vector4 X,
    Vector4 Y,
    Vector4 Z)
{
    public readonly Vector3 TransformPosition(Vector3 position)
    {
        var positionToMove = new Vector4(position, 1);
        var x = Dot(X, positionToMove);
        var y = Dot(Y, positionToMove);
        var z = Dot(Z, positionToMove);
        return new Vector3(x, y, z);
    }

    public readonly Vector3 TransformNormal(Vector3 normal)
    {
        var cofactorsX = Cross(Y.XYZ, Z.XYZ);
        var cofactorsY = Cross(Z.XYZ, X.XYZ);
        var cofactorsZ = Cross(X.XYZ, Y.XYZ);
        var x = Dot(cofactorsX, normal);
        var y = Dot(cofactorsY, normal);
        var z = Dot(cofactorsZ, normal);
        return new Vector3(x, y, z);
    }
}
