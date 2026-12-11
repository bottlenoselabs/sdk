// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed partial class World
{
    internal void UpdateTransforms<TLocal, TWorld, TTransforms>(in SystemChunk chunk)
        where TLocal : unmanaged
        where TWorld : unmanaged
        where TTransforms : struct, ITransforms<TLocal, TWorld>
    {
        var localId = ComponentType.Of<TLocal>().Id;
        var worldId = ComponentType.Of<TWorld>().Id;
        var locals = chunk.GetReadOnlyColumn<TLocal>(0);
        var worlds = chunk.GetColumn<TWorld>(1);
        var entities = chunk.Entities;
        var parents = chunk.FindReadOnlyColumn<Parent>();
        for (var row = 0; row < chunk.Count; row++)
        {
            var isPlacedByParent = !parents.IsEmpty && _records[parents[row].Value.Index].Table!.Has(worldId);
            if (isPlacedByParent)
            {
                continue;
            }

            worlds[row] = TTransforms.GetWorld(locals[row]);
            UpdateChildTransforms<TLocal, TWorld, TTransforms>(entities[row].Index, worlds[row], localId, worldId);
        }
    }

    private void UpdateTransforms()
    {
        var hierarchy = Hierarchy;
        var parents = GetReadOnlyComponents<Parent>();
        var transforms3D = new TransformSystem<Transform3D, WorldTransform3D, Transforms3D> { Hierarchy = hierarchy, Parents = parents };
        var transforms2D = new TransformSystem<Transform2D, WorldTransform2D, Transforms2D> { Hierarchy = hierarchy, Parents = parents };
        var isScheduled = false;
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

    private unsafe void UpdateChildTransforms<TLocal, TWorld, TTransforms>(
        int parentIndex,
        in TWorld parentWorld,
        int localId,
        int worldId)
        where TLocal : unmanaged
        where TWorld : unmanaged
        where TTransforms : struct, ITransforms<TLocal, TWorld>
    {
        for (var child = _records[parentIndex].FirstChild; child != NoIndex; child = _records[child].NextSibling)
        {
            ref var record = ref _records[child];
            var table = record.Table!;
            var localColumn = table.FindColumn(localId);
            var worldColumn = table.FindColumn(worldId);
            if (localColumn < 0 || worldColumn < 0)
            {
                continue;
            }

            ref readonly var local = ref Unsafe.AsRef<TLocal>(table.GetComponent(record.Row, localColumn));
            ref var world = ref Unsafe.AsRef<TWorld>(table.GetComponent(record.Row, worldColumn));
            world = TTransforms.GetWorld(local, parentWorld);
            UpdateChildTransforms<TLocal, TWorld, TTransforms>(child, world, localId, worldId);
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
}
