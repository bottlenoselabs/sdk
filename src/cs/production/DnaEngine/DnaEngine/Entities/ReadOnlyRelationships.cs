// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly struct ReadOnlyRelationships<T> : IEquatable<ReadOnlyRelationships<T>>
    where T : unmanaged
{
    internal ReadOnlyRelationships(World world)
    {
        World = world;
    }

    internal World? World { get; }

    public static bool operator ==(ReadOnlyRelationships<T> left, ReadOnlyRelationships<T> right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ReadOnlyRelationships<T> left, ReadOnlyRelationships<T> right)
    {
        return !left.Equals(right);
    }

    public ReadOnlySpan<Entity> GetTargets(Entity source)
    {
        return World == null ? default : World.GetRelationshipsFromLookup<T>().GetTargets(source.Index);
    }

    public ReadOnlySpan<Entity> GetSources(Entity target)
    {
        return World == null ? default : World.GetRelationshipsFromLookup<T>().GetSources(target.Index);
    }

    public bool Has(Entity source, Entity target)
    {
        return World != null && World.GetRelationshipsFromLookup<T>().Has(source, target);
    }

    public bool TryGet(
        Entity source,
        Entity target,
        out T relationship)
    {
        if (World != null)
        {
            ref var found = ref World.GetRelationshipsFromLookup<T>().Find(source, target);
            if (!Unsafe.IsNullRef(ref found))
            {
                relationship = found;
                return true;
            }
        }

        relationship = default;
        return false;
    }

    public bool Equals(ReadOnlyRelationships<T> other)
    {
        return ReferenceEquals(World, other.World);
    }

    public override bool Equals(object? obj)
    {
        return obj is ReadOnlyRelationships<T> other && Equals(other);
    }

    public override int GetHashCode()
    {
        return World == null ? 0 : RuntimeHelpers.GetHashCode(World);
    }
}

[PublicAPI]
public readonly struct ReadOnlyHierarchy : IEquatable<ReadOnlyHierarchy>
{
    internal ReadOnlyHierarchy(World world)
    {
        World = world;
    }

    internal World? World { get; }

    public static bool operator ==(ReadOnlyHierarchy left, ReadOnlyHierarchy right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ReadOnlyHierarchy left, ReadOnlyHierarchy right)
    {
        return !left.Equals(right);
    }

    public Entity GetParent(Entity child)
    {
        return World != null && World.IsAliveFromLookup(child, World.HierarchyUse) ? World.GetParentNow(child) : default;
    }

    public Children GetChildren(Entity parent)
    {
        return World != null && World.IsAliveFromLookup(parent, World.HierarchyUse) ? World.GetChildrenNow(parent) : default;
    }

    public int GetDepth(Entity entity)
    {
        return World != null && World.IsAliveFromLookup(entity, World.HierarchyUse) ? World.GetDepthNow(entity) : 0;
    }

    public bool Equals(ReadOnlyHierarchy other)
    {
        return ReferenceEquals(World, other.World);
    }

    public override bool Equals(object? obj)
    {
        return obj is ReadOnlyHierarchy other && Equals(other);
    }

    public override int GetHashCode()
    {
        return World == null ? 0 : RuntimeHelpers.GetHashCode(World);
    }
}
