// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class MemoryChunk(NativePool pool) : IDisposable
{
    public const int Size = 16 * 1024;
    public const int Alignment = 128;

    public byte* Rent(
        MemoryCallSite callSite = default)
    {
        return pool.AllocateUninitialized(callSite);
    }

    public void Return(
        byte* chunk,
        MemoryCallSite callSite = default)
    {
        pool.Free(chunk, callSite);
    }

    public void Dispose()
    {
        pool.Dispose();
    }
}
