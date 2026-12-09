// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// ReSharper disable InconsistentNaming

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum GpuShaderFormats
{
    None = 0,

    Private = 1 << 0,

    SPIRV = 1 << 1,

    DXBC = 1 << 2,

    DXIL = 1 << 3,

    MSL = 1 << 4,

    MetalLib = 1 << 5
}
