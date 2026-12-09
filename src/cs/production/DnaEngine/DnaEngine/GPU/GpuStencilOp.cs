// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum GpuStencilOp
{
    Invalid = 0,

    Keep = 1,

    Zero = 2,

    Replace = 3,

    IncrementAndClamp = 4,

    DecrementAndClamp = 5,

    Invert = 6,

    IncrementAndWrap = 7,

    DecrementAndWrap = 8
}
