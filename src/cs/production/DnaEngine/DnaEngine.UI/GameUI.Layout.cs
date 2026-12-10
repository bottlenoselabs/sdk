// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.UI;

public sealed partial class GameUI
{
    private readonly List<GpuText> _texts = [];
    private readonly List<UIPanel> _panels = [];
    private readonly List<UIBox> _boxes = [];
    private readonly List<UITextItem> _textItems = [];
    private readonly List<Child> _children = [];
    private Container[] _containers = new Container[16];
    private Container _noContainer;
    private int _containerCount;
    private int _usedTextCount;
    private int _panelId;

    private enum ContainerKind
    {
        Panel,
        Column,
        Row,
        Grid,
        Box,
        Button
    }

    private ref Container Current
    {
        get
        {
            if (_containerCount == 0)
            {
                if (Checks.IsEnabled)
                {
                    Checks.Fail("GameUI lays out what's in a panel, and no panel was begun: call BeginPanel first.");
                }

                _noContainer = default;
                return ref _noContainer;
            }

            return ref _containers[_containerCount - 1];
        }
    }

    public void BeginPanel(
        int id,
        in UIPlacement placement,
        Vector2 size,
        UIBoxStyle? style = null,
        float opacity = 1)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("GameUI.BeginPanel is for a UI that isn't disposed, and this one was disposed.");
            return;
        }

        if (!_isFrameBegun || _containerCount > 0)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail(_isFrameBegun ? "GameUI.BeginPanel begins a panel after the previous one ended: call EndPanel first." : "GameUI.BeginPanel begins a panel in a frame: call BeginFrame first.");
            }

            return;
        }

        _panelId = id;
        _panels.Add(new UIPanel
        {
            Id = id,
            Placement = placement,
            Size = size,
            Opacity = Math.Clamp(opacity, 0, 1),
            FirstBox = _boxes.Count,
            FirstTextItem = _textItems.Count
        });
        Push(ContainerKind.Panel, size, Style.Padding, Style.Spacing, style ?? Style.Panel, UIAlignment.Start);
    }

    public void EndPanel()
    {
        Pop(ContainerKind.Panel);
        var panels = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_panels);
        ref var panel = ref panels[^1];
        panel.BoxCount = _boxes.Count - panel.FirstBox;
        panel.TextItemCount = _textItems.Count - panel.FirstTextItem;
    }

    public void BeginColumn(float? spacing = null, UIAlignment alignment = UIAlignment.Start)
    {
        Push(ContainerKind.Column, Vector2.Zero, 0, spacing ?? Style.Spacing, null, alignment);
    }

    public void EndColumn()
    {
        Pop(ContainerKind.Column);
    }

    public void BeginRow(float? spacing = null, UIAlignment alignment = UIAlignment.Start)
    {
        Push(ContainerKind.Row, Vector2.Zero, 0, spacing ?? Style.Spacing, null, alignment);
    }

    public void EndRow()
    {
        Pop(ContainerKind.Row);
    }

    public void BeginGrid(
        int columns,
        Vector2 cellSize,
        float? spacing = null)
    {
        if (Checks.IsEnabled && columns <= 0)
        {
            Checks.Fail($"GameUI.BeginGrid lays out at least 1 column, not {columns}.");
        }

        columns = Math.Max(columns, 1);
        Push(ContainerKind.Grid, Vector2.Zero, 0, spacing ?? Style.Spacing, null, UIAlignment.Start);
        ref var grid = ref Current;
        grid.Columns = columns;
        grid.CellSize = cellSize;
    }

    public void EndGrid()
    {
        Pop(ContainerKind.Grid);
    }

    public void BeginBox(
        Vector2 size = default,
        UIBoxStyle? style = null,
        float? padding = null,
        UIAlignment alignment = UIAlignment.Center)
    {
        Push(ContainerKind.Box, size, padding ?? Style.Padding, Style.Spacing, style ?? Style.Box, alignment);
    }

    public void EndBox()
    {
        Pop(ContainerKind.Box);
    }

    public void PlaceNextAt(Vector2 position)
    {
        ref var container = ref Current;
        container.HasNextPosition = true;
        container.NextPosition = position;
    }

    public void Text(
        ReadOnlySpan<char> value,
        float? size = null,
        Rgba32F? color = null)
    {
        if (!NextText(size).TryGetValue(out var text))
        {
            return;
        }

        text.SetString(value);
        AddText(text, color);
    }

    public void Text(
        ref DefaultInterpolatedStringHandler value,
        float? size = null,
        Rgba32F? color = null)
    {
        if (!NextText(size).TryGetValue(out var text))
        {
            return;
        }

        text.SetString(ref value);
        AddText(text, color);
    }

    public void Text(GpuText text, Rgba32F? color = null)
    {
        _ = Current;
        AddText(text, color);
    }

    public void Box(Vector2 size, UIBoxStyle? style = null)
    {
        var position = Place(size);
        AddBox(position, size, style ?? Style.Box, null);
    }

    public void Image(
        GpuTexture texture,
        Vector2 size,
        Rgba32F? tint = null)
    {
        var position = Place(size);
        AddBox(position, size, new UIBoxStyle(tint ?? Rgba32F.White), texture);
    }

    public void Image(
        GpuTexture texture,
        Vector2 size,
        UIBoxStyle style)
    {
        var position = Place(size);
        AddBox(position, size, style, texture);
    }

    public void ProgressBar(
        float fraction,
        Vector2 size,
        UIBoxStyle? fill = null,
        UIBoxStyle? background = null)
    {
        var position = Place(size);
        AddBox(position, size, background ?? Style.Bar, null);
        var fullSize = size with { X = size.X * Math.Clamp(fraction, 0, 1) };
        if (fullSize.X > 0)
        {
            AddBox(position, fullSize, fill ?? Style.BarFill, null);
        }
    }

    public void Space(Vector2 size)
    {
        Place(size);
    }

    public void Line(
        Vector2 from,
        Vector2 to,
        float width,
        Rgba32F color,
        float glow = 0)
    {
        ref var container = ref Current;
        var fromToTo = to - from;
        var length = fromToTo.Length();
        var direction = length > 0 ? fromToTo / length : Vector2.UnitX;
        var center = container.ContentOrigin + ((from + to) / 2);
        var halfSize = new Vector2(length, width) / 2;
        _boxes.Add(new UIBox(center, halfSize, direction, new UIBoxStyle(color) { Glow = glow }, null));
    }

    private void Push(
        ContainerKind kind,
        Vector2 fixedSize,
        float padding,
        float spacing,
        UIBoxStyle? background,
        UIAlignment alignment)
    {
        var start = _containerCount == 0 ? Vector2.Zero : PeekPosition();
        var backgroundBox = -1;
        if (background is { } backgroundStyle)
        {
            backgroundBox = _boxes.Count;
            _boxes.Add(new UIBox(start, Vector2.Zero, Vector2.UnitX, backgroundStyle, null));
        }

        if (_containerCount == _containers.Length)
        {
            Array.Resize(ref _containers, _containers.Length * 2);
        }

        _containers[_containerCount++] = new Container
        {
            Kind = kind,
            Start = start,
            FixedSize = fixedSize,
            Padding = padding,
            Spacing = spacing,
            ContentOrigin = start + new Vector2(padding),
            Alignment = alignment,
            BackgroundBox = backgroundBox,
            FirstChild = _children.Count,
            FirstBox = _boxes.Count,
            FirstTextItem = _textItems.Count,
            FirstFocusable = _focusables.Count
        };
    }

    private (Vector2 Position, Vector2 Size) Pop(ContainerKind kind)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail($"GameUI.End{kind} is for a UI that isn't disposed, and this one was disposed.");
            return default;
        }

        if (_containerCount == 0 || _containers[_containerCount - 1].Kind != kind)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail($"GameUI.End{kind} ends a {kind} that was begun, and what's in it has to end first.");
            }

            return default;
        }

        var depth = _containerCount;
        ref var container = ref _containers[--_containerCount];
        var paddings = new Vector2(container.Padding * 2);
        var innerSize = new Vector2(
            container.FixedSize.X > 0 ? container.FixedSize.X - paddings.X : container.ContentSize.X,
            container.FixedSize.Y > 0 ? container.FixedSize.Y - paddings.Y : container.ContentSize.Y);
        AlignChildren(ref container, depth, innerSize);

        var size = innerSize + paddings;
        var isCenteringContent = kind is ContainerKind.Box or ContainerKind.Button && container.Alignment == UIAlignment.Center;
        var spaceAroundContent = Vector2.Max(innerSize - container.ContentSize, Vector2.Zero);
        var centering = isCenteringContent ? spaceAroundContent / 2 : Vector2.Zero;

        var start = container.Start;
        var firstBox = container.BackgroundBox >= 0 ? container.BackgroundBox : container.FirstBox;
        var first = new ContentIndices(firstBox, container.FirstTextItem, container.FirstFocusable);
        var position = _containerCount == 0 ? start : Advance(start, size, first);
        MoveContent(new ContentIndices(container.FirstBox, container.FirstTextItem, container.FirstFocusable), End, position - start + centering);
        if (container.BackgroundBox >= 0)
        {
            var halfSize = size / 2;
            _boxes[container.BackgroundBox] = _boxes[container.BackgroundBox] with { Center = position + halfSize, HalfSize = halfSize };
        }

        return (position, size);
    }

    private void AlignChildren(
        ref Container container,
        int depth,
        Vector2 innerSize)
    {
        if (container.Alignment == UIAlignment.Start || container.Kind is ContainerKind.Grid or ContainerKind.Panel)
        {
            return;
        }

        var isRow = container.Kind == ContainerKind.Row;
        var alignment = container.Alignment == UIAlignment.Center ? 0.5f : 1;
        var children = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_children);
        for (var i = container.FirstChild; i < children.Length; i++)
        {
            var child = children[i];
            if (child.Depth != depth || child.IsPlaced)
            {
                continue;
            }

            var nextSibling = FindNextSibling(children, i, depth);
            var end = nextSibling < 0 ? End : children[nextSibling].First;
            var space = isRow ? innerSize.Y - child.Size.Y : innerSize.X - child.Size.X;
            var offset = isRow ? new Vector2(0, space * alignment) : new Vector2(space * alignment, 0);
            MoveContent(child.First, end, offset);
        }

        if (isRow)
        {
            container.ContentSize.Y = innerSize.Y;
        }
        else
        {
            container.ContentSize.X = innerSize.X;
        }
    }

    private static int FindNextSibling(
        ReadOnlySpan<Child> children,
        int index,
        int depth)
    {
        for (var i = index + 1; i < children.Length; i++)
        {
            if (children[i].Depth == depth)
            {
                return i;
            }
        }

        return -1;
    }

    private ContentIndices End => new(_boxes.Count, _textItems.Count, _focusables.Count);

    private void MoveContent(
        ContentIndices first,
        ContentIndices end,
        Vector2 offset)
    {
        if (offset == Vector2.Zero)
        {
            return;
        }

        var boxes = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_boxes);
        for (var i = first.Box; i < end.Box; i++)
        {
            boxes[i].Center += offset;
        }

        var textItems = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_textItems);
        for (var i = first.TextItem; i < end.TextItem; i++)
        {
            textItems[i].Position += offset;
        }

        var focusables = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_focusables);
        for (var i = first.Focusable; i < end.Focusable; i++)
        {
            focusables[i].Position += offset;
        }
    }

    private Vector2 PeekPosition()
    {
        ref var container = ref Current;
        if (container.HasNextPosition)
        {
            return container.ContentOrigin + container.NextPosition;
        }

        switch (container.Kind)
        {
            case ContainerKind.Row:
                return container.ContentOrigin + new Vector2(container.Cursor.X, 0);
            case ContainerKind.Grid:
                var column = container.ItemCount % container.Columns;
                var row = container.ItemCount / container.Columns;
                var cellStep = container.CellSize + new Vector2(container.Spacing);
                return container.ContentOrigin + (new Vector2(column, row) * cellStep);
            case ContainerKind.Panel:
            case ContainerKind.Column:
            case ContainerKind.Box:
            case ContainerKind.Button:
            default:
                return container.ContentOrigin + new Vector2(0, container.Cursor.Y);
        }
    }

    private Vector2 Advance(
        Vector2 start,
        Vector2 size,
        ContentIndices first)
    {
        ref var container = ref Current;
        var position = start;
        var takenSize = size;
        var isPlaced = container.HasNextPosition;
        if (isPlaced)
        {
            container.HasNextPosition = false;
        }
        else
        {
            switch (container.Kind)
            {
                case ContainerKind.Row:
                    container.Cursor.X += size.X + container.Spacing;
                    break;
                case ContainerKind.Grid:
                    var spaceInCell = Vector2.Max(container.CellSize - size, Vector2.Zero);
                    position = start + (spaceInCell / 2);
                    takenSize = Vector2.Max(size, container.CellSize);
                    container.ItemCount++;
                    break;
                case ContainerKind.Panel:
                case ContainerKind.Column:
                case ContainerKind.Box:
                case ContainerKind.Button:
                default:
                    container.Cursor.Y += size.Y + container.Spacing;
                    break;
            }
        }

        var end = start - container.ContentOrigin + takenSize;
        container.ContentSize = Vector2.Max(container.ContentSize, end);
        _children.Add(new Child(_containerCount, isPlaced, first, size));
        return position;
    }

    private Vector2 Place(Vector2 size)
    {
        return Advance(PeekPosition(), size, End);
    }

    private void AddBox(
        Vector2 position,
        Vector2 size,
        UIBoxStyle style,
        GpuTexture? texture)
    {
        var halfSize = size / 2;
        _boxes.Add(new UIBox(position + halfSize, halfSize, Vector2.UnitX, style, texture));
    }

    private Result<GpuText> NextText(float? size)
    {
        _ = Current;
        if (_usedTextCount == _texts.Count)
        {
            var createdResult = _font.CreateText();
            if (!createdResult.TryGetValue(out var created))
            {
                return createdResult.Error;
            }

            _texts.Add(created);
        }

        var text = _texts[_usedTextCount++];
        text.Size = size ?? Style.TextSize;
        return text;
    }

    private void AddText(GpuText text, Rgba32F? color)
    {
        var position = Place(new Vector2(text.Width, text.Height));
        _textItems.Add(new UITextItem(text, position, color ?? Style.TextColor));
    }

    private struct Container
    {
        public ContainerKind Kind;
        public UIAlignment Alignment;

        public Vector2 Start;
        public Vector2 ContentOrigin;

        public Vector2 FixedSize;
        public float Padding;
        public float Spacing;

        public Vector2 Cursor;
        public Vector2 ContentSize;
        public int ItemCount;
        public int Columns;
        public Vector2 CellSize;

        public bool HasNextPosition;
        public Vector2 NextPosition;

        public int BackgroundBox;
        public int FirstChild;
        public int FirstBox;
        public int FirstTextItem;
        public int FirstFocusable;

        public int ButtonId;
    }

    private struct UIPanel
    {
        public int Id;
        public UIPlacement Placement;
        public Vector2 Size;
        public float Opacity;
        public int FirstBox;
        public int BoxCount;
        public int FirstTextItem;
        public int TextItemCount;
        public int FirstBatch;
        public int BatchCount;
        public int FirstText;
        public int TextCount;
    }

    private record struct UIBox(
        Vector2 Center,
        Vector2 HalfSize,
        Vector2 Direction,
        UIBoxStyle Style,
        GpuTexture? Texture);

    private readonly record struct ContentIndices(
        int Box,
        int TextItem,
        int Focusable);

    private readonly record struct Child(
        int Depth,
        bool IsPlaced,
        ContentIndices First,
        Vector2 Size);

    private record struct UITextItem(
        GpuText Text,
        Vector2 Position,
        Rgba32F Color);
}
