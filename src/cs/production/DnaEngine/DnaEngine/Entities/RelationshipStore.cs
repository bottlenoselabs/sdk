// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal abstract unsafe class RelationshipStore
{
    protected RelationshipStore(ComponentType type)
    {
        Type = type;
        Use = new JobDataUse(type.Name);
    }

    public ComponentType Type { get; }

    public JobDataUse Use { get; }

    public abstract ReadOnlySpan<Entity> GetTargets(int sourceIndex);

    public abstract ReadOnlySpan<Entity> GetSources(int targetIndex);

    public abstract bool Has(Entity source, Entity target);

    public abstract ref byte FindData(Entity source, Entity target);

    public abstract void SetRaw(
        Entity source,
        Entity target,
        void* value);

    public abstract bool Remove(Entity source, Entity target);

    public abstract void RemoveSource(Entity source);

    public abstract void Clear();
}

internal sealed unsafe class RelationshipStore<T> : RelationshipStore
    where T : unmanaged
{
    private PooledList<Entity>[] _targets = new PooledList<Entity>[64];
    private PooledList<T>[] _values = new PooledList<T>[64];
    private PooledList<Entity>[] _sources = new PooledList<Entity>[64];

    public RelationshipStore(ComponentType type)
        : base(type)
    {
    }

    public override ReadOnlySpan<Entity> GetTargets(int sourceIndex)
    {
        return sourceIndex < _targets.Length ? _targets[sourceIndex].AsSpan() : default;
    }

    public override ReadOnlySpan<Entity> GetSources(int targetIndex)
    {
        return targetIndex < _sources.Length ? _sources[targetIndex].AsSpan() : default;
    }

    public override bool Has(Entity source, Entity target)
    {
        return GetTargets(source.Index).Contains(target);
    }

    public override ref byte FindData(Entity source, Entity target)
    {
        ref var value = ref Find(source, target);
        return ref Unsafe.IsNullRef(ref value) ? ref Unsafe.NullRef<byte>() : ref Unsafe.As<T, byte>(ref value);
    }

    public ref T Find(Entity source, Entity target)
    {
        var index = GetTargets(source.Index).IndexOf(target);
        return ref index < 0 ? ref Unsafe.NullRef<T>() : ref _values[source.Index].AsSpan()[index];
    }

    public void Set(
        Entity source,
        Entity target,
        in T value)
    {
        EnsureCapacity(Math.Max(source.Index, target.Index));
        var targets = _targets[source.Index].AsSpan();
        var index = targets.IndexOf(target);
        if (index >= 0)
        {
            _values[source.Index].AsSpan()[index] = value;
            return;
        }

        if (Type.IsExclusive)
        {
            while (_targets[source.Index].Count > 0)
            {
                _ = Remove(source, _targets[source.Index].AsSpan()[0]);
            }
        }

        _targets[source.Index].Add(target);
        _values[source.Index].Add(value);
        _sources[target.Index].Add(source);
    }

    public override void SetRaw(
        Entity source,
        Entity target,
        void* value)
    {
        Set(source, target, Unsafe.Read<T>(value));
    }

    public override bool Remove(Entity source, Entity target)
    {
        var index = GetTargets(source.Index).IndexOf(target);
        if (index < 0)
        {
            return false;
        }

        _targets[source.Index].RemoveAt(index);
        _values[source.Index].RemoveAt(index);
        var sourceIndex = _sources[target.Index].AsSpan().IndexOf(source);
        if (sourceIndex >= 0)
        {
            _sources[target.Index].RemoveAt(sourceIndex);
        }

        return true;
    }

    public override void RemoveSource(Entity source)
    {
        while (GetTargets(source.Index).Length > 0)
        {
            _ = Remove(source, GetTargets(source.Index)[^1]);
        }
    }

    public override void Clear()
    {
        for (var i = 0; i < _targets.Length; i++)
        {
            _targets[i].Clear();
            _values[i].Clear();
            _sources[i].Clear();
        }
    }

    private void EnsureCapacity(int index)
    {
        if (index < _targets.Length)
        {
            return;
        }

        var length = Math.Max(_targets.Length * 2, index + 1);
        Array.Resize(ref _targets, length);
        Array.Resize(ref _values, length);
        Array.Resize(ref _sources, length);
    }
}
