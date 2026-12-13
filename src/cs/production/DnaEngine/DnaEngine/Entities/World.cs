// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe partial class World : IDisposable
{
    private readonly Jobs _jobs;
    private readonly ILogger _logger;
    private const int InitialRecordCount = 256;
    private const int MaximumRecordCount = 1 << 27;

    private readonly MemoryAllocator _allocator;
    private readonly MemoryChunk _memory;
    private readonly List<Table> _tables = [];
    private readonly Dictionary<TableKey, Table> _tablesByKey = [];
    private readonly Table _emptyTable;

    private MemoryBlock _recordBlock;
    private EntityRecord* _records;
    private int _recordCapacity;
    private int _recordCount;
    private int[] _freeIndices = new int[64];
    private int _freeCount;

    private JobDataUse?[] _componentUses = new JobDataUse?[64];
    private SparseStore?[] _sparseStores = new SparseStore?[64];
    private RelationshipStore?[] _relationshipStores = new RelationshipStore?[64];
    private SingletonStore?[] _singletonStores = new SingletonStore?[64];
    private readonly List<SparseStore> _sparseStoreList = [];
    private readonly List<RelationshipStore> _relationshipStoreList = [];

    private int _iterationDepth;
    private long _changeTick;
    private bool _isDisposed;

    internal World(Jobs jobs, ILogger logger)
    {
        _jobs = jobs;
        _logger = logger;
        _allocator = Memory.CreateAllocator(Memory.EntitiesBudget, "Entities"u8);
        _memory = new MemoryChunk(_allocator);
        _recordBlock = _allocator.Allocate(InitialRecordCount * sizeof(EntityRecord), sizeof(long));
        _records = (EntityRecord*)_recordBlock.Address;
        _recordCapacity = InitialRecordCount;
        _emptyTable = AddTable([]);
    }

    public int EntityCount { get; private set; }

    public int TableCount => _tables.Count;

    internal JobDataUse HierarchyUse { get; } = new("Hierarchy");

    internal Jobs Jobs => _jobs;

    public Entity Create()
    {
        if (!BeginStructuralChange("World.Create"))
        {
            return default;
        }

        return CreateIn(_emptyTable);
    }

    public Entity Create<T1>(in T1 component1)
        where T1 : unmanaged
    {
        if (!BeginStructuralChange("World.Create"))
        {
            return default;
        }

        var entity = CreateIn(WithTableComponent<T1>(_emptyTable));
        SetNow(entity, component1);
        return entity;
    }

    public Entity Create<T1, T2>(in T1 component1, in T2 component2)
        where T1 : unmanaged
        where T2 : unmanaged
    {
        if (!BeginStructuralChange("World.Create"))
        {
            return default;
        }

        var table = WithTableComponent<T2>(WithTableComponent<T1>(_emptyTable));
        var entity = CreateIn(table);
        SetNow(entity, component1);
        SetNow(entity, component2);
        return entity;
    }

    public Entity Create<T1, T2, T3>(
        in T1 component1,
        in T2 component2,
        in T3 component3)
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged
    {
        if (!BeginStructuralChange("World.Create"))
        {
            return default;
        }

        var table = WithTableComponent<T3>(WithTableComponent<T2>(WithTableComponent<T1>(_emptyTable)));
        var entity = CreateIn(table);
        SetNow(entity, component1);
        SetNow(entity, component2);
        SetNow(entity, component3);
        return entity;
    }

    public Entity Create<T1, T2, T3, T4>(
        in T1 component1,
        in T2 component2,
        in T3 component3,
        in T4 component4)
        where T1 : unmanaged
        where T2 : unmanaged
        where T3 : unmanaged
        where T4 : unmanaged
    {
        if (!BeginStructuralChange("World.Create"))
        {
            return default;
        }

        var table = WithTableComponent<T4>(WithTableComponent<T3>(WithTableComponent<T2>(WithTableComponent<T1>(_emptyTable))));
        var entity = CreateIn(table);
        SetNow(entity, component1);
        SetNow(entity, component2);
        SetNow(entity, component3);
        SetNow(entity, component4);
        return entity;
    }

    public void Destroy(Entity entity)
    {
        if (!BeginStructuralChange("World.Destroy") || !CheckAlive(entity, "World.Destroy"))
        {
            return;
        }

        DestroyNow(entity);
    }

    public bool IsAlive(Entity entity)
    {
        return entity.IsValid && entity.Index < _recordCount && _records[entity.Index].Version == entity.Version &&
               _records[entity.Index].TableId != 0;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        if (_jobs.IsOnMainThread)
        {
            WaitForJobs();
        }

        _isDisposed = true;
        foreach (var table in _tables)
        {
            table.ReturnChunks();
        }

        foreach (var store in _relationshipStoreList)
        {
            store.Clear();
        }

        _memory.Dispose();
        _allocator.Free(_recordBlock);
        _allocator.Dispose();
        _recordBlock = default;
        _records = null;
        _recordCapacity = 0;
    }

    internal long NextChangeTick()
    {
        return ++_changeTick;
    }

    internal void MarkAllChanged(ComponentType type)
    {
        if (type.Storage != ComponentStorage.Table)
        {
            return;
        }

        var tick = NextChangeTick();
        foreach (var table in _tables)
        {
            var column = table.FindColumn(type.Id);
            if (column >= 0)
            {
                table.SetColumnChangeTick(column, tick);
            }
        }
    }

    internal JobDataUse GetUse(ComponentType type)
    {
        switch (type.Storage)
        {
            case ComponentStorage.Sparse:
                return GetSparseStore(type).Use;
            case ComponentStorage.Relationship:
                return GetRelationshipStore(type).Use;
            case ComponentStorage.Singleton:
                return GetSingletonStore(type).Use;
            case ComponentStorage.Table:
            default:
                if (type.Id >= _componentUses.Length)
                {
                    Array.Resize(ref _componentUses, Math.Max(_componentUses.Length * 2, type.Id + 1));
                }

                return _componentUses[type.Id] ??= new JobDataUse(type.Name);
        }
    }

    internal SparseStore GetSparseStore(ComponentType type)
    {
        if (type.Id >= _sparseStores.Length)
        {
            Array.Resize(ref _sparseStores, Math.Max(_sparseStores.Length * 2, type.Id + 1));
        }

        if (_sparseStores[type.Id] is { } store)
        {
            return store;
        }

        store = type.CreateSparseStore!(type);
        _sparseStores[type.Id] = store;
        _sparseStoreList.Add(store);
        return store;
    }

    internal SparseStore<T> GetSparseStore<T>()
        where T : unmanaged
    {
        return (SparseStore<T>)GetSparseStore(ComponentType.Of<T>());
    }

    internal RelationshipStore GetRelationshipStore(ComponentType type)
    {
        if (type.Id >= _relationshipStores.Length)
        {
            Array.Resize(ref _relationshipStores, Math.Max(_relationshipStores.Length * 2, type.Id + 1));
        }

        if (_relationshipStores[type.Id] is { } store)
        {
            return store;
        }

        store = type.CreateRelationshipStore!(type);
        _relationshipStores[type.Id] = store;
        _relationshipStoreList.Add(store);
        return store;
    }

    internal RelationshipStore<T> GetRelationshipStore<T>()
        where T : unmanaged
    {
        return (RelationshipStore<T>)GetRelationshipStore(ComponentType.Of<T>());
    }

    internal SingletonStore GetSingletonStore(ComponentType type)
    {
        if (type.Id >= _singletonStores.Length)
        {
            Array.Resize(ref _singletonStores, Math.Max(_singletonStores.Length * 2, type.Id + 1));
        }

        return _singletonStores[type.Id] ??= type.CreateSingletonStore!(type);
    }

    internal SingletonStore<T> GetSingletonStore<T>()
        where T : unmanaged
    {
        return (SingletonStore<T>)GetSingletonStore(ComponentType.Of<T>());
    }

    internal bool IsAliveNow(Entity entity)
    {
        return IsAlive(entity);
    }

    internal unsafe ref T GetUnchecked<T>(Entity entity)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        if (type.Storage == ComponentStorage.Sparse)
        {
            return ref GetSparseStore<T>().Find(entity.Index);
        }

        if (!IsAlive(entity))
        {
            return ref Unsafe.NullRef<T>();
        }

        ref var record = ref _records[entity.Index];
        var column = TableOf(record).FindColumn(type.Id);
        return ref column < 0 ? ref Unsafe.NullRef<T>() : ref Unsafe.AsRef<T>(TableOf(record).GetComponent(record.Row, column));
    }

    private Table TableOf(in EntityRecord record)
    {
        return _tables[record.TableId - 1];
    }

    private bool GrowRecords()
    {
        var more = _recordCapacity < MaximumRecordCount ? _allocator.Reallocate(_recordBlock, _recordCapacity * 2 * sizeof(EntityRecord), sizeof(long)) : default;
        if (more.IsEmpty)
        {
            Checks.Fail(_logger, $"The world has room for {_recordCapacity} entities, and couldn't make more.");
            return false;
        }

        _recordBlock = more;
        _records = (EntityRecord*)more.Address;
        _recordCapacity *= 2;
        return true;
    }

    private Entity CreateIn(Table table)
    {
        int index;
        if (_freeCount > 0)
        {
            index = _freeIndices[--_freeCount];
        }
        else
        {
            if (_recordCount == _recordCapacity && !GrowRecords())
            {
                return default;
            }

            index = _recordCount++;
            _records[index].Version = 1;
        }

        ref var record = ref _records[index];
        var entity = new Entity(index, record.Version);
        record.TableId = table.Index + 1;
        record.Row = table.Add(entity, NextChangeTick());
        record.Depth = 0;
        record.FirstChild = NoIndex;
        record.LastChild = NoIndex;
        record.NextSibling = NoIndex;
        record.PreviousSibling = NoIndex;
        record.ChildCount = 0;
        EntityCount++;
        return entity;
    }

    private void DestroyNow(Entity entity)
    {
        if (!IsAlive(entity))
        {
            return;
        }

        DestroyChildren(entity);
        RemoveFromParent(entity);

        foreach (var store in _relationshipStoreList)
        {
            store.RemoveSource(entity);
            if (store.GetSources(entity.Index).IsEmpty)
            {
                continue;
            }

            var sources = default(PooledList<Entity>);
            foreach (var source in store.GetSources(entity.Index))
            {
                sources.Add(source);
            }

            foreach (var source in sources.AsSpan())
            {
                if (store.Type.IsDestroyedWithTarget)
                {
                    DestroyNow(source);
                }
                else
                {
                    _ = store.Remove(source, entity);
                }
            }

            sources.Clear();
        }

        foreach (var store in _sparseStoreList)
        {
            _ = store.Remove(entity.Index);
        }

        ref var record = ref _records[entity.Index];
        RemoveRow(TableOf(record), record.Row, NextChangeTick());
        record.TableId = 0;
        record.Row = 0;
        record.Depth = 0;
        record.Version = record.Version == int.MaxValue ? 1 : record.Version + 1;
        if (_freeCount == _freeIndices.Length)
        {
            Array.Resize(ref _freeIndices, _freeIndices.Length * 2);
        }

        _freeIndices[_freeCount++] = entity.Index;
        EntityCount--;
    }

    private Table WithTableComponent<T>(Table table)
        where T : unmanaged
    {
        var type = ComponentType.Of<T>();
        return type.Storage == ComponentStorage.Table && !type.IsParent ? GetTableWith(table, type.Id) : table;
    }

    private Table GetTableWith(Table table, int componentId)
    {
        if (table.Has(componentId))
        {
            return table;
        }

        if (table.FindWith(componentId) is { } with)
        {
            return with;
        }

        var companion = ComponentType.Get(componentId).Companion;
        var isAddingCompanion = companion != null && !table.Has(companion.Id);
        var ids = new int[table.ComponentIds.Length + (isAddingCompanion ? 2 : 1)];
        table.ComponentIds.CopyTo(ids, 0);
        ids[table.ComponentIds.Length] = componentId;
        if (isAddingCompanion)
        {
            ids[^1] = companion!.Id;
        }

        Array.Sort(ids);
        with = FindOrAddTable(ids);
        table.AddEdges(componentId, with);
        return with;
    }

    private Table GetTableWithout(Table table, int componentId)
    {
        if (!table.Has(componentId))
        {
            return table;
        }

        if (table.FindWithout(componentId) is { } without)
        {
            return without;
        }

        var companionId = ComponentType.Get(componentId).Companion?.Id ?? NoIndex;
        var isRemovingCompanion = companionId != NoIndex && table.Has(companionId);
        var ids = new int[table.ComponentIds.Length - (isRemovingCompanion ? 2 : 1)];
        var count = 0;
        foreach (var id in table.ComponentIds)
        {
            if (id != componentId && id != companionId)
            {
                ids[count++] = id;
            }
        }

        without = FindOrAddTable(ids);
        without.AddEdges(componentId, table);
        return without;
    }

    private Table FindOrAddTable(int[] componentIds)
    {
        return _tablesByKey.TryGetValue(new TableKey(componentIds), out var table) ? table : AddTable(componentIds);
    }

    private Table AddTable(int[] componentIds)
    {
        var table = new Table(_tables.Count, componentIds, _memory);
        if (Checks.IsEnabled && table.RowsPerChunk == 0)
        {
            Checks.Fail(_logger, $"An entity's components take {table.RowSize} bytes together, and they can't take more than {MemoryChunk.Size - 8}.");
        }

        _tables.Add(table);
        _tablesByKey[new TableKey(componentIds)] = table;
        MatchQueries(table);
        return table;
    }

    private void MoveTo(Entity entity, Table to)
    {
        ref var record = ref _records[entity.Index];
        var from = TableOf(record);
        if (from == to)
        {
            return;
        }

        var tick = NextChangeTick();
        var row = record.Row;
        var toRow = to.Add(entity, tick);
        from.CopyRowTo(row, to, toRow);
        RemoveRow(from, row, tick);
        record.TableId = to.Index + 1;
        record.Row = toRow;
        if (record.FirstChild != NoIndex && !HasSameWorldTransforms(from, to))
        {
            MarkParentChanged(record.FirstChild, tick);
        }
    }

    private void RemoveRow(
        Table table,
        int row,
        long changeTick)
    {
        var moved = table.RemoveSwap(row, changeTick);
        if (moved.IsValid)
        {
            _records[moved.Index].Row = row;
        }
    }

    private void MarkChanged(Entity entity, ComponentType type)
    {
        if (type.Storage != ComponentStorage.Table)
        {
            return;
        }

        ref var record = ref _records[entity.Index];
        var column = TableOf(record).FindColumn(type.Id);
        if (column >= 0)
        {
            TableOf(record).SetChangeTickOfRow(record.Row, column, NextChangeTick());
        }
    }

    private bool BeginStructuralChange(string function)
    {
        if (!CheckUsable(function))
        {
            return false;
        }

        if (Checks.IsEnabled && _iterationDepth > 0)
        {
            Checks.Fail(_logger, $"{function} changes which entities and components there are, so it can't run while World.Run goes through them. Use the system's WorldChanges instead.");
            return false;
        }

        Sync();
        return true;
    }

    private bool CheckUsable(string function)
    {
        if (_isDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail(_logger, $"{function} can't use the world after it was disposed, at the application's end.");
            }

            return false;
        }

        if (!Checks.IsEnabled || _jobs.IsOnMainThread)
        {
            return true;
        }

        Checks.Fail(_logger, $"{function} is for the main thread, the one that runs the application, and not for jobs. A job reads components through its system's Execute or through Components, and changes entities through WorldChanges.");
        return false;
    }

    private bool CheckAlive(Entity entity, string function)
    {
        if (IsAlive(entity))
        {
            return true;
        }

        if (Checks.IsEnabled)
        {
            var reason = entity.IsValid ? "was destroyed" : "isn't an entity";
            Checks.Fail(_logger, $"{function} needs an entity that's alive, and {entity} {reason}.");
        }

        return false;
    }

    private void WaitToRead(JobDataUse use)
    {
        _jobs.WaitForUse(use, isWrite: false);
    }

    private void WaitToWrite(JobDataUse use)
    {
        _jobs.WaitForUse(use, isWrite: true);
    }

    private struct EntityRecord
    {
        public int Version;
        public int TableId;
        public int Row;
        public int Depth;
        public int FirstChild;
        public int LastChild;
        public int NextSibling;
        public int PreviousSibling;
        public int ChildCount;
    }

    private readonly struct TableKey : IEquatable<TableKey>
    {
        private readonly int[] _componentIds;
        private readonly int _hashCode;

        public TableKey(int[] componentIds)
        {
            _componentIds = componentIds;
            var hash = default(HashCode);
            foreach (var id in componentIds)
            {
                hash.Add(id);
            }

            _hashCode = hash.ToHashCode();
        }

        public bool Equals(TableKey other)
        {
            return _componentIds.AsSpan().SequenceEqual(other._componentIds);
        }

        public override bool Equals(object? obj)
        {
            return obj is TableKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return _hashCode;
        }
    }
}
