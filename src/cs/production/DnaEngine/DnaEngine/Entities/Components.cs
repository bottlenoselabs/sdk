// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly struct Components<T> : IEquatable<Components<T>>
    where T : unmanaged
{
    internal Components(World world)
    {
        World = world;
    }

    internal World? World { get; }

    public static implicit operator ReadOnlyComponents<T>(Components<T> components)
    {
        return new ReadOnlyComponents<T>(components.World!);
    }

    public static bool operator ==(Components<T> left, Components<T> right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Components<T> left, Components<T> right)
    {
        return !left.Equals(right);
    }

    public ref T Get(Entity entity)
    {
        return ref World!.GetFromLookup<T>(entity, isWrite: true);
    }

    public bool Has(Entity entity)
    {
        return World != null && World.HasFromLookup<T>(entity);
    }

    public ReadOnlyComponents<T> ToReadOnlyComponents()
    {
        return new ReadOnlyComponents<T>(World!);
    }

    public bool Equals(Components<T> other)
    {
        return ReferenceEquals(World, other.World);
    }

    public override bool Equals(object? obj)
    {
        return obj is Components<T> other && Equals(other);
    }

    public override int GetHashCode()
    {
        return World == null ? 0 : RuntimeHelpers.GetHashCode(World);
    }
}

[PublicAPI]
public readonly struct ReadOnlyComponents<T> : IEquatable<ReadOnlyComponents<T>>
    where T : unmanaged
{
    internal ReadOnlyComponents(World world)
    {
        World = world;
    }

    internal World? World { get; }

    public static bool operator ==(ReadOnlyComponents<T> left, ReadOnlyComponents<T> right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ReadOnlyComponents<T> left, ReadOnlyComponents<T> right)
    {
        return !left.Equals(right);
    }

    public ref readonly T Get(Entity entity)
    {
        return ref World!.GetFromLookup<T>(entity, isWrite: false);
    }

    public bool Has(Entity entity)
    {
        return World != null && World.HasFromLookup<T>(entity);
    }

    public bool TryGet(Entity entity, out T component)
    {
        if (World != null && World.HasFromLookup<T>(entity))
        {
            component = World.GetFromLookup<T>(entity, isWrite: false);
            return true;
        }

        component = default;
        return false;
    }

    public bool Equals(ReadOnlyComponents<T> other)
    {
        return ReferenceEquals(World, other.World);
    }

    public override bool Equals(object? obj)
    {
        return obj is ReadOnlyComponents<T> other && Equals(other);
    }

    public override int GetHashCode()
    {
        return World == null ? 0 : RuntimeHelpers.GetHashCode(World);
    }
}
