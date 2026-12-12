// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class World
{
    public void Add<T>(Entity entity)
        where T : unmanaged
    {
        Set(entity, default(T));
    }

    public unsafe void Set<T>(Entity entity, in T component)
        where T : unmanaged
    {
        if (!CheckUsable("World.Set") || !CheckAlive(entity, "World.Set"))
        {
            return;
        }

        var type = ComponentType.Of<T>();
        if (!CheckComponent(type, "World.Set"))
        {
            return;
        }

        if (type.Storage == ComponentStorage.Sparse)
        {
            var store = GetSparseStore<T>();
            WaitToWrite(store.Use);
            store.Set(entity.Index, component);
            return;
        }

        ref var record = ref _records[entity.Index];
        var column = TableOf(record).FindColumn(type.Id);
        if (column >= 0 && !type.IsParent)
        {
            WaitToWrite(GetUse(type));
            Unsafe.Write(TableOf(record).GetComponent(record.Row, column), component);
            TableOf(record).SetChangeTickOfRow(record.Row, column, NextChangeTick());
            return;
        }

        if (BeginStructuralChange("World.Set"))
        {
            SetNow(entity, component);
        }
    }

    public ref readonly T Get<T>(Entity entity)
        where T : unmanaged
    {
        return ref Find<T>(entity, isWrite: false, "World.Get");
    }

    public ref T GetRef<T>(Entity entity)
        where T : unmanaged
    {
        return ref Find<T>(entity, isWrite: true, "World.GetRef");
    }

    private ref T Find<T>(
        Entity entity,
        bool isWrite,
        string function)
        where T : unmanaged
    {
        if (!CheckUsable(function) || !CheckAlive(entity, function))
        {
            return ref Missing<T>.Value;
        }

        var type = ComponentType.Of<T>();
        if (!CheckComponent(type, function))
        {
            return ref Missing<T>.Value;
        }

        if (isWrite)
        {
            WaitToWrite(GetUse(type));
        }
        else
        {
            WaitToRead(GetUse(type));
        }

        ref var component = ref GetUnchecked<T>(entity);
        if (!Unsafe.IsNullRef(ref component))
        {
            if (isWrite)
            {
                MarkChanged(entity, type);
            }

            return ref component;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, $"{function}<{type.Name}> needs an entity with a {type.Name}, and {entity} has none. Check with World.Has or World.TryGet first.");
        }

        return ref Missing<T>.Value;
    }

    public bool TryGet<T>(Entity entity, out T component)
        where T : unmanaged
    {
        component = default;
        var type = ComponentType.Of<T>();
        if (!CheckUsable("World.TryGet") || !IsAlive(entity) || !CheckComponent(type, "World.TryGet"))
        {
            return false;
        }

        WaitToRead(GetUse(type));
        ref var found = ref GetUnchecked<T>(entity);
        if (Unsafe.IsNullRef(ref found))
        {
            return false;
        }

        component = found;
        return true;
    }

    public bool Has<T>(Entity entity)
        where T : unmanaged
    {
        if (!CheckUsable("World.Has") || !IsAlive(entity))
        {
            return false;
        }

        var type = ComponentType.Of<T>();
        return type.Storage switch
        {
            ComponentStorage.Table => TableOf(_records[entity.Index]).Has(type.Id),
            ComponentStorage.Sparse => GetSparseStore(type).Has(entity.Index),
            ComponentStorage.Singleton or ComponentStorage.Relationship => CheckComponent(type, "World.Has"),
            _ => false
        };
    }

    public void Remove<T>(Entity entity)
        where T : unmanaged
    {
        if (!CheckUsable("World.Remove") || !CheckAlive(entity, "World.Remove"))
        {
            return;
        }

        var type = ComponentType.Of<T>();
        if (!CheckComponent(type, "World.Remove"))
        {
            return;
        }

        if (type.Storage == ComponentStorage.Sparse)
        {
            var store = GetSparseStore(type);
            WaitToWrite(store.Use);
            _ = store.Remove(entity.Index);
            return;
        }

        if (TableOf(_records[entity.Index]).Has(type.Id) && BeginStructuralChange("World.Remove"))
        {
            RemoveNow(entity, type);
        }
    }

    public Components<T> GetComponents<T>()
        where T : unmanaged
    {
        return new Components<T>(this);
    }

    public ReadOnlyComponents<T> GetReadOnlyComponents<T>()
        where T : unmanaged
    {
        return new ReadOnlyComponents<T>(this);
    }

    internal unsafe void SetNow<T>(Entity entity, in T component)
        where T : unmanaged
    {
        var copy = component;
        SetRaw(entity, ComponentType.Of<T>(), &copy);
    }

    internal unsafe void SetRaw(
        Entity entity,
        ComponentType type,
        void* component)
    {
        switch (type.Storage)
        {
            case ComponentStorage.Table when type.IsParent:
                SetParentNow(entity, ((Parent*)component)->Value);
                return;
            case ComponentStorage.Table:
                MoveTo(entity, GetTableWith(TableOf(_records[entity.Index]), type.Id));
                ref var record = ref _records[entity.Index];
                var column = TableOf(record).FindColumn(type.Id);
                new Span<byte>(component, type.Size).CopyTo(new Span<byte>(TableOf(record).GetComponent(record.Row, column), type.Size));
                TableOf(record).SetChangeTickOfRow(record.Row, column, NextChangeTick());
                return;
            case ComponentStorage.Sparse:
                GetSparseStore(type).SetRaw(entity, component);
                return;
            case ComponentStorage.Singleton:
            case ComponentStorage.Relationship:
            default:
                return;
        }
    }

    internal void RemoveNow(Entity entity, ComponentType type)
    {
        switch (type.Storage)
        {
            case ComponentStorage.Table when type.IsParent:
                RemoveParentNow(entity);
                return;
            case ComponentStorage.Table:
                MoveTo(entity, GetTableWithout(TableOf(_records[entity.Index]), type.Id));
                return;
            case ComponentStorage.Sparse:
                _ = GetSparseStore(type).Remove(entity.Index);
                return;
            case ComponentStorage.Singleton:
            case ComponentStorage.Relationship:
            default:
                return;
        }
    }

    private bool CheckComponent(ComponentType type, string function)
    {
        if (type.Storage is ComponentStorage.Table or ComponentStorage.Sparse)
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            var use = type.Storage == ComponentStorage.Singleton
                ? $"{type.Name} is a singleton, which the world has one of: use World.SetSingleton and World.GetSingleton"
                : $"{type.Name} is a relationship, which links an entity to a target: use the {function} that takes a target";
            Checks.Fail(_logger, $"{function}<{type.Name}> is for components, and {use}.");
        }

        return false;
    }

    private static class Missing<T>
        where T : unmanaged
    {
        private static readonly T[] Values = new T[1];

        public static ref T Value
        {
            get
            {
                Values[0] = default;
                return ref Values[0];
            }
        }
    }
}
