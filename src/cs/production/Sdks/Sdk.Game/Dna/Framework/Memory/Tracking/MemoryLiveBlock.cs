// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal struct MemoryLiveBlock
{
    public const nint Empty = 0;
    public const nint Removed = -1;

    public nint Address;
    public int AllocatorId;
    public int CallSite;
}
