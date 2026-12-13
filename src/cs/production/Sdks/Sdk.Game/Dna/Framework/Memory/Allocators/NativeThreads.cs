// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

internal static unsafe class NativeThreads
{
    [ThreadStatic]
    private static int _memoryId;

    [ThreadStatic]
    private static int _generation;

    [ThreadStatic]
    private static nint _thread;

    public static ref MemoryThreadState Find(int memoryId)
    {
        ref var instance = ref MemoryRegistry.GetInstance(memoryId);
        if (_memoryId == memoryId && _generation == instance.Generation && _thread != 0)
        {
            return ref Unsafe.AsRef<MemoryThreadState>((void*)_thread);
        }

        var generation = instance.Generation;
        var memory = MemoryManager.FromId(memoryId, generation);
        ref var thread = ref memory.IsAlive ? ref memory.GetThread() : ref Unsafe.NullRef<MemoryThreadState>();
        if (Unsafe.IsNullRef(ref thread))
        {
            return ref thread;
        }

        _memoryId = memoryId;
        _generation = generation;
        _thread = (nint)Unsafe.AsPointer(ref thread);
        return ref thread;
    }
}
