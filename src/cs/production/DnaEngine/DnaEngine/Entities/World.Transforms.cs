// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    private int _placedTransformCount;

    internal int PlacedTransformCount => _placedTransformCount;

    internal unsafe void UpdateTransforms<TLocal, TWorld, TTransforms>(in SystemChunk chunk)
        where TLocal : unmanaged
        where TWorld : unmanaged
        where TTransforms : struct, ITransforms<TLocal, TWorld>
    {
        var localId = ComponentType.Of<TLocal>().Id;
        var worldId = ComponentType.Of<TWorld>().Id;
        var changedSince = chunk.ChangedSince;
        var changeTick = chunk.ChangeTick;
        var update = new TransformUpdate(
            localId,
            worldId,
            ComponentType.Of<Parent>().Id,
            changedSince);
        var locals = chunk.GetReadOnlyColumn<TLocal>(0);
        var worlds = chunk.GetColumn<TWorld>(1);
        var entities = chunk.Entities;
        var parents = chunk.FindReadOnlyColumn<Parent>();
        var placedCount = 0;
        for (var row = 0; row < chunk.Count; row++)
        {
            TWorld* parentWorld = null;
            if (!parents.IsEmpty)
            {
                ref var parentRecord = ref _records[parents[row].Value.Index];
                var parentTable = TableOf(parentRecord);
                var parentWorldColumn = parentTable.FindColumn(worldId);
                if (parentWorldColumn >= 0)
                {
                    var parentLocalColumn = parentTable.FindColumn(localId);
                    var isParentPlaced = parentLocalColumn >= 0;
                    if (isParentPlaced && parentTable.GetColumnChangeTick(parentLocalColumn) > changedSince)
                    {
                        continue;
                    }

                    var parentChunk = parentRecord.Row / parentTable.RowsPerChunk;
                    var isMovedWithParent = isParentPlaced && parentTable.GetChangeTick(parentChunk, parentLocalColumn) > changedSince;
                    if (isMovedWithParent || (isParentPlaced && IsMovedWithAnAncestor(parentTable, parentChunk, parentRecord.Row, update)))
                    {
                        continue;
                    }

                    parentWorld = (TWorld*)parentTable.GetComponent(parentChunk, parentRecord.Row - (parentChunk * parentTable.RowsPerChunk), parentWorldColumn);
                }
            }

            worlds[row] = parentWorld == null ? TTransforms.GetWorld(locals[row]) : TTransforms.GetWorld(locals[row], *parentWorld);
            placedCount++;
            var firstChild = _records[entities[row].Index].FirstChild;
            if (firstChild != NoIndex)
            {
                UpdateChildTransforms<TLocal, TWorld, TTransforms>(
                    firstChild,
                    worlds[row],
                    localId,
                    worldId,
                    changeTick,
                    ref placedCount);
            }
        }

        _ = Interlocked.Add(ref _placedTransformCount, placedCount);
    }

    private void UpdateTransforms()
    {
        var hierarchy = Hierarchy;
        var parents = GetReadOnlyComponents<Parent>();
        var transforms3D = new TransformSystem<Transform3D, WorldTransform3D, Transforms3D> { Hierarchy = hierarchy, Parents = parents };
        var transforms2D = new TransformSystem<Transform2D, WorldTransform2D, Transforms2D> { Hierarchy = hierarchy, Parents = parents };
        var isScheduled = false;
        _placedTransformCount = 0;
        if (HasEntities(transforms3D))
        {
            _ = Schedule(transforms3D);
            isScheduled = true;
        }

        if (HasEntities(transforms2D))
        {
            _ = Schedule(transforms2D);
            isScheduled = true;
        }

        if (isScheduled)
        {
            Sync();
        }
    }

    private unsafe bool IsMovedWithAnAncestor(
        Table table,
        int chunk,
        int row,
        in TransformUpdate update)
    {
        while (true)
        {
            var parentColumn = table.FindColumn(update.ParentId);
            if (parentColumn < 0)
            {
                return false;
            }

            if (table.GetChangeTick(chunk, parentColumn) > update.ChangedSince)
            {
                return true;
            }

            var parent = (Parent*)table.GetComponent(chunk, row - (chunk * table.RowsPerChunk), parentColumn);
            ref var record = ref _records[parent->Value.Index];
            table = TableOf(record);
            var localColumn = table.FindColumn(update.LocalId);
            if (localColumn < 0 || !table.Has(update.WorldId))
            {
                return false;
            }

            row = record.Row;
            chunk = row / table.RowsPerChunk;
            if (table.GetChangeTick(chunk, localColumn) > update.ChangedSince)
            {
                return true;
            }
        }
    }

    private unsafe void UpdateChildTransforms<TLocal, TWorld, TTransforms>(
        int firstChild,
        in TWorld parentWorld,
        int localId,
        int worldId,
        long changeTick,
        ref int placedCount)
        where TLocal : unmanaged
        where TWorld : unmanaged
        where TTransforms : struct, ITransforms<TLocal, TWorld>
    {
        var child = firstChild;
        while (child != NoIndex)
        {
            ref var record = ref _records[child];
            child = record.NextSibling;
            var table = TableOf(record);
            var localColumn = table.FindColumn(localId);
            var worldColumn = table.FindColumn(worldId);
            if (localColumn < 0 || worldColumn < 0)
            {
                continue;
            }

            var chunk = record.Row / table.RowsPerChunk;
            var rowInChunk = record.Row - (chunk * table.RowsPerChunk);
            ref readonly var local = ref Unsafe.AsRef<TLocal>(table.GetComponent(chunk, rowInChunk, localColumn));
            ref var world = ref Unsafe.AsRef<TWorld>(table.GetComponent(chunk, rowInChunk, worldColumn));
            world = TTransforms.GetWorld(local, parentWorld);
            table.SetChangeTick(chunk, worldColumn, changeTick);
            placedCount++;
            if (record.FirstChild != NoIndex)
            {
                UpdateChildTransforms<TLocal, TWorld, TTransforms>(
                    record.FirstChild,
                    world,
                    localId,
                    worldId,
                    changeTick,
                    ref placedCount);
            }
        }
    }

    private bool HasEntities<TSystem>(in TSystem system)
        where TSystem : struct, ISystem
    {
        foreach (var queryTable in GetQuery(system).Tables)
        {
            if (queryTable.Table.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct TransformUpdate(
        int LocalId,
        int WorldId,
        int ParentId,
        long ChangedSince);
}
