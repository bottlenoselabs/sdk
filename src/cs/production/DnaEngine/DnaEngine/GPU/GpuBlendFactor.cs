// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public enum GpuBlendFactor
{
    Invalid = 0,

    Zero = 1,

    One = 2,

    SourceColor = 3,

    OneMinusSourceColor = 4,

    DestinationColor = 5,

    OneMinusDestinationColor = 6,

    SourceAlpha = 7,

    OneMinusSourceAlpha = 8,

    DestinationAlpha = 9,

    OneMinusDestinationAlpha = 10,

    ConstantColor = 11,

    OneMinusConstantColor = 12,

    SourceAlphaSaturate = 13
}
