// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

internal sealed class JobResults<TResult>
{
    private const int ChunkShift = 6;
    private const int ChunkLength = 1 << ChunkShift;

    private TResult[][] _chunks = [];
    private int[] _versions = [];
    private int[] _free = new int[ChunkLength];
    private int _freeCount;
    private int _count;

    public int Add(out int version)
    {
        int index;
        if (_freeCount > 0)
        {
            index = _free[--_freeCount];
        }
        else
        {
            index = _count++;
            if (index == _versions.Length)
            {
                AddChunk();
            }
        }

        version = _versions[index];
        return index;
    }

    public void Set(int index, TResult result)
    {
        Volatile.Read(ref _chunks)[index >> ChunkShift][index & (ChunkLength - 1)] = result;
    }

    public bool TryTake(
        int index,
        int version,
        [MaybeNullWhen(false)] out TResult result)
    {
        if (index < 0 || index >= _count || _versions[index] != version)
        {
            result = default;
            return false;
        }

        ref var stored = ref _chunks[index >> ChunkShift][index & (ChunkLength - 1)];
        result = stored;
        stored = default!;
        _versions[index] = version == int.MaxValue ? 1 : version + 1;
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _free.Length * 2);
        }

        _free[_freeCount++] = index;
        return true;
    }

    private void AddChunk()
    {
        var chunks = new TResult[_chunks.Length + 1][];
        _chunks.AsSpan().CopyTo(chunks);
        chunks[^1] = new TResult[ChunkLength];
        var firstNewVersion = _versions.Length;
        Array.Resize(ref _versions, chunks.Length * ChunkLength);
        _versions.AsSpan(firstNewVersion).Fill(1);
        Volatile.Write(ref _chunks, chunks);
    }
}
