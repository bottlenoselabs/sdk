// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[Flags]
public enum GpuDataBufferUsages
{
    None = 0,

    Vertex = 1 << 0,

    Index = 1 << 1,

    GraphicsStorageRead = 1 << 2,

    ComputeStorageRead = 1 << 3,

    ComputeStorageWrite = 1 << 4,

    Indirect = 1 << 5
}
