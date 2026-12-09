// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum MouseButtonState
{
    None = 0,

    Left = 1 << 0,

    Middle = 1 << 1,

    Right = 1 << 2,

    X1 = 1 << 3,

    X2 = 1 << 4,
}
