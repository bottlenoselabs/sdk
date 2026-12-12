// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed class JobListBlock<T>(int itemCount)
    where T : unmanaged
{
    public T[] Items { get; } = new T[itemCount];

    public int Next { get; set; }
}
