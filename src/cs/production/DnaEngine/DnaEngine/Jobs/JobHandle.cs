// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct JobHandle
{
    internal JobHandle(int slot, int version)
    {
        Slot = slot;
        Version = version;
    }

    public bool IsValid => Slot != 0;

    internal int Slot { get; }

    internal int Version { get; }
}
