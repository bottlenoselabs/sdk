// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum BlendMode
{
    None = 0,

    Alpha = 1 << 0,

    Add = 1 << 1,

    Modulate = 1 << 2,

    Multiply = 1 << 3
}
