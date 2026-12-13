// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal unsafe struct MemoryIdStack
{
    public int* Ids;
    public int Count;
    public int Next;
    public int Maximum;

    public int Take()
    {
        if (Count > 0)
        {
            return Ids[--Count];
        }

        return Next < Maximum ? Next++ : 0;
    }

    public void Give(int id)
    {
        Ids[Count++] = id;
    }
}
