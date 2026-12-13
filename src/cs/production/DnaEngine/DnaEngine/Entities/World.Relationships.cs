// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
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
        if (!CheckRelationship<T>("World.Set", source, target))
        {
            return;
        }

        var store = GetRelationshipStore<T>();
        WaitToWrite(store.Use);
        store.Set(source, target, relationship);
    }

    public bool Has<T>(Entity source, Entity target)
        where T : unmanaged
    {
        if (!CheckUsable("World.Has") || !IsAlive(source) || !IsAlive(target) || !CheckRelationshipType<T>("World.Has"))
        {
            return false;
        }

        var store = GetRelationshipStore<T>();
        WaitToRead(store.Use);
        return store.Has(source, target);
    }

    public ref readonly T Get<T>(Entity source, Entity target)
        where T : unmanaged
    {
        return ref Find<T>(
            source,
            target,
            isWrite: false,
            "World.Get");
    }

    public ref T GetRef<T>(Entity source, Entity target)
        where T : unmanaged
    {
        return ref Find<T>(
            source,
            target,
            isWrite: true,
            "World.GetRef");
    }

    public void Remove<T>(Entity source, Entity target)
        where T : unmanaged
    {
        if (!CheckUsable("World.Remove") || !IsAlive(source) || !CheckRelationshipType<T>("World.Remove"))
        {
            return;
        }

        var store = GetRelationshipStore<T>();
        WaitToWrite(store.Use);
        _ = store.Remove(source, target);
    }

    public ReadOnlySpan<Entity> GetTargets<T>(Entity source)
        where T : unmanaged
    {
        if (!CheckUsable("World.GetTargets") || !IsAlive(source) || !CheckRelationshipType<T>("World.GetTargets"))
        {
            return default;
        }

        var store = GetRelationshipStore<T>();
        WaitToRead(store.Use);
        return store.GetTargets(source.Index);
    }

    public ReadOnlySpan<Entity> GetSources<T>(Entity target)
        where T : unmanaged
    {
        if (!CheckUsable("World.GetSources") || !IsAlive(target) || !CheckRelationshipType<T>("World.GetSources"))
        {
            return default;
        }

        var store = GetRelationshipStore<T>();
        WaitToRead(store.Use);
        return store.GetSources(target.Index);
    }

    public ReadOnlyRelationships<T> GetRelationships<T>()
        where T : unmanaged
    {
        return new ReadOnlyRelationships<T>(this);
    }

    private bool CheckRelationship<T>(
        string function,
        Entity source,
        Entity target)
        where T : unmanaged
    {
        return CheckUsable(function) && CheckAlive(source, function) && CheckAlive(target, function) &&
               CheckRelationshipType<T>(function);
    }

    private bool CheckRelationshipType<T>(string function)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        if (type.Storage == ComponentStorage.Relationship)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"{function}<{type.Name}> with a target is for relationships, and {type.Name} isn't one. Add [Relationship] to {type.Name}, or use the {function} without a target for a component.");
        }

        return false;
    }

    private ref T Find<T>(
        Entity source,
        Entity target,
        bool isWrite,
        string function)
        where T : unmanaged
    {
        if (!CheckRelationship<T>(function, source, target))
        {
            return ref Missing<T>.Value;
        }

        var store = GetRelationshipStore<T>();
        if (isWrite)
        {
            WaitToWrite(store.Use);
        }
        else
        {
            WaitToRead(store.Use);
        }

        ref var relationship = ref store.Find(source, target);
        if (!Unsafe.IsNullRef(ref relationship))
        {
            return ref relationship;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"{function}<{typeof(T).Name}> needs {source} to have the relationship with {target}, and it doesn't. Check with World.Has first.");
        }

        return ref Missing<T>.Value;
    }
}
