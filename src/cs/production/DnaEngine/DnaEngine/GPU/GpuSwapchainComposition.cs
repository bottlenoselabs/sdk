// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

// ReSharper disable InconsistentNaming
[PublicAPI]
public enum GpuSwapchainComposition
{
    SDR = 0,

    SDRLinear = 1,

    HDRExtendedLinear = 2,

    HDR10ST2084 = 3
}
