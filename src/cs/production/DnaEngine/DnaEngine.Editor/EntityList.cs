// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Runtime.InteropServices;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class EntityList
{
    public const int LabelSize = 64;
    public const int TitleSize = 48;

    private readonly HashSet<Entity> _openEntities = [];
    private readonly List<EntityRow> _rows = [];
    private readonly List<ComponentType> _types = [];

    public ReadOnlySpan<EntityRow> Rows => CollectionsMarshal.AsSpan(_rows);

    public static int FormatLabel(
        World world,
        Entity entity,
        Span<char> destination)
    {
        if (world.TryGet<StringName>(entity, out var name) && !name.IsEmpty && name.TryFormat(destination, out var nameLength, default, null))
        {
            return nameLength;
        }

        destination[0] = '#';
        return entity.Index.TryFormat(destination[1..], out var indexLength, default, CultureInfo.InvariantCulture) ? indexLength + 1 : 1;
    }

    public static int FormatTitle(int entityCount, Span<char> destination)
    {
        return destination.TryWrite(CultureInfo.InvariantCulture, $"Entities ({entityCount:N0})###Entities", out var length) ? length : 0;
    }

    public bool IsOpen(Entity entity)
    {
        return _openEntities.Contains(entity);
    }

    public void SetOpen(Entity entity, bool isOpen)
    {
        if (isOpen)
        {
            _ = _openEntities.Add(entity);
        }
        else
        {
            _ = _openEntities.Remove(entity);
        }
    }

    public static void GetComponentTypes(
        World world,
        Entity entity,
        List<ComponentType> types)
    {
        world.GetComponentTypes(entity, types);
        types.Sort(static (a, b) => a.IsWrittenByWorld != b.IsWrittenByWorld ? a.IsWrittenByWorld.CompareTo(b.IsWrittenByWorld) : a.Id.CompareTo(b.Id));
    }

    public int FormatComponents(
        World world,
        Entity entity,
        Span<char> destination)
    {
        GetComponentTypes(world, entity, _types);
        var length = 0;
        foreach (var type in _types)
        {
            if (type.IsParent || type.Type == typeof(StringName))
            {
                continue;
            }

            var separator = length > 0 ? 1 : 0;
            if (length + separator + type.Name.Length > destination.Length)
            {
                break;
            }

            if (separator > 0)
            {
                destination[length] = ' ';
            }

            type.Name.CopyTo(destination[(length + separator)..]);
            length += separator + type.Name.Length;
        }

        return length;
    }

    public void Update(World world, ReadOnlySpan<char> filter)
    {
        _rows.Clear();
        for (var slot = 0; slot < world.EntitySlotCount; slot++)
        {
            var entity = world.FindEntityInSlot(slot);
            if (!entity.IsValid)
            {
                continue;
            }

            if (!filter.IsEmpty)
            {
                if (Matches(world, entity, filter))
                {
                    _rows.Add(new EntityRow(entity, 0, HasChildren: false));
                }
            }
            else if (!world.GetParent(entity).IsValid)
            {
                AddWithChildren(world, entity, 0);
            }
        }
    }

    private void AddWithChildren(
        World world,
        Entity entity,
        int depth)
    {
        var children = world.GetChildren(entity);
        _rows.Add(new EntityRow(entity, depth, children.Count > 0));
        if (children.Count == 0 || !_openEntities.Contains(entity))
        {
            return;
        }

        foreach (var child in children)
        {
            AddWithChildren(world, child, depth + 1);
        }
    }

    private bool Matches(
        World world,
        Entity entity,
        ReadOnlySpan<char> filter)
    {
        Span<char> label = stackalloc char[LabelSize];
        var labelLength = FormatLabel(world, entity, label);
        if (label[..labelLength].Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        world.GetComponentTypes(entity, _types);
        foreach (var type in _types)
        {
            if (type.Name.AsSpan().Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
