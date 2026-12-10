// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly unsafe struct WorldChanges : IEquatable<WorldChanges>
{
    private readonly WorldChangeBuffer? _buffer;

    internal WorldChanges(WorldChangeBuffer? buffer)
    {
        _buffer = buffer;
    }

    public static bool operator ==(WorldChanges left, WorldChanges right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(WorldChanges left, WorldChanges right)
    {
        return !left.Equals(right);
    }

    public Entity Create()
    {
        return Buffer("Create")?.Create() ?? default;
    }

    public void Destroy(Entity entity)
    {
        Buffer("Destroy")?.Add(WorldChangeKind.Destroy, entity, default, null, null);
    }

    public void Add<T>(Entity entity)
        where T : unmanaged
    {
        Set(entity, default(T));
    }

    public void Set<T>(Entity entity, in T component)
        where T : unmanaged
    {
        var copy = component;
        Buffer("Set")?.Add(WorldChangeKind.Set, entity, default, ComponentType.Of<T>(), &copy);
    }

    public void Remove<T>(Entity entity)
        where T : unmanaged
    {
        Buffer("Remove")?.Add(WorldChangeKind.Remove, entity, default, ComponentType.Of<T>(), null);
    }

    public void SetParent(Entity child, Entity parent)
    {
        Buffer("SetParent")?.Add(WorldChangeKind.SetParent, child, parent, null, null);
    }

    public void RemoveParent(Entity child)
    {
        Buffer("RemoveParent")?.Add(WorldChangeKind.RemoveParent, child, default, null, null);
    }

    public void Add<T>(Entity source, Entity target)
        where T : unmanaged
    {
        Set(source, target, default(T));
    }

    public void Set<T>(
        Entity source,
        Entity target,
        in T relationship)
        where T : unmanaged
    {
        var copy = relationship;
        Buffer("Set")?.Add(WorldChangeKind.SetRelationship, source, target, ComponentType.Of<T>(), &copy);
    }

    public void Remove<T>(Entity source, Entity target)
        where T : unmanaged
    {
        Buffer("Remove")?.Add(WorldChangeKind.RemoveRelationship, source, target, ComponentType.Of<T>(), null);
    }

    public bool Equals(WorldChanges other)
    {
        return ReferenceEquals(_buffer, other._buffer);
    }

    public override bool Equals(object? obj)
    {
        return obj is WorldChanges other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _buffer == null ? 0 : RuntimeHelpers.GetHashCode(_buffer);
    }

    private WorldChangeBuffer? Buffer(string function)
    {
        if (_buffer == null && Checks.IsEnabled)
        {
            Checks.Fail($"WorldChanges.{function} needs the WorldChanges that a system's Execute gets, and this one is empty.");
        }

        return _buffer;
    }
}

internal enum WorldChangeKind
{
    Create,

    Destroy,

    Set,

    Remove,

    SetParent,

    RemoveParent,

    SetRelationship,

    RemoveRelationship
}

internal readonly record struct WorldChange(
    WorldChangeKind Kind,
    Entity Entity,
    Entity Other,
    ComponentType? Type,
    int ValueOffset);

internal sealed unsafe class WorldChangeBuffer
{
    private const int ValueAlignment = 16;

    private byte[] _values = new byte[256];
    private int _valueSize;

    public List<WorldChange> Changes { get; } = [];

    public int CreatedCount { get; private set; }

    public Entity Create()
    {
        var entity = new Entity(CreatedCount++, -1);
        Add(WorldChangeKind.Create, entity, default, null, null);
        return entity;
    }

    public void Add(
        WorldChangeKind kind,
        Entity entity,
        Entity other,
        ComponentType? type,
        void* value)
    {
        var offset = -1;
        if (value != null && type != null)
        {
            offset = (_valueSize + ValueAlignment - 1) & ~(ValueAlignment - 1);
            var end = offset + type.Size;
            if (end > _values.Length)
            {
                Array.Resize(ref _values, Math.Max(_values.Length * 2, end));
            }

            new Span<byte>(value, type.Size).CopyTo(_values.AsSpan(offset, type.Size));
            _valueSize = end;
        }

        Changes.Add(new WorldChange(kind, entity, other, type, offset));
    }

    public byte[] Values => _values;

    public void Clear()
    {
        Changes.Clear();
        CreatedCount = 0;
        _valueSize = 0;
    }
}
