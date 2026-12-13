// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    internal const int NoIndex = -1;

    public ReadOnlyHierarchy Hierarchy => new(this);

    public void SetParent(Entity child, Entity parent)
    {
        if (!BeginStructuralChange("World.SetParent") || !CheckAlive(child, "World.SetParent") ||
            !CheckAlive(parent, "World.SetParent") || !CheckParent(child, parent))
        {
            return;
        }

        SetParentNow(child, parent);
    }

    public void RemoveParent(Entity child)
    {
        if (BeginStructuralChange("World.RemoveParent") && CheckAlive(child, "World.RemoveParent"))
        {
            RemoveParentNow(child);
        }
    }

    public Entity GetParent(Entity child)
    {
        if (!CheckUsable("World.GetParent") || !IsAlive(child))
        {
            return default;
        }

        WaitToRead(HierarchyUse);
        return GetParentNow(child);
    }

    public Children GetChildren(Entity parent)
    {
        if (!CheckUsable("World.GetChildren") || !IsAlive(parent))
        {
            return default;
        }

        WaitToRead(HierarchyUse);
        return GetChildrenNow(parent);
    }

    public int GetDepth(Entity entity)
    {
        return CheckUsable("World.GetDepth") && IsAlive(entity) ? _records[entity.Index].Depth : 0;
    }

    internal Children GetChildrenNow(Entity parent)
    {
        ref var record = ref _records[parent.Index];
        return new Children(this, record.FirstChild, record.ChildCount);
    }

    internal Entity GetEntityAt(int index)
    {
        return new Entity(index, _records[index].Version);
    }

    internal int GetNextSiblingIndex(int index)
    {
        return _records[index].NextSibling;
    }

    internal unsafe Entity GetParentNow(Entity child)
    {
        ref var record = ref _records[child.Index];
        var column = TableOf(record).FindColumn(ComponentType.Of<Parent>().Id);
        return column < 0 ? default : ((Parent*)TableOf(record).GetComponent(record.Row, column))->Value;
    }

    internal int GetDepthNow(Entity entity)
    {
        return _records[entity.Index].Depth;
    }

    internal unsafe void SetParentNow(Entity child, Entity parent)
    {
        if (!IsAlive(child) || !IsAlive(parent) || !IsParentAllowed(child, parent))
        {
            return;
        }

        var oldParent = GetParentNow(child);
        if (oldParent == parent)
        {
            return;
        }

        RemoveFromParent(child);
        var parentType = ComponentType.Of<Parent>();
        MoveTo(child, GetTableWith(TableOf(_records[child.Index]), parentType.Id));
        ref var record = ref _records[child.Index];
        var parentColumn = TableOf(record).FindColumn(parentType.Id);
        *(Parent*)TableOf(record).GetComponent(record.Row, parentColumn) = new Parent(parent);
        TableOf(record).SetChangeTickOfRow(record.Row, parentColumn, NextChangeTick());
        AddToChildren(child.Index, parent.Index);
        SetDepth(child.Index, _records[parent.Index].Depth + 1);
    }

    internal void RemoveParentNow(Entity child)
    {
        if (!IsAlive(child) || !GetParentNow(child).IsValid)
        {
            return;
        }

        RemoveFromParent(child);
        MoveTo(child, GetTableWithout(TableOf(_records[child.Index]), ComponentType.Of<Parent>().Id));
        SetDepth(child.Index, 0);
    }

    private static bool HasSameWorldTransforms(Table from, Table to)
    {
        var world3D = ComponentType.Of<WorldTransform3D>().Id;
        var world2D = ComponentType.Of<WorldTransform2D>().Id;
        return from.Has(world3D) == to.Has(world3D) && from.Has(world2D) == to.Has(world2D);
    }

    private void MarkParentChanged(int firstChild, long tick)
    {
        var parentId = ComponentType.Of<Parent>().Id;
        for (var child = firstChild; child != NoIndex; child = _records[child].NextSibling)
        {
            ref var record = ref _records[child];
            var column = TableOf(record).FindColumn(parentId);
            if (column >= 0)
            {
                TableOf(record).SetChangeTickOfRow(record.Row, column, tick);
            }
        }
    }

    private void AddToChildren(int childIndex, int parentIndex)
    {
        ref var parent = ref _records[parentIndex];
        ref var child = ref _records[childIndex];
        child.PreviousSibling = parent.LastChild;
        child.NextSibling = NoIndex;
        if (parent.LastChild == NoIndex)
        {
            parent.FirstChild = childIndex;
        }
        else
        {
            _records[parent.LastChild].NextSibling = childIndex;
        }

        parent.LastChild = childIndex;
        parent.ChildCount++;
    }

    private void RemoveFromParent(Entity child)
    {
        var parentEntity = GetParentNow(child);
        if (!parentEntity.IsValid)
        {
            return;
        }

        ref var parent = ref _records[parentEntity.Index];
        ref var record = ref _records[child.Index];
        if (record.PreviousSibling == NoIndex)
        {
            parent.FirstChild = record.NextSibling;
        }
        else
        {
            _records[record.PreviousSibling].NextSibling = record.NextSibling;
        }

        if (record.NextSibling == NoIndex)
        {
            parent.LastChild = record.PreviousSibling;
        }
        else
        {
            _records[record.NextSibling].PreviousSibling = record.PreviousSibling;
        }

        record.PreviousSibling = NoIndex;
        record.NextSibling = NoIndex;
        parent.ChildCount--;
    }

    private void DestroyChildren(Entity parent)
    {
        while (_records[parent.Index].LastChild != NoIndex)
        {
            DestroyNow(GetEntityAt(_records[parent.Index].LastChild));
        }
    }

    private void SetDepth(int index, int depth)
    {
        _records[index].Depth = depth;
        for (var child = _records[index].FirstChild; child != NoIndex; child = _records[child].NextSibling)
        {
            SetDepth(child, depth + 1);
        }
    }

    private bool IsParentAllowed(Entity child, Entity parent)
    {
        for (var ancestor = parent; ancestor.IsValid; ancestor = GetParentNow(ancestor))
        {
            if (ancestor == child)
            {
                return false;
            }
        }

        return true;
    }

    private bool CheckParent(Entity child, Entity parent)
    {
        if (IsParentAllowed(child, parent))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"World.SetParent can't make {parent} the parent of {child}, because {child} is {parent} or one of its parents.");
        }

        return false;
    }
}
