// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed unsafe class Table
{
    private const int ColumnAlignment = 16;

    private readonly ChunkMemory _memory;
    private readonly int[] _columnByComponentId;
    private readonly Dictionary<int, Table> _withEdges = [];
    private readonly Dictionary<int, Table> _withoutEdges = [];
    private nint[] _chunks = new nint[4];
    private readonly long[] _columnChangeTicks;
    private long[] _changeTicks;

    public Table(
        int index,
        int[] componentIds,
        ChunkMemory memory)
    {
        Index = index;
        ComponentIds = componentIds;
        _memory = memory;

        var sizes = new int[componentIds.Length];
        var rowSize = sizeof(Entity);
        var maximumId = -1;
        for (var i = 0; i < componentIds.Length; i++)
        {
            sizes[i] = ComponentType.Get(componentIds[i]).Size;
            rowSize += sizes[i];
            maximumId = Math.Max(maximumId, componentIds[i]);
        }

        ColumnSizes = sizes;
        RowSize = rowSize;
        _columnChangeTicks = new long[componentIds.Length];
        _changeTicks = new long[_chunks.Length * componentIds.Length];
        _columnByComponentId = new int[maximumId + 1];
        for (var i = 0; i < componentIds.Length; i++)
        {
            _columnByComponentId[componentIds[i]] = i + 1;
        }

        ColumnOffsets = new int[componentIds.Length];
        var rowsPerChunk = ChunkMemory.ChunkSize / rowSize;
        while (rowsPerChunk > 0 && !TryLayOut(rowsPerChunk))
        {
            rowsPerChunk--;
        }

        RowsPerChunk = rowsPerChunk;
    }

    public int Index { get; }

    public int[] ComponentIds { get; }

    public int[] ColumnSizes { get; }

    public int[] ColumnOffsets { get; }

    public int RowSize { get; }

    public int RowsPerChunk { get; }

    public int Count { get; private set; }

    public int ChunkCount { get; private set; }

    public int FindColumn(int componentId)
    {
        return componentId < _columnByComponentId.Length ? _columnByComponentId[componentId] - 1 : -1;
    }

    public bool Has(int componentId)
    {
        return FindColumn(componentId) >= 0;
    }

    public int GetChunkRowCount(int chunk)
    {
        return Math.Min(RowsPerChunk, Count - (chunk * RowsPerChunk));
    }

    public Entity* GetEntities(int chunk)
    {
        return (Entity*)_chunks[chunk];
    }

    public byte* GetColumn(int chunk, int column)
    {
        return (byte*)_chunks[chunk] + ColumnOffsets[column];
    }

    public byte* GetComponent(int row, int column)
    {
        var chunk = row / RowsPerChunk;
        return GetComponent(chunk, row - (chunk * RowsPerChunk), column);
    }

    public byte* GetComponent(
        int chunk,
        int rowInChunk,
        int column)
    {
        return GetColumn(chunk, column) + ((nint)rowInChunk * ColumnSizes[column]);
    }

    public Entity GetEntity(int row)
    {
        var chunk = row / RowsPerChunk;
        return GetEntities(chunk)[row - (chunk * RowsPerChunk)];
    }

    public long GetChangeTick(int chunk, int column)
    {
        return Math.Max(_columnChangeTicks[column], _changeTicks[(chunk * ColumnSizes.Length) + column]);
    }

    public long GetColumnChangeTick(int column)
    {
        return _columnChangeTicks[column];
    }

    public void SetColumnChangeTick(int column, long tick)
    {
        _columnChangeTicks[column] = tick;
    }

    public void SetChangeTick(
        int chunk,
        int column,
        long tick)
    {
        _changeTicks[(chunk * ColumnSizes.Length) + column] = tick;
    }

    public void SetChangeTickOfRow(
        int row,
        int column,
        long tick)
    {
        SetChangeTick(row / RowsPerChunk, column, tick);
    }

    public void SetChangeTicks(int chunk, long tick)
    {
        _changeTicks.AsSpan(chunk * ColumnSizes.Length, ColumnSizes.Length).Fill(tick);
    }

    public int Add(Entity entity, long changeTick)
    {
        var row = Count;
        var chunk = row / RowsPerChunk;
        if (chunk == ChunkCount)
        {
            if (ChunkCount == _chunks.Length)
            {
                Array.Resize(ref _chunks, _chunks.Length * 2);
                Array.Resize(ref _changeTicks, _chunks.Length * ColumnSizes.Length);
            }

            _chunks[ChunkCount++] = (nint)_memory.Rent();
        }

        Count++;
        SetChangeTicks(chunk, changeTick);
        var rowInChunk = row - (chunk * RowsPerChunk);
        GetEntities(chunk)[rowInChunk] = entity;
        for (var column = 0; column < ColumnSizes.Length; column++)
        {
            var size = ColumnSizes[column];
            new Span<byte>(GetColumn(chunk, column) + ((nint)rowInChunk * size), size).Clear();
        }

        return row;
    }

    public Entity RemoveSwap(int row, long changeTick)
    {
        var last = Count - 1;
        Entity moved = default;
        if (row != last)
        {
            moved = GetEntity(last);
            CopyWithin(last, row);
            SetChangeTicks(row / RowsPerChunk, changeTick);
        }

        Count--;
        var neededChunks = (Count + RowsPerChunk - 1) / RowsPerChunk;
        while (ChunkCount > neededChunks)
        {
            _memory.Return((byte*)_chunks[--ChunkCount]);
            _chunks[ChunkCount] = 0;
        }

        return moved;
    }

    public void CopyRowTo(
        int row,
        Table to,
        int toRow)
    {
        for (var column = 0; column < ComponentIds.Length; column++)
        {
            var toColumn = to.FindColumn(ComponentIds[column]);
            if (toColumn < 0)
            {
                continue;
            }

            var size = ColumnSizes[column];
            new Span<byte>(GetComponent(row, column), size).CopyTo(new Span<byte>(to.GetComponent(toRow, toColumn), size));
        }
    }

    public Table? FindWith(int componentId)
    {
        return _withEdges.GetValueOrDefault(componentId);
    }

    public Table? FindWithout(int componentId)
    {
        return _withoutEdges.GetValueOrDefault(componentId);
    }

    public void AddEdges(int componentId, Table with)
    {
        _withEdges[componentId] = with;
        with._withoutEdges[componentId] = this;
    }

    public void ReturnChunks()
    {
        for (var i = 0; i < ChunkCount; i++)
        {
            _memory.Return((byte*)_chunks[i]);
            _chunks[i] = 0;
        }

        ChunkCount = 0;
        Count = 0;
    }

    private void CopyWithin(int fromRow, int toRow)
    {
        var fromChunk = fromRow / RowsPerChunk;
        var toChunk = toRow / RowsPerChunk;
        GetEntities(toChunk)[toRow - (toChunk * RowsPerChunk)] = GetEntities(fromChunk)[fromRow - (fromChunk * RowsPerChunk)];
        for (var column = 0; column < ColumnSizes.Length; column++)
        {
            var size = ColumnSizes[column];
            new Span<byte>(GetComponent(fromRow, column), size).CopyTo(new Span<byte>(GetComponent(toRow, column), size));
        }
    }

    private bool TryLayOut(int rowsPerChunk)
    {
        var offset = sizeof(Entity) * rowsPerChunk;
        for (var column = 0; column < ColumnSizes.Length; column++)
        {
            offset = (offset + ColumnAlignment - 1) & ~(ColumnAlignment - 1);
            ColumnOffsets[column] = offset;
            offset += ColumnSizes[column] * rowsPerChunk;
        }

        return offset <= ChunkMemory.ChunkSize;
    }
}
