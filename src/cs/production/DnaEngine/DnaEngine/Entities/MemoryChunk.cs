// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class MemoryChunk(MemoryPool pool) : IDisposable
{
    public const int Size = 16 * 1024;
    public const int Alignment = 128;

    public byte* Rent(
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        return pool.AllocateUninitialized(callerFile, callerLine);
    }

    public void Return(
        byte* chunk,
        [CallerFilePath] string callerFile = "",
        [CallerLineNumber] int callerLine = 0)
    {
        pool.Free(chunk, callerFile, callerLine);
    }

    public void Dispose()
    {
        pool.Dispose();
    }
}
