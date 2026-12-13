// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Reflection;

namespace bottlenoselabs.DnaEngine;

internal enum ComponentStorage
{
    Table,

    Sparse,

    Singleton,

    Relationship
}

internal sealed class ComponentType
{
    private static readonly Lock RegisterLock = new();
    private static ComponentType[] _types = new ComponentType[64];
    private static int _count;

    private ComponentType(
        int id,
        Type type,
        int size)
    {
        Id = id;
        Type = type;
        Name = type.Name;
        Size = size;
        Storage = ComponentStorage.Table;
    }

    public int Id { get; }

    public Type Type { get; }

    public string Name { get; }

    public int Size { get; }

    public ComponentStorage Storage { get; private init; }

    public bool IsExclusive { get; private init; }

    public bool IsDestroyedWithTarget { get; private init; }

    public bool IsParent { get; private init; }

    public ComponentType? Companion { get; private init; }

    public bool IsWrittenByWorld { get; private init; }

    public Func<ComponentType, SparseStore>? CreateSparseStore { get; private init; }

    public Func<ComponentType, RelationshipStore>? CreateRelationshipStore { get; private init; }

    public Func<ComponentType, SingletonStore>? CreateSingletonStore { get; private init; }

    public static ComponentType Get(int id)
    {
        return Volatile.Read(ref _types)[id];
    }

    public static ComponentType Of<T>()
        where T : unmanaged
    {
        return ComponentTypeOf<T>.Value;
    }

    internal static unsafe ComponentType Register<T>()
        where T : unmanaged
    {
        var type = typeof(T);
        var relationship = type.GetCustomAttribute<RelationshipAttribute>(inherit: false);
        var storage = relationship != null ? ComponentStorage.Relationship
            : type.IsDefined(typeof(SingletonAttribute), inherit: false) ? ComponentStorage.Singleton
            : type == typeof(StringName) || type.IsDefined(typeof(DontFragmentAttribute), inherit: false) ? ComponentStorage.Sparse
            : ComponentStorage.Table;
        var companion = type == typeof(Transform3D) ? Of<WorldTransform3D>()
            : type == typeof(Transform2D) ? Of<WorldTransform2D>()
            : null;

        lock (RegisterLock)
        {
            var id = _count++;
            var componentType = new ComponentType(id, type, sizeof(T))
            {
                Storage = storage,
                IsExclusive = relationship?.IsExclusive ?? false,
                IsDestroyedWithTarget = relationship?.IsDestroyedWithTarget ?? false,
                IsParent = type == typeof(Parent),
                Companion = companion,
                IsWrittenByWorld = type == typeof(WorldTransform3D) || type == typeof(WorldTransform2D),
                CreateSparseStore = static componentType => new SparseStore<T>(componentType),
                CreateRelationshipStore = static componentType => new RelationshipStore<T>(componentType),
                CreateSingletonStore = static componentType => new SingletonStore<T>(componentType)
            };

            if (id == _types.Length)
            {
                var types = new ComponentType[_types.Length * 2];
                _types.AsSpan().CopyTo(types);
                Volatile.Write(ref _types, types);
            }

            _types[id] = componentType;
            return componentType;
        }
    }

    private static class ComponentTypeOf<T>
        where T : unmanaged
    {
        public static readonly ComponentType Value = Register<T>();
    }
}
