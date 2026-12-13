// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Allocators;

[PublicAPI]
[AllowCopy]
public readonly unsafe struct MemoryBlock : IEquatable<MemoryBlock>
{
    private readonly byte* _address;
    private readonly int _length;
    private readonly int _allocatorId;
    private readonly long _expiresAtFrame;

    internal MemoryBlock(
        byte* address,
        int length,
        int allocatorId,
        long expiresAtFrame)
    {
        _address = address;
        _length = length;
        _allocatorId = allocatorId;
        _expiresAtFrame = expiresAtFrame;
    }

    public int Length => _length;

    public bool IsEmpty => _address == null;

    public Span<byte> Bytes => AsSpan<byte>();

    internal byte* Address => _address;

    internal int AllocatorId => _allocatorId;

    internal long ExpiresAtFrame => _expiresAtFrame;

    public static bool operator ==(MemoryBlock left, MemoryBlock right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(MemoryBlock left, MemoryBlock right)
    {
        return !left.Equals(right);
    }

    public Span<T> AsSpan<T>()
        where T : unmanaged
    {
        if (Checks.IsEnabled && _expiresAtFrame != 0)
        {
            CheckFrame();
        }

        return new Span<T>(_address, _length / sizeof(T));
    }

    public bool Equals(MemoryBlock other)
    {
        return _address == other._address && _length == other._length;
    }

    public override bool Equals(object? obj)
    {
        return obj is MemoryBlock other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine((nint)_address, _length);
    }

    private void CheckFrame()
    {
        ref var allocator = ref MemoryRegistry.GetAllocator(_allocatorId);
        var frame = Volatile.Read(ref MemoryRegistry.GetInstance(allocator.MemoryId).Frame);
        if (frame >= _expiresAtFrame)
        {
            Checks.Fail("A block of {0} bytes of frame memory was used in frame {1}, and it was only kept until frame {2}."u8, _length, frame, _expiresAtFrame - 1);
        }
    }
}
