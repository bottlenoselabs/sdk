// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    internal int EntitySlotCount => _recordCount;

    internal int RelationshipTypeCount => _relationshipStoreList.Count;

    internal bool IsMeasuringSystems { get; set; }

    internal int SystemCount => _queries.Count;

    internal SystemMeasurement GetSystemMeasurement(int index)
    {
        return _queries[index].LastFrame;
    }

    internal Entity FindEntityInSlot(int index)
    {
        ref var record = ref _records[index];
        return record.TableId != 0 ? new Entity(index, record.Version) : default;
    }

    internal void GetComponentTypes(Entity entity, List<ComponentType> types)
    {
        types.Clear();
        if (!CheckUsable("World.GetComponentTypes") || !IsAlive(entity))
        {
            return;
        }

        foreach (var componentId in TableOf(_records[entity.Index]).ComponentIds)
        {
            types.Add(ComponentType.Get(componentId));
        }

        foreach (var store in _sparseStoreList)
        {
            WaitToRead(store.Use);
            if (store.Has(entity.Index))
            {
                types.Add(store.Type);
            }
        }
    }

    internal unsafe ref byte GetComponentData(Entity entity, ComponentType type)
    {
        if (!CheckUsable("World.GetComponentData") || !IsAlive(entity))
        {
            return ref Unsafe.NullRef<byte>();
        }

        WaitToWrite(GetUse(type));
        if (type.Storage == ComponentStorage.Sparse)
        {
            return ref GetSparseStore(type).FindData(entity.Index);
        }

        if (type.Storage != ComponentStorage.Table)
        {
            return ref Unsafe.NullRef<byte>();
        }

        ref var record = ref _records[entity.Index];
        var column = TableOf(record).FindColumn(type.Id);
        if (column < 0)
        {
            return ref Unsafe.NullRef<byte>();
        }

        TableOf(record).SetChangeTickOfRow(record.Row, column, NextChangeTick());
        return ref Unsafe.AsRef<byte>(TableOf(record).GetComponent(record.Row, column));
    }

    internal void GetSingletonTypes(List<ComponentType> types)
    {
        types.Clear();
        if (!CheckUsable("World.GetSingletonTypes"))
        {
            return;
        }

        foreach (var store in _singletonStores)
        {
            if (store is { IsSet: true })
            {
                types.Add(store.Type);
            }
        }
    }

    internal ref byte GetSingletonData(ComponentType type)
    {
        if (!CheckUsable("World.GetSingletonData") || type.Storage != ComponentStorage.Singleton)
        {
            return ref Unsafe.NullRef<byte>();
        }

        var store = GetSingletonStore(type);
        if (!store.IsSet)
        {
            return ref Unsafe.NullRef<byte>();
        }

        WaitToWrite(store.Use);
        return ref store.Data;
    }

    internal ComponentType GetRelationshipType(int index)
    {
        return _relationshipStoreList[index].Type;
    }

    internal ReadOnlySpan<Entity> GetRelationshipTargets(Entity source, ComponentType type)
    {
        if (!CheckUsable("World.GetRelationshipTargets") || !IsAlive(source) || type.Storage != ComponentStorage.Relationship)
        {
            return default;
        }

        var store = GetRelationshipStore(type);
        WaitToRead(store.Use);
        return store.GetTargets(source.Index);
    }

    internal ref byte GetRelationshipData(
        Entity source,
        Entity target,
        ComponentType type)
    {
        if (!CheckUsable("World.GetRelationshipData") || !IsAlive(source) || type.Storage != ComponentStorage.Relationship)
        {
            return ref Unsafe.NullRef<byte>();
        }

        var store = GetRelationshipStore(type);
        WaitToWrite(store.Use);
        return ref store.FindData(source, target);
    }
}
