// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class HandleTable<T>
    where T : class
{
    private Slot[] _slots = new Slot[16];
    private int _count;
    private int _firstFree = -1;

    public int Count => _count;

    public int Add(out int version)
    {
        int index;
        if (_firstFree >= 0)
        {
            index = _firstFree;
            _firstFree = _slots[index].NextFree;
        }
        else
        {
            if (_count == _slots.Length)
            {
                var slots = new Slot[_count * 2];
                _slots.AsSpan().CopyTo(slots);
                _slots = slots;
            }

            index = _count++;
            _slots[index].Version = 1;
        }

        ref var slot = ref _slots[index];
        slot.IsUsed = true;
        slot.NextFree = -1;
        version = slot.Version;
        return index;
    }

    public ref T? GetValue(int index)
    {
        return ref _slots[index].Value;
    }

    public bool IsUsed(int index)
    {
        return _slots[index].IsUsed;
    }

    public bool TryGet(
        int index,
        int version,
        [NotNullWhen(true)] out T? value)
    {
        var slots = _slots;
        if ((uint)index < (uint)slots.Length)
        {
            ref readonly var slot = ref slots[index];
            if (slot.IsUsed && slot.Version == version)
            {
                value = slot.Value;
                return value != null;
            }
        }

        value = null;
        return false;
    }

    public void Remove(int index)
    {
        ref var slot = ref _slots[index];
        slot.IsUsed = false;
        slot.Version = slot.Version == int.MaxValue ? 1 : slot.Version + 1;
        slot.NextFree = _firstFree;
        _firstFree = index;
    }

    private struct Slot
    {
        public T? Value;
        public int Version;
        public int NextFree;
        public bool IsUsed;
    }
}
