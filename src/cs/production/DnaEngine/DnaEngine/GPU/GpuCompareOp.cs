// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum GpuCompareOp
{
    Invalid = 0,

    Never = 1,

    Less = 2,

    Equal = 3,

    LessOrEqual = 4,

    Greater = 5,

    NotEqual = 6,

    GreaterOrEqual = 7,

    Always = 8
}
