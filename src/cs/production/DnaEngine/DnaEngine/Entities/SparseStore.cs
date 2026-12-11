// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal abstract unsafe class SparseStore
{
    protected SparseStore(ComponentType type)
    {
        Type = type;
        Use = new JobDataUse(type.Name);
    }

    public ComponentType Type { get; }

    public JobDataUse Use { get; }

    public abstract bool Has(int entityIndex);

    public abstract ref byte FindData(int entityIndex);

    public abstract void SetRaw(Entity entity, void* value);

    public abstract bool Remove(int entityIndex);

    public abstract void Clear();
}

internal sealed unsafe class SparseStore<T> : SparseStore
    where T : unmanaged
{
    private int[] _denseByEntity = new int[64];
    private int[] _entityIndices = new int[16];
    private T[] _values = new T[16];
    private int _count;

    public SparseStore(ComponentType type)
        : base(type)
    {
    }

    public override bool Has(int entityIndex)
    {
        return entityIndex < _denseByEntity.Length && _denseByEntity[entityIndex] > 0;
    }

    public override ref byte FindData(int entityIndex)
    {
        ref var value = ref Find(entityIndex);
        return ref Unsafe.IsNullRef(ref value) ? ref Unsafe.NullRef<byte>() : ref Unsafe.As<T, byte>(ref value);
    }

    public ref T Find(int entityIndex)
    {
        if (entityIndex >= _denseByEntity.Length)
        {
            return ref Unsafe.NullRef<T>();
        }

        var dense = _denseByEntity[entityIndex] - 1;
        return ref dense < 0 ? ref Unsafe.NullRef<T>() : ref _values[dense];
    }

    public void Set(int entityIndex, in T value)
    {
        if (entityIndex >= _denseByEntity.Length)
        {
            Array.Resize(ref _denseByEntity, Math.Max(_denseByEntity.Length * 2, entityIndex + 1));
        }

        var dense = _denseByEntity[entityIndex] - 1;
        if (dense < 0)
        {
            if (_count == _values.Length)
            {
                Array.Resize(ref _values, _values.Length * 2);
                Array.Resize(ref _entityIndices, _entityIndices.Length * 2);
            }

            dense = _count++;
            _entityIndices[dense] = entityIndex;
            _denseByEntity[entityIndex] = dense + 1;
        }

        _values[dense] = value;
    }

    public override void SetRaw(Entity entity, void* value)
    {
        Set(entity.Index, Unsafe.Read<T>(value));
    }

    public override bool Remove(int entityIndex)
    {
        if (!Has(entityIndex))
        {
            return false;
        }

        var dense = _denseByEntity[entityIndex] - 1;
        var last = --_count;
        if (dense != last)
        {
            var movedEntityIndex = _entityIndices[last];
            _entityIndices[dense] = movedEntityIndex;
            _values[dense] = _values[last];
            _denseByEntity[movedEntityIndex] = dense + 1;
        }

        _values[last] = default;
        _denseByEntity[entityIndex] = 0;
        return true;
    }

    public override void Clear()
    {
        Array.Clear(_denseByEntity);
        Array.Clear(_values);
        _count = 0;
    }
}
