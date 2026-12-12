// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public ref struct JobDataList
{
    private readonly Jobs _jobs;
    private readonly JobSlot _slot;

    internal JobDataList(Jobs jobs, JobSlot slot)
    {
        _jobs = jobs;
        _slot = slot;
    }

    public readonly void Read<T>(ReadOnlyJobData<T> data)
        where T : unmanaged
    {
        if (data.Data != null)
        {
            _jobs.UseData(_slot, data.Data.Use, isWrite: false);
        }
    }

    public readonly void Write<T>(JobData<T>? data)
        where T : unmanaged
    {
        if (data != null)
        {
            _jobs.UseData(_slot, data.Use, isWrite: true);
        }
    }

    public readonly void Write<T>(JobList<T>? list)
        where T : unmanaged
    {
        if (list != null)
        {
            _jobs.UseList(_slot, list);
            _jobs.UseData(_slot, list.Use, isWrite: true);
        }
    }

    public readonly void Read<T>(ReadOnlyComponents<T> components)
        where T : unmanaged
    {
        if (components.World != null)
        {
            UseWorld(components.World, components.World.GetUse(ComponentType.Of<T>()), isWrite: false);
        }
    }

    public readonly void Write<T>(Components<T> components)
        where T : unmanaged
    {
        if (components.World != null)
        {
            UseWorld(components.World, components.World.GetUse(ComponentType.Of<T>()), isWrite: true);
            components.World.MarkAllChanged(ComponentType.Of<T>());
        }
    }

    public readonly void Read<T>(ReadOnlyRelationships<T> relationships)
        where T : unmanaged
    {
        if (relationships.World != null)
        {
            UseWorld(relationships.World, relationships.World.GetUse(ComponentType.Of<T>()), isWrite: false);
        }
    }

    public readonly void Read(ReadOnlyHierarchy hierarchy)
    {
        if (hierarchy.World != null)
        {
            UseWorld(hierarchy.World, hierarchy.World.HierarchyUse, isWrite: false);
        }
    }

    internal readonly JobHandle Handle => _slot.Handle;

    internal readonly void Use(JobDataUse use, bool isWrite)
    {
        _jobs.UseData(_slot, use, isWrite);
    }

    private readonly void UseWorld(
        World world,
        JobDataUse use,
        bool isWrite)
    {
        Use(use, isWrite);
        world.TrackJob(_slot.Handle);
    }
}
