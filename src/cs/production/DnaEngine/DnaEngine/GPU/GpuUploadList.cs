// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class GpuUploadList
{
    public List<GpuUpload> Items { get; } = [];

    public int Version { get; set; } = 1;
}
