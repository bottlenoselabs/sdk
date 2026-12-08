// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.UI;

// Panels, and the containers in them that lay out what's in them. Each container is begun where its parent would put what's next, and
// ended when its size is known: then it moves what's in it to where its parent puts it, such as the middle of a grid's cell
public sealed partial class GameUI
{
    private readonly List<GpuText> _texts = [];
    private readonly List<UIPanel> _panels = [];
    private readonly List<UIBox> _boxes = [];
    private readonly List<UITextItem> _textItems = [];
    private readonly List<Child> _children = [];
    private Container[] _containers = new Container[16];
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
                throw new InvalidOperationException("Begin a panel first.");
            }

            return ref _containers[_containerCount - 1];
        }
    }

    /// <summary>
    ///     Begins a panel: a box with what's in it in a column, until <see cref="EndPanel" />.
    /// </summary>
    /// <param name="id">The panel's ID, the same each frame and different from the other panels'. Its buttons' IDs are only its own.</param>
    /// <param name="placement">Where the panel is: on the screen or in a 3D world.</param>
    /// <param name="size">The panel's width and height, in its units.</param>
    /// <param name="style">How the panel looks, if not as <see cref="UIStyle.Panel" />: transparent for none.</param>
    /// <param name="opacity">
    ///     How opaque the panel and what's in it are, from 0 to 1: lower to fade it out, such as a HUD that's only shown when what it says
    ///     changes. A panel that's faded out still has buttons that can be pressed: don't describe it then.
    /// </param>
    /// <exception cref="InvalidOperationException">The previous panel wasn't ended, or the frame wasn't begun.</exception>
    public void BeginPanel(
        int id,
        in UIPlacement placement,
        Vector2 size,
        UIBoxStyle? style = null,
        float opacity = 1)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (!_isFrameBegun)
        {
            throw new InvalidOperationException("Call BeginFrame first.");
        }

        if (_containerCount > 0)
        {
            throw new InvalidOperationException("End the previous panel first.");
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

    /// <summary>
    ///     Ends the panel that <see cref="BeginPanel" /> began.
    /// </summary>
    public void EndPanel()
    {
        Pop(ContainerKind.Panel);
        var panels = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_panels);
        ref var panel = ref panels[^1];
        panel.BoxCount = _boxes.Count - panel.FirstBox;
        panel.TextItemCount = _textItems.Count - panel.FirstTextItem;
    }

    /// <summary>
    ///     Begins a column: what's in it is under each other, until <see cref="EndColumn" />.
    /// </summary>
    /// <param name="spacing">The space between what's in it, if not <see cref="UIStyle.Spacing" />.</param>
    /// <param name="alignment">Where what's in it is across it, when it's narrower than the column.</param>
    public void BeginColumn(float? spacing = null, UIAlignment alignment = UIAlignment.Start)
    {
        Push(ContainerKind.Column, Vector2.Zero, 0, spacing ?? Style.Spacing, null, alignment);
    }

    /// <summary>
    ///     Ends the column that <see cref="BeginColumn" /> began.
    /// </summary>
    public void EndColumn()
    {
        Pop(ContainerKind.Column);
    }

    /// <summary>
    ///     Begins a row: what's in it is next to each other, from left to right, until <see cref="EndRow" />.
    /// </summary>
    /// <param name="spacing">The space between what's in it, if not <see cref="UIStyle.Spacing" />.</param>
    /// <param name="alignment">Where what's in it is up and down it, when it's shorter than the row.</param>
    public void BeginRow(float? spacing = null, UIAlignment alignment = UIAlignment.Start)
    {
        Push(ContainerKind.Row, Vector2.Zero, 0, spacing ?? Style.Spacing, null, alignment);
    }

    /// <summary>
    ///     Ends the row that <see cref="BeginRow" /> began.
    /// </summary>
    public void EndRow()
    {
        Pop(ContainerKind.Row);
    }

    /// <summary>
    ///     Begins a grid: what's in it is in cells of the same size, in the middle of each, from left to right and then down, until
    ///     <see cref="EndGrid" />.
    /// </summary>
    /// <param name="columns">How many cells there are across.</param>
    /// <param name="cellSize">The width and height of each cell.</param>
    /// <param name="spacing">The space between cells, if not <see cref="UIStyle.Spacing" />.</param>
    public void BeginGrid(
        int columns,
        Vector2 cellSize,
        float? spacing = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        Push(ContainerKind.Grid, Vector2.Zero, 0, spacing ?? Style.Spacing, null, UIAlignment.Start);
        ref var grid = ref Current;
        grid.Columns = columns;
        grid.CellSize = cellSize;
    }

    /// <summary>
    ///     Ends the grid that <see cref="BeginGrid" /> began.
    /// </summary>
    public void EndGrid()
    {
        Pop(ContainerKind.Grid);
    }

    /// <summary>
    ///     Begins a box with what's in it in a column, until <see cref="EndBox" />.
    /// </summary>
    /// <param name="size">The box's width and height. 0 for either fits what's in it, with padding.</param>
    /// <param name="style">How the box looks, if not as <see cref="UIStyle.Box" />.</param>
    /// <param name="padding">The space between the box's edge and what's in it, if not <see cref="UIStyle.Padding" />.</param>
    /// <param name="alignment">
    ///     Where what's in it is: in the middle, the default, across it and up and down it; or at the top, across it as this says.
    /// </param>
    public void BeginBox(
        Vector2 size = default,
        UIBoxStyle? style = null,
        float? padding = null,
        UIAlignment alignment = UIAlignment.Center)
    {
        Push(ContainerKind.Box, size, padding ?? Style.Padding, Style.Spacing, style ?? Style.Box, alignment);
    }

    /// <summary>
    ///     Ends the box that <see cref="BeginBox" /> began.
    /// </summary>
    public void EndBox()
    {
        Pop(ContainerKind.Box);
    }

    /// <summary>
    ///     Puts what's next at a position, instead of where the row, column or grid would put it, without moving what's after it: for
    ///     example, the skills of a tree, or a marker on a map.
    /// </summary>
    /// <param name="position">Where its top left corner is, from where the container puts what's in it.</param>
    public void PlaceNextAt(Vector2 position)
    {
        ref var container = ref Current;
        container.HasNextPosition = true;
        container.NextPosition = position;
    }

    /// <summary>
    ///     Adds a text.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="size">Its size, if not <see cref="UIStyle.TextSize" />.</param>
    /// <param name="color">Its color, if not <see cref="UIStyle.TextColor" />.</param>
    public void Text(
        ReadOnlySpan<char> value,
        float? size = null,
        Rgba32F? color = null)
    {
        var text = NextText(size);
        text.SetString(value);
        AddText(text, color);
    }

    /// <summary>
    ///     Adds a text made from values, without making a string, such as <c>$"Health: {health}"</c>.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="size">Its size, if not <see cref="UIStyle.TextSize" />.</param>
    /// <param name="color">Its color, if not <see cref="UIStyle.TextColor" />.</param>
    public void Text(
        ref DefaultInterpolatedStringHandler value,
        float? size = null,
        Rgba32F? color = null)
    {
        var text = NextText(size);
        text.SetString(ref value);
        AddText(text, color);
    }

    /// <summary>
    ///     Adds a text that's kept from frame to frame, such as one that wraps, whose height is needed before it's added. It's drawn in its
    ///     own size, and stays the caller's to dispose of.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="color">Its color, if not <see cref="UIStyle.TextColor" />.</param>
    public void Text(GpuText text, Rgba32F? color = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        _ = Current;
        AddText(text, color);
    }

    /// <summary>
    ///     Adds a box with nothing in it, such as a line between parts of a panel, or a circle when its corners' radius is half its size.
    /// </summary>
    /// <param name="size">The box's width and height.</param>
    /// <param name="style">How the box looks, if not as <see cref="UIStyle.Box" />.</param>
    public void Box(Vector2 size, UIBoxStyle? style = null)
    {
        var position = Place(size);
        AddBox(position, size, style ?? Style.Box, null);
    }

    /// <summary>
    ///     Adds an image, such as an icon.
    /// </summary>
    /// <param name="texture">
    ///     The image's texture. In an sRGB format, such as <see cref="GpuTextureFormat.R8G8B8A8_UNORM_SRGB" />, if the window's is.
    /// </param>
    /// <param name="size">The width and height to draw it at.</param>
    /// <param name="tint">The color its pixels are multiplied by: white, the default, keeps them as they are.</param>
    public void Image(
        GpuTexture texture,
        Vector2 size,
        Rgba32F? tint = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        var position = Place(size);
        AddBox(position, size, new UIBoxStyle(tint ?? Rgba32F.White), texture);
    }

    /// <summary>
    ///     Adds a box with an image, with the box's style, such as an icon with rounded corners and a border.
    /// </summary>
    /// <param name="texture">The image's texture.</param>
    /// <param name="size">The width and height to draw it at.</param>
    /// <param name="style">How the box looks: its fill is the image's tint.</param>
    public void Image(
        GpuTexture texture,
        Vector2 size,
        UIBoxStyle style)
    {
        ArgumentNullException.ThrowIfNull(texture);
        var position = Place(size);
        AddBox(position, size, style, texture);
    }

    /// <summary>
    ///     Adds a progress bar, such as a health bar.
    /// </summary>
    /// <param name="fraction">How full it is, from 0 to 1.</param>
    /// <param name="size">The bar's width and height.</param>
    /// <param name="fill">How the full part looks, if not as <see cref="UIStyle.BarFill" />.</param>
    /// <param name="background">How the empty part looks, if not as <see cref="UIStyle.Bar" />.</param>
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

    /// <summary>
    ///     Adds nothing, to leave a space.
    /// </summary>
    /// <param name="size">The space's width and height.</param>
    public void Space(Vector2 size)
    {
        Place(size);
    }

    /// <summary>
    ///     Adds a line, such as one between the skills of a tree, without moving what's after it.
    /// </summary>
    /// <param name="from">Where it starts, from where the container puts what's in it.</param>
    /// <param name="to">Where it ends.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="color">Its color.</param>
    /// <param name="glow">How far it glows out of its edge.</param>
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
            // Where it is is known when the container ends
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

    // Ends a container, and gives where its parent put it and its size
    private (Vector2 Position, Vector2 Size) Pop(ContainerKind kind)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (_containerCount == 0 || _containers[_containerCount - 1].Kind != kind)
        {
            throw new InvalidOperationException($"No {kind} was begun to end: end what's in it first.");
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

    // Moves each of what's directly in a column or row across it, as its alignment says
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

        // It's as wide, or as tall, as what it's aligned in now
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

    // Where the container would put what's next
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

    // Puts what began at the start, and is now this size, in the container; and gives where it is. What it drew starts at the indices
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

    // Puts what's next, which is drawn after this, in the container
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

    // The texts are made once and reused in the same order each frame, so a frame makes no garbage
    private GpuText NextText(float? size)
    {
        _ = Current;
        if (_usedTextCount == _texts.Count)
        {
            _texts.Add(_font.CreateText());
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

    // A panel, row, column, grid, box or button that's begun. Positions are in the panel's units
    private struct Container
    {
        public ContainerKind Kind;
        public UIAlignment Alignment;

        // Where it began, and where what's in it starts, after the padding
        public Vector2 Start;
        public Vector2 ContentOrigin;

        // 0 for either fits what's in it
        public Vector2 FixedSize;
        public float Padding;
        public float Spacing;

        // How far a row or column has gone, how much of the content origin's right and bottom is taken, and how many cells a grid has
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

    // What's in a panel, and, once uploaded, where its vertices and texts are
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

    // A box, or a line, which is a turned box. Direction is where the box's x points
    private record struct UIBox(
        Vector2 Center,
        Vector2 HalfSize,
        Vector2 Direction,
        UIBoxStyle Style,
        GpuTexture? Texture);

    // Where what a container has drawn starts, in each list
    private readonly record struct ContentIndices(
        int Box,
        int TextItem,
        int Focusable);

    // What's directly in a container, at this depth of containers: a container's whole content, or one box, image or text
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
