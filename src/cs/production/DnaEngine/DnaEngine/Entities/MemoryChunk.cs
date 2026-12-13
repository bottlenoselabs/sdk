// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class MemoryChunk(MemoryAllocator allocator) : IDisposable
{
    public const int Size = 16 * 1024;
    public const int Alignment = 128;
    public const int CountPerPool = 64;

    private MemoryPool[] _pools = new MemoryPool[4];
    private int _poolCount;
    private int _openPool;

    public byte* Rent(
        MemoryCallSite callSite = default)
    {
        if (_openPool < _poolCount && !_pools[_openPool].IsFull)
        {
            return _pools[_openPool].AllocateUninitialized(callSite);
        }

        for (var i = 0; i < _poolCount; i++)
        {
            if (!_pools[i].IsFull)
            {
                _openPool = i;
                return _pools[i].AllocateUninitialized(callSite);
            }
        }

        var pool = Memory.CreatePool(allocator, "Entity chunks"u8, Size, CountPerPool, Alignment);
        if (!pool.IsAlive)
        {
            return null;
        }

        if (_poolCount == _pools.Length)
        {
            Array.Resize(ref _pools, _poolCount * 2);
        }

        _openPool = _poolCount;
        _pools[_poolCount++] = pool;
        return pool.AllocateUninitialized(callSite);
    }

    public void Return(
        byte* chunk,
        MemoryCallSite callSite = default)
    {
        for (var i = 0; i < _poolCount; i++)
        {
            if (_pools[i].Contains(chunk))
            {
                _pools[i].Free(chunk, callSite);
                _openPool = i;
                return;
            }
        }

        Checks.Fail("A chunk was given back that the world's chunk pools didn't lend."u8);
    }

    public void Dispose()
    {
        for (var i = 0; i < _poolCount; i++)
        {
            _pools[i].Dispose();
        }

        _poolCount = 0;
    }
}
