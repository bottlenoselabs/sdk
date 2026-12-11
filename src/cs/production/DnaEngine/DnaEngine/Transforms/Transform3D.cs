// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct Transform3D(Matrix4x4 Matrix)
{
    public Transform3D()
        : this(Matrix4x4.Identity)
    {
    }
}
