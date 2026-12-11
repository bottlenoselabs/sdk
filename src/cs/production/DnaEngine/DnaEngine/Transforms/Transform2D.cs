// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public record struct Transform2D(Matrix3x2 Matrix)
{
    public Transform2D()
        : this(Matrix3x2.Identity)
    {
    }
}
