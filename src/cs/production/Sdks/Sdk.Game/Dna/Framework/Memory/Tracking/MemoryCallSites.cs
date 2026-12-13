// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory.Tracking;

internal unsafe struct MemoryCallSites
{
    public const int MaximumCount = 65536;
    public const int MaximumFileLength = 1024;
    public const int FileBytesCapacity = 16 * 1024 * 1024;

    private const int EntryCapacity = MaximumCount * 2;

    private MemoryLock _lock;
    private MemoryCallSiteEntry* _entries;
    private int* _entryIndexes;
    private byte* _files;
    private int _filesUsed;
    private int _count;

    public static nuint GetSize()
    {
        return (nuint)((sizeof(MemoryCallSiteEntry) * EntryCapacity) + (sizeof(int) * MaximumCount) + FileBytesCapacity);
    }

    public void Initialize(byte* memory)
    {
        _entries = (MemoryCallSiteEntry*)memory;
        _entryIndexes = (int*)(memory + (sizeof(MemoryCallSiteEntry) * EntryCapacity));
        _files = (byte*)(_entryIndexes + MaximumCount);
        _count = 1;
    }

    public int Get(ReadOnlySpan<byte> file, int line)
    {
        var path = file[..Math.Min(file.Length, MaximumFileLength)];
        var hash = HashCode.Combine(MemoryUtf8.GetHashCode(path), line);
        var id = Find(path, line, hash);
        if (id != 0)
        {
            return id;
        }

        _lock.Enter();
        id = Find(path, line, hash);
        if (id == 0)
        {
            id = Add(path, line, hash);
        }

        _lock.Exit();
        return id;
    }

    public readonly bool TryFind(
        int id,
        out ReadOnlySpan<byte> file,
        out int line)
    {
        if (id <= 0 || id >= Volatile.Read(ref Unsafe.AsRef(in _count)))
        {
            file = default;
            line = 0;
            return false;
        }

        var entry = _entries + _entryIndexes[id];
        file = new ReadOnlySpan<byte>(_files + entry->FileOffset, entry->FileLength);
        line = entry->Line;
        return true;
    }

    private readonly int Find(
        ReadOnlySpan<byte> path,
        int line,
        int hash)
    {
        const int mask = EntryCapacity - 1;
        var index = hash & mask;
        while (true)
        {
            var entry = _entries + index;
            if (Volatile.Read(ref entry->IsReady) == 0)
            {
                return 0;
            }

            if (entry->Hash == hash && entry->Line == line && new ReadOnlySpan<byte>(_files + entry->FileOffset, entry->FileLength).SequenceEqual(path))
            {
                return entry->Id;
            }

            index = (index + 1) & mask;
        }
    }

    private int Add(
        ReadOnlySpan<byte> path,
        int line,
        int hash)
    {
        if (_count >= MaximumCount || _filesUsed + path.Length > FileBytesCapacity)
        {
            return 0;
        }

        const int mask = EntryCapacity - 1;
        var index = hash & mask;
        while (_entries[index].IsReady != 0)
        {
            index = (index + 1) & mask;
        }

        path.CopyTo(new Span<byte>(_files + _filesUsed, path.Length));
        var id = _count;
        var entry = _entries + index;
        entry->Hash = hash;
        entry->Line = line;
        entry->Id = id;
        entry->FileOffset = _filesUsed;
        entry->FileLength = path.Length;
        _filesUsed += path.Length;
        _entryIndexes[id] = index;
        Volatile.Write(ref entry->IsReady, 1);
        Volatile.Write(ref _count, id + 1);
        return id;
    }
}
