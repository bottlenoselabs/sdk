// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal readonly ref struct TrueTypeOutlines
{
    private const int MaximumDepth = 16;

    private const int ArgumentsAreWords = 0x0001;
    private const int ArgumentsAreOffsets = 0x0002;
    private const int HasScale = 0x0008;
    private const int HasMoreComponents = 0x0020;
    private const int HasScalesForXAndY = 0x0040;
    private const int HasTwoByTwo = 0x0080;
    private const int UsesMyMetrics = 0x0200;
    private const int ScalesComponentOffset = 0x0800;

    private const int RepeatsFlag = 0x08;
    private const int XIsByte = 0x02;
    private const int YIsByte = 0x04;
    private const int XIsSameOrPositive = 0x10;
    private const int YIsSameOrPositive = 0x20;

    private readonly ReadOnlySpan<byte> _glyphs;
    private readonly ReadOnlySpan<byte> _locations;
    private readonly ReadOnlySpan<byte> _horizontalMetrics;
    private readonly bool _hasLongLocations;
    private readonly int _glyphCount;
    private readonly int _horizontalMetricsCount;
    private readonly long _scale;

    public TrueTypeOutlines(ReadOnlySpan<byte> font, long scale)
    {
        _glyphs = Find(font, "glyf"u8);
        _locations = Find(font, "loca"u8);
        _horizontalMetrics = Find(font, "hmtx"u8);
        _hasLongLocations = ReadInt16(Find(font, "head"u8), 50) != 0;
        _glyphCount = ReadUInt16(Find(font, "maxp"u8), 4);
        _horizontalMetricsCount = ReadUInt16(Find(font, "hhea"u8), 34);
        _scale = scale;
    }

    public bool TryMeasure(int glyph, out ControlBox box)
    {
        box = default;
        var points = new List<(long X, long Y)>();
        try
        {
            var leftPhantom = Load(glyph, points, 0);
            foreach (var (x, y) in points)
            {
                box.Include(x - leftPhantom, y);
            }

            return true;
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidDataException)
        {
            return false;
        }
    }

    private long Load(
        int glyph,
        List<(long X, long Y)> points,
        int depth)
    {
        if (glyph >= _glyphCount || depth > MaximumDepth)
        {
            throw new InvalidDataException();
        }

        var start = ReadLocation(glyph);
        var end = ReadLocation(glyph + 1);
        var leftSideBearing = ReadLeftSideBearing(glyph);
        if (end <= start)
        {
            return FixedPoint.Multiply(-leftSideBearing, _scale);
        }

        var data = _glyphs[start..end];
        var contourCount = ReadInt16(data, 0);
        var leftPhantom = FixedPoint.Multiply(ReadInt16(data, 2) - leftSideBearing, _scale);
        if (contourCount > 0)
        {
            LoadSimple(data, contourCount, points);
        }
        else if (contourCount < 0)
        {
            leftPhantom = LoadComposite(data, points, depth, leftPhantom);
        }

        return leftPhantom;
    }

    private void LoadSimple(
        ReadOnlySpan<byte> data,
        int contourCount,
        List<(long X, long Y)> points)
    {
        var pointCount = ReadUInt16(data, 10 + ((contourCount - 1) * 2)) + 1;
        var instructionsLength = ReadUInt16(data, 10 + (contourCount * 2));
        var position = 12 + (contourCount * 2) + instructionsLength;
        var flags = new byte[pointCount];
        for (var i = 0; i < pointCount;)
        {
            var flag = data[position++];
            var repeats = (flag & RepeatsFlag) != 0 ? data[position++] : 0;
            for (var j = 0; j <= repeats && i < pointCount; j++)
            {
                flags[i++] = flag;
            }
        }

        var xs = ReadCoordinates(data, flags, XIsByte, XIsSameOrPositive, ref position);
        var ys = ReadCoordinates(data, flags, YIsByte, YIsSameOrPositive, ref position);
        for (var i = 0; i < pointCount; i++)
        {
            points.Add((FixedPoint.Multiply(xs[i], _scale), FixedPoint.Multiply(ys[i], _scale)));
        }
    }

    private static long[] ReadCoordinates(
        ReadOnlySpan<byte> data,
        byte[] flags,
        int isByte,
        int isSameOrPositive,
        ref int position)
    {
        var coordinates = new long[flags.Length];
        var coordinate = 0L;
        for (var i = 0; i < flags.Length; i++)
        {
            var flag = flags[i];
            if ((flag & isByte) != 0)
            {
                var delta = data[position++];
                coordinate += (flag & isSameOrPositive) != 0 ? delta : -delta;
            }
            else if ((flag & isSameOrPositive) == 0)
            {
                coordinate += ReadInt16(data, position);
                position += 2;
            }

            coordinates[i] = coordinate;
        }

        return coordinates;
    }

    private long LoadComposite(
        ReadOnlySpan<byte> data,
        List<(long X, long Y)> points,
        int depth,
        long leftPhantom)
    {
        var firstPoint = points.Count;
        var position = 10;
        int flags;
        do
        {
            flags = ReadUInt16(data, position);
            var component = ReadUInt16(data, position + 2);
            position += 4;
            var areOffsets = (flags & ArgumentsAreOffsets) != 0;
            long first;
            long second;
            if ((flags & ArgumentsAreWords) != 0)
            {
                first = areOffsets ? ReadInt16(data, position) : ReadUInt16(data, position);
                second = areOffsets ? ReadInt16(data, position + 2) : ReadUInt16(data, position + 2);
                position += 4;
            }
            else
            {
                first = areOffsets ? (sbyte)data[position] : data[position];
                second = areOffsets ? (sbyte)data[position + 1] : data[position + 1];
                position += 2;
            }

            var transform = ReadTransform(data, flags, ref position);
            var componentFirstPoint = points.Count;
            var componentLeftPhantom = Load(component, points, depth + 1);
            if ((flags & UsesMyMetrics) != 0)
            {
                leftPhantom = componentLeftPhantom;
            }

            if (points.Count == componentFirstPoint)
            {
                continue;
            }

            Place(new Component(flags, first, second, transform), points, firstPoint, componentFirstPoint);
        }
        while ((flags & HasMoreComponents) != 0);

        return leftPhantom;
    }

    private static Transform? ReadTransform(
        ReadOnlySpan<byte> data,
        int flags,
        ref int position)
    {
        Transform? transform = null;
        if ((flags & HasScale) != 0)
        {
            var scale = ReadInt16(data, position) * 4L;
            transform = new Transform(scale, 0, 0, scale);
            position += 2;
        }
        else if ((flags & HasScalesForXAndY) != 0)
        {
            transform = new Transform(ReadInt16(data, position) * 4L, 0, 0, ReadInt16(data, position + 2) * 4L);
            position += 4;
        }
        else if ((flags & HasTwoByTwo) != 0)
        {
            transform = new Transform(
                ReadInt16(data, position) * 4L,
                ReadInt16(data, position + 4) * 4L,
                ReadInt16(data, position + 2) * 4L,
                ReadInt16(data, position + 6) * 4L);
            position += 8;
        }

        return transform;
    }

    private void Place(
        Component component,
        List<(long X, long Y)> points,
        int firstPoint,
        int componentFirstPoint)
    {
        if (component.Transform is { } transform)
        {
            for (var i = componentFirstPoint; i < points.Count; i++)
            {
                points[i] = transform.Apply(points[i]);
            }
        }

        long x;
        long y;
        if ((component.Flags & ArgumentsAreOffsets) == 0)
        {
            var matchedPoint = (int)component.First + firstPoint;
            var componentPoint = (int)component.Second + componentFirstPoint;
            if (matchedPoint >= componentFirstPoint || componentPoint >= points.Count)
            {
                throw new InvalidDataException();
            }

            x = points[matchedPoint].X - points[componentPoint].X;
            y = points[matchedPoint].Y - points[componentPoint].Y;
        }
        else
        {
            (x, y) = (component.First, component.Second);
            if (x == 0 && y == 0)
            {
                return;
            }

            if (component.Transform is { } scaled && (component.Flags & ScalesComponentOffset) != 0)
            {
                x = FixedPoint.Multiply(x, FixedPoint.Length(scaled.XX, scaled.XY));
                y = FixedPoint.Multiply(y, FixedPoint.Length(scaled.YY, scaled.YX));
            }

            x = FixedPoint.Multiply(x, _scale);
            y = FixedPoint.Multiply(y, _scale);
        }

        for (var i = componentFirstPoint; i < points.Count; i++)
        {
            points[i] = (points[i].X + x, points[i].Y + y);
        }
    }

    private int ReadLocation(int glyph)
    {
        return _hasLongLocations ? ReadOffset32(_locations, glyph * 4) : ReadUInt16(_locations, glyph * 2) * 2;
    }

    private int ReadLeftSideBearing(int glyph)
    {
        if (glyph < _horizontalMetricsCount)
        {
            return ReadInt16(_horizontalMetrics, (glyph * 4) + 2);
        }

        var position = (_horizontalMetricsCount * 4) + ((glyph - _horizontalMetricsCount) * 2);
        return position + 2 <= _horizontalMetrics.Length ? ReadInt16(_horizontalMetrics, position) : 0;
    }

    private readonly record struct Component(
        int Flags,
        long First,
        long Second,
        Transform? Transform);

    private readonly record struct Transform(
        long XX,
        long XY,
        long YX,
        long YY)
    {
        public (long X, long Y) Apply((long X, long Y) point)
        {
            return (
                FixedPoint.Multiply(point.X, XX) + FixedPoint.Multiply(point.Y, XY),
                FixedPoint.Multiply(point.X, YX) + FixedPoint.Multiply(point.Y, YY));
        }
    }
}
