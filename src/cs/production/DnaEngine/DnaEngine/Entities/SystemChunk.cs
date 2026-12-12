// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly unsafe ref struct SystemChunk
{
    private readonly World _world;
    private readonly Table _table;
    private readonly int _chunk;
    private readonly int[] _columns;
    private readonly WorldChangeBuffer? _changes;

    internal SystemChunk(
        World world,
        SystemQueryTable queryTable,
        int chunk,
        WorldChangeBuffer? changes,
        long changeTick,
        long changedSince)
    {
        _world = world;
        _table = queryTable.Table;
        _chunk = chunk;
        _columns = queryTable.Columns;
        _changes = changes;
        ChangeTick = changeTick;
        ChangedSince = changedSince;
        Count = queryTable.Table.GetChunkRowCount(chunk);
    }

    public int Count { get; }

    public ReadOnlySpan<Entity> Entities => new(_table.GetEntities(_chunk), Count);

    public WorldChanges Changes => new(_changes);

    internal World World => _world;

    internal long ChangeTick { get; }

    internal long ChangedSince { get; }

    public Span<T> GetColumn<T>(int term)
        where T : unmanaged
    {
        return new Span<T>(_table.GetColumn(_chunk, _columns[term]), Count);
    }

    public ReadOnlySpan<T> GetReadOnlyColumn<T>(int term)
        where T : unmanaged
    {
        return new ReadOnlySpan<T>(_table.GetColumn(_chunk, _columns[term]), Count);
    }

    internal ReadOnlySpan<T> FindReadOnlyColumn<T>()
        where T : unmanaged
    {
        var column = _table.FindColumn(ComponentType.Of<T>().Id);
        return column < 0 ? default : new ReadOnlySpan<T>(_table.GetColumn(_chunk, column), Count);
    }

    public ref T GetSingleton<T>()
        where T : unmanaged
    {
        return ref _world.GetSingletonStore<T>().Value;
    }

    public ref T FindSparse<T>(Entity entity)
        where T : unmanaged
    {
        return ref _world.GetSparseStore<T>().Find(entity.Index);
    }

    public bool HasSparse<T>(Entity entity)
        where T : unmanaged
    {
        return _world.GetSparseStore<T>().Has(entity.Index);
    }
}
