// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static unsafe class MemoryThreads
{
    [ThreadStatic]
    private static int _memoryId;

    [ThreadStatic]
    private static int _generation;

    [ThreadStatic]
    private static nint _thread;

    public static MemoryThreadState* Find(int memoryId)
    {
        var instance = MemoryRegistry.GetInstance(memoryId);
        if (_memoryId == memoryId && _generation == instance->Generation && _thread != 0)
        {
            return (MemoryThreadState*)_thread;
        }

        var memory = MemoryRegistry.FindMemory(memoryId);
        var thread = memory == null ? null : memory.GetThread();
        if (thread == null)
        {
            return null;
        }

        _memoryId = memoryId;
        _generation = instance->Generation;
        _thread = (nint)thread;
        return thread;
    }
}
