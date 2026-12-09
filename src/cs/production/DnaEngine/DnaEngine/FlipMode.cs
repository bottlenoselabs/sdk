// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum FlipMode
{
    None = 0,

    Horizontal = 1,

    Vertical = 2,

    HorizontalAndVertical = Horizontal | Vertical
}
