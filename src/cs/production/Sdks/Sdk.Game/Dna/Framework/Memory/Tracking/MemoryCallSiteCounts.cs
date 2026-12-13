// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal readonly unsafe struct MemoryCallSiteCounts : IDisposable
{
    private readonly int* _counts;

    private MemoryCallSiteCounts(int* counts)
    {
        _counts = counts;
    }

    public static MemoryCallSiteCounts Create()
    {
        return new MemoryCallSiteCounts((int*)NativeMemory.AllocZeroed(MemoryCallSites.MaximumCount, sizeof(int)));
    }

    public void Add(int callSite)
    {
        if ((uint)callSite < MemoryCallSites.MaximumCount)
        {
            _counts[callSite]++;
        }
    }

    public int TakeLargest(out int callSite)
    {
        callSite = 0;
        var largest = 0;
        for (var i = 0; i < MemoryCallSites.MaximumCount; i++)
        {
            if (_counts[i] > largest)
            {
                largest = _counts[i];
                callSite = i;
            }
        }

        _counts[callSite] = 0;
        return largest;
    }

    public void Dispose()
    {
        NativeMemory.Free(_counts);
    }
}
