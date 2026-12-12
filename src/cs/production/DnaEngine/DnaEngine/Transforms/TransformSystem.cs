// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal interface ITransforms<TLocal, TWorld>
    where TLocal : unmanaged
    where TWorld : unmanaged
{
    static abstract TWorld GetWorld(in TLocal local);

    static abstract TWorld GetWorld(in TLocal local, in TWorld parentWorld);
}

internal readonly struct Transforms3D : ITransforms<Transform3D, WorldTransform3D>
{
    public static WorldTransform3D GetWorld(in Transform3D local)
    {
        return new WorldTransform3D(local.Matrix);
    }

    public static WorldTransform3D GetWorld(in Transform3D local, in WorldTransform3D parentWorld)
    {
        return new WorldTransform3D(local.Matrix * parentWorld.Matrix);
    }
}

internal readonly struct Transforms2D : ITransforms<Transform2D, WorldTransform2D>
{
    public static WorldTransform2D GetWorld(in Transform2D local)
    {
        return new WorldTransform2D(local.Matrix);
    }

    public static WorldTransform2D GetWorld(in Transform2D local, in WorldTransform2D parentWorld)
    {
        return new WorldTransform2D(local.Matrix * parentWorld.Matrix);
    }
}

internal struct TransformSystem<TLocal, TWorld, TTransforms> : ISystem
    where TLocal : unmanaged
    where TWorld : unmanaged
    where TTransforms : struct, ITransforms<TLocal, TWorld>
{
    public ReadOnlyHierarchy Hierarchy;
    public ReadOnlyComponents<Parent> Parents;

    public readonly void DescribeQuery(ref SystemQueryBuilder query)
    {
        query.Read<TLocal>();
        query.Write<TWorld>();
        query.Changed<TLocal>();
        query.ChangedIfHas<Parent>();
    }

    public readonly void ExecuteChunk(in SystemChunk chunk)
    {
        chunk.World.UpdateTransforms<TLocal, TWorld, TTransforms>(chunk);
    }

    public readonly void ListJobData(ref JobDataList list)
    {
        list.Read(Hierarchy);
        list.Read(Parents);
    }
}
