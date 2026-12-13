// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework;

internal static unsafe class MemoryThreadFunctions
{
    [ThreadStatic]
    private static int _generation;

    [ThreadStatic]
    private static nint _thread;

    public static ref MemoryThreadState Find()
    {
        ref var memory = ref MemoryRegistryFunctions.GetState();
        var generation = memory.Generation;
        if (_generation == generation && _thread != 0)
        {
            return ref Unsafe.AsRef<MemoryThreadState>((void*)_thread);
        }

        ref var thread = ref Memory.IsInitialized ? ref Memory.GetThread() : ref Unsafe.NullRef<MemoryThreadState>();
        if (Unsafe.IsNullRef(ref thread))
        {
            return ref thread;
        }

        _generation = generation;
        _thread = (nint)Unsafe.AsPointer(ref thread);
        return ref thread;
    }
}
