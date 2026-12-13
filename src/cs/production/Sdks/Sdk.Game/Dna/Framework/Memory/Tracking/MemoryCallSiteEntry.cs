// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal struct MemoryCallSiteEntry
{
    public int IsReady;
    public int Hash;
    public int Line;
    public int Id;
    public int FileOffset;
    public int FileLength;
}
