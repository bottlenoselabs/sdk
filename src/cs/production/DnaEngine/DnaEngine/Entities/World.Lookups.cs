// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    internal ref T GetFromLookup<T>(Entity entity, bool isWrite)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        var isOnMainThread = _jobs.IsOnMainThread;
        if (isOnMainThread)
        {
            _jobs.WaitForUse(GetUse(type), isWrite);
        }

        ref var component = ref GetUnchecked<T>(entity);
        if (!Unsafe.IsNullRef(ref component))
        {
            if (isWrite && isOnMainThread)
            {
                MarkChanged(entity, type);
            }

            return ref component;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"Components<{type.Name}> needs an entity with a {type.Name}, and {entity} has none. Check with its Has first.");
        }

        return ref Missing<T>.Value;
    }

    internal bool HasFromLookup<T>(Entity entity)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        if (_jobs.IsOnMainThread)
        {
            _jobs.WaitForUse(GetUse(type), isWrite: false);
        }

        return !Unsafe.IsNullRef(ref GetUnchecked<T>(entity));
    }

    internal RelationshipStore<T> GetRelationshipsFromLookup<T>()
        where T : unmanaged
    {
        var store = GetRelationshipStore<T>();
        if (_jobs.IsOnMainThread)
        {
            _jobs.WaitForUse(store.Use, isWrite: false);
        }

        return store;
    }

    internal bool IsAliveFromLookup(Entity entity, JobDataUse use)
    {
        if (_jobs.IsOnMainThread)
        {
            _jobs.WaitForUse(use, isWrite: false);
        }

        return IsAlive(entity);
    }
}
