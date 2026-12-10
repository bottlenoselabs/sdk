// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class ChunkMemory
{
    public const int ChunkSize = 16 * 1024;

    private const int Alignment = 128;
    private const int ChunksPerBlock = 16;

    private readonly List<byte[]> _blocks = [];
    private nint[] _free = new nint[ChunksPerBlock];
    private int _freeCount;

    public int BlockCount => _blocks.Count;

    public byte* Rent()
    {
        if (_freeCount == 0)
        {
            AddBlock();
        }

        return (byte*)_free[--_freeCount];
    }

    public void Return(byte* chunk)
    {
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _free.Length * 2);
        }

        _free[_freeCount++] = (nint)chunk;
    }

    private void AddBlock()
    {
        var block = GC.AllocateArray<byte>((ChunkSize * ChunksPerBlock) + Alignment, pinned: true);
        _blocks.Add(block);
        var address = (nint)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(block));
        var first = (address + Alignment - 1) & ~(nint)(Alignment - 1);
        if (_free.Length < _freeCount + ChunksPerBlock)
        {
            Array.Resize(ref _free, Math.Max(_free.Length * 2, _freeCount + ChunksPerBlock));
        }

        for (var i = ChunksPerBlock - 1; i >= 0; i--)
        {
            _free[_freeCount++] = first + ((nint)i * ChunkSize);
        }
    }
}
