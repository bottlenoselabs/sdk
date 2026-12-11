// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;
using static bottlenoselabs.Assetyard.FontTables;

namespace bottlenoselabs.Assetyard;

internal readonly ref struct CffOutlines
{
    private const int MaximumSubroutineDepth = 10;
    private const int MaximumStackDepth = 513;
    private const long FontUnitScale = 0x400;
    private const int FixedToFontUnitShift = 10;
    private const int FixedShift = 16;
    private const int IsoAdobeCharset = 0;
    private const int LastIsoAdobeString = 228;
    private const int NoCharset = -1;
    private const int NoFontDictSelect = -1;

    private const int CharStringsKey = 17;
    private const int CharsetKey = 15;
    private const int PrivateKey = 18;
    private const int SubroutinesKey = 19;
    private const int VariationIndexKey = 22;
    private const int BlendKey = 23;
    private const int VariationStoreKey = 24;
    private const int CharStringTypeKey = 1206;
    private const int FontMatrixKey = 1207;
    private const int FontDictArrayKey = 1236;
    private const int FontDictSelectKey = 1237;

    private static readonly (int Code, int String, int Count)[] StandardEncoding =
    [
        (32, 1, 95), (161, 96, 15), (177, 111, 4), (182, 115, 8), (191, 123, 1), (193, 124, 8), (202, 132, 2),
        (205, 134, 4), (225, 138, 1), (227, 139, 1), (232, 140, 4), (241, 144, 1), (245, 145, 1), (248, 146, 4)
    ];

    private readonly ReadOnlySpan<byte> _cff;
    private readonly bool _isVersion2;
    private readonly long _scale;
    private readonly CffIndex _charStrings;
    private readonly CffIndex _globalSubroutines;
    private readonly CffIndex[] _localSubroutines;
    private readonly int[] _variationIndices;
    private readonly int[] _regionCounts;
    private readonly int _fontDictSelect;
    private readonly int _charset;

    public CffOutlines(ReadOnlySpan<byte> font, long scale)
    {
        _isVersion2 = TryFind(font, "CFF2"u8, out _cff);
        if (!_isVersion2)
        {
            _cff = Find(font, "CFF "u8);
        }

        _scale = scale;
        var headerSize = _cff[2];
        Dictionary<int, double[]> top;
        if (_isVersion2)
        {
            var topLength = ReadUInt16(_cff, 3);
            top = ReadDict(_cff.Slice(headerSize, topLength));
            _globalSubroutines = CffIndex.Read(_cff, headerSize + topLength, isVersion2: true);
        }
        else
        {
            var names = CffIndex.Read(_cff, headerSize, isVersion2: false);
            var topDicts = CffIndex.Read(_cff, names.End, isVersion2: false);
            var strings = CffIndex.Read(_cff, topDicts.End, isVersion2: false);
            _globalSubroutines = CffIndex.Read(_cff, strings.End, isVersion2: false);
            top = ReadDict(topDicts.Get(_cff, 0));
        }

        if (top.TryGetValue(CharStringTypeKey, out var type) && type[0] != 2)
        {
            throw new NotSupportedException("Its outlines are Type 1 charstrings in a CFF table.");
        }

        if (top.TryGetValue(FontMatrixKey, out var matrix) && !IsUniformScale(matrix))
        {
            throw new NotSupportedException("Its CFF table has a font matrix that isn't a uniform scale.");
        }

        _charStrings = CffIndex.Read(_cff, ToOffset(top, CharStringsKey), _isVersion2);
        if (top.ContainsKey(FontDictArrayKey))
        {
            var fontDicts = CffIndex.Read(_cff, ToOffset(top, FontDictArrayKey), _isVersion2);
            _localSubroutines = new CffIndex[fontDicts.Count];
            _variationIndices = new int[fontDicts.Count];
            for (var i = 0; i < fontDicts.Count; i++)
            {
                var fontDict = ReadDict(fontDicts.Get(_cff, i));
                if (fontDict.ContainsKey(FontMatrixKey))
                {
                    throw new NotSupportedException("Its CFF table has a font matrix in a font dict.");
                }

                (_localSubroutines[i], _variationIndices[i]) = ReadPrivate(_cff, fontDict, _isVersion2);
            }

            _fontDictSelect = top.ContainsKey(FontDictSelectKey) ? ToOffset(top, FontDictSelectKey) : NoFontDictSelect;
            _charset = NoCharset;
        }
        else
        {
            var (localSubroutines, variationIndex) = ReadPrivate(_cff, top, _isVersion2);
            _localSubroutines = [localSubroutines];
            _variationIndices = [variationIndex];
            _fontDictSelect = NoFontDictSelect;
            _charset = _isVersion2 ? NoCharset : top.ContainsKey(CharsetKey) ? ToOffset(top, CharsetKey) : IsoAdobeCharset;
        }

        _regionCounts = _isVersion2 && top.ContainsKey(VariationStoreKey) ? ReadRegionCounts(_cff, ToOffset(top, VariationStoreKey)) : [];
    }

    public bool TryMeasure(int glyph, out ControlBox box)
    {
        try
        {
            box = Run(glyph, 0, 0, isSeacComponent: false);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidDataException or NotSupportedException)
        {
            box = default;
            return false;
        }
    }

    private static bool IsUniformScale(double[] matrix)
    {
        return matrix.Length == 6 && matrix[0] > 0 && matrix[0] == matrix[3] && matrix[1] == 0 && matrix[2] == 0 && matrix[4] == 0 && matrix[5] == 0;
    }

    private static int ToOffset(Dictionary<int, double[]> dict, int key)
    {
        var values = dict[key];
        return values.Length > 0 && values[^1] is >= 0 and <= int.MaxValue ? (int)values[^1] : throw new InvalidDataException();
    }

    private static (CffIndex Subroutines, int VariationIndex) ReadPrivate(
        ReadOnlySpan<byte> cff,
        Dictionary<int, double[]> dict,
        bool isVersion2)
    {
        if (!dict.TryGetValue(PrivateKey, out var location) || location.Length < 2)
        {
            return (CffIndex.Empty, 0);
        }

        var size = (int)location[0];
        var offset = (int)location[1];
        var privateDict = ReadDict(cff.Slice(offset, size));
        var subroutines = privateDict.ContainsKey(SubroutinesKey)
            ? CffIndex.Read(cff, offset + ToOffset(privateDict, SubroutinesKey), isVersion2)
            : CffIndex.Empty;
        var variationIndex = privateDict.TryGetValue(VariationIndexKey, out var index) && index.Length > 0 ? (int)index[0] : 0;
        return (subroutines, variationIndex);
    }

    private static int[] ReadRegionCounts(ReadOnlySpan<byte> cff, int variationStore)
    {
        var store = variationStore + 2;
        var dataCount = ReadUInt16(cff, store + 6);
        var regionCounts = new int[dataCount];
        for (var i = 0; i < dataCount; i++)
        {
            regionCounts[i] = ReadUInt16(cff, store + ReadOffset32(cff, store + 8 + (i * 4)) + 4);
        }

        return regionCounts;
    }

    private static Dictionary<int, double[]> ReadDict(ReadOnlySpan<byte> data)
    {
        var dict = new Dictionary<int, double[]>();
        var operands = new List<double>();
        var position = 0;
        while (position < data.Length)
        {
            var b0 = data[position++];
            if (b0 is >= 32 and <= 254)
            {
                operands.Add(ReadSmallNumber(data, b0, ref position));
            }
            else if (b0 == 28)
            {
                operands.Add(ReadInt16(data, position));
                position += 2;
            }
            else if (b0 == 29)
            {
                operands.Add((int)ReadUInt32(data, position));
                position += 4;
            }
            else if (b0 == 30)
            {
                operands.Add(ReadReal(data, ref position));
            }
            else
            {
                var key = b0 == 12 ? 1200 + data[position++] : b0;
                if (key != BlendKey)
                {
                    dict[key] = [.. operands];
                }

                operands.Clear();
            }
        }

        return dict;
    }

    private static int ReadSmallNumber(
        ReadOnlySpan<byte> data,
        int b0,
        ref int position)
    {
        return b0 switch
        {
            <= 246 => b0 - 139,
            <= 250 => ((b0 - 247) * 256) + data[position++] + 108,
            _ => (-(b0 - 251) * 256) - data[position++] - 108
        };
    }

    private static double ReadReal(ReadOnlySpan<byte> data, ref int position)
    {
        var text = new StringBuilder();
        while (true)
        {
            var value = data[position++];
            foreach (var nibble in (ReadOnlySpan<int>)[value >> 4, value & 0xF])
            {
                switch (nibble)
                {
                    case <= 9:
                        text.Append((char)('0' + nibble));
                        break;
                    case 0xA:
                        text.Append('.');
                        break;
                    case 0xB:
                        text.Append('E');
                        break;
                    case 0xC:
                        text.Append("E-");
                        break;
                    case 0xE:
                        text.Append('-');
                        break;
                    case 0xF:
                        return double.Parse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);
                }
            }
        }
    }

    private ControlBox Run(
        int glyph,
        long x,
        long y,
        bool isSeacComponent)
    {
        var fontDict = FindFontDict(glyph);
        var charString = new CharString(_scale, _localSubroutines[fontDict], _variationIndices[fontDict], isSeacComponent)
        {
            X = x,
            Y = y
        };
        var (start, end) = _charStrings.GetRange(_cff, glyph);
        Execute(start, end, charString, 0);
        return charString.Box;
    }

    private int FindFontDict(int glyph)
    {
        if (_fontDictSelect == NoFontDictSelect)
        {
            return 0;
        }

        var format = _cff[_fontDictSelect];
        var fontDict = format switch
        {
            0 => _cff[_fontDictSelect + 1 + glyph],
            3 => FindInRanges(_fontDictSelect + 3, ReadUInt16(_cff, _fontDictSelect + 1), 3, glyph),
            4 => FindInRanges(_fontDictSelect + 5, (int)ReadUInt32(_cff, _fontDictSelect + 1), 6, glyph),
            _ => throw new InvalidDataException()
        };
        return Math.Min(fontDict, _localSubroutines.Length - 1);
    }

    private int FindInRanges(
        int ranges,
        int count,
        int recordSize,
        int glyph)
    {
        var isWide = recordSize == 6;
        for (var i = 0; i < count; i++)
        {
            var record = ranges + (i * recordSize);
            var first = isWide ? (int)ReadUInt32(_cff, record) : ReadUInt16(_cff, record);
            var next = isWide ? (int)ReadUInt32(_cff, record + recordSize) : ReadUInt16(_cff, record + recordSize);
            if (glyph >= first && glyph < next)
            {
                return isWide ? ReadUInt16(_cff, record + 4) : _cff[record + 2];
            }
        }

        throw new InvalidDataException();
    }

    private void Execute(
        int start,
        int end,
        CharString charString,
        int depth)
    {
        if (depth > MaximumSubroutineDepth)
        {
            throw new InvalidDataException();
        }

        var position = start;
        while (position < end && !charString.HasEnded)
        {
            var b0 = _cff[position++];
            if (b0 is >= 32 and <= 254)
            {
                charString.Push((long)ReadSmallNumber(_cff, b0, ref position) << FixedShift);
            }
            else if (b0 == 255)
            {
                charString.Push((int)ReadUInt32(_cff, position));
                position += 4;
            }
            else if (b0 == 28)
            {
                charString.Push((long)ReadInt16(_cff, position) << FixedShift);
                position += 2;
            }
            else if (b0 == 11)
            {
                return;
            }
            else if (b0 is 10 or 29)
            {
                var subroutines = b0 == 10 ? charString.LocalSubroutines : _globalSubroutines;
                var index = (int)(charString.Pop() >> FixedShift) + subroutines.Bias;
                var (subroutineStart, subroutineEnd) = subroutines.GetRange(_cff, index);
                Execute(subroutineStart, subroutineEnd, charString, depth + 1);
            }
            else if (b0 is 19 or 20)
            {
                charString.StemCount += charString.Count / 2;
                charString.Count = 0;
                position += (charString.StemCount + 7) / 8;
            }
            else if (b0 == 14)
            {
                EndCharString(charString);
            }
            else if (b0 == 12)
            {
                Flex(charString, _cff[position++]);
            }
            else if (_isVersion2 && b0 == 15)
            {
                charString.VariationIndex = (int)(charString.Pop() >> FixedShift);
            }
            else if (_isVersion2 && b0 == 16)
            {
                Blend(charString);
            }
            else
            {
                Draw(charString, b0);
            }
        }
    }

    private void EndCharString(CharString charString)
    {
        charString.ClosePath();
        charString.HasEnded = true;
        if (_isVersion2 || charString.Count < 4)
        {
            return;
        }

        if (charString.IsSeacComponent)
        {
            throw new InvalidDataException();
        }

        var stack = charString.Stack;
        var count = charString.Count;
        var accentX = stack[count - 4];
        var accentY = stack[count - 3];
        var baseGlyph = FindStandardGlyph((int)(stack[count - 2] >> FixedShift));
        var accentGlyph = FindStandardGlyph((int)(stack[count - 1] >> FixedShift));
        charString.Include(Run(accentGlyph, accentX, accentY, isSeacComponent: true));
        charString.Include(Run(baseGlyph, 0, 0, isSeacComponent: true));
    }

    private int FindStandardGlyph(int code)
    {
        var (first, firstString, count) = StandardEncoding.FirstOrDefault(run => code >= run.Code && code < run.Code + run.Count);
        if (count == 0 || _charset == NoCharset)
        {
            throw new InvalidDataException();
        }

        var targetString = firstString + (code - first);
        if (_charset == IsoAdobeCharset)
        {
            return targetString <= LastIsoAdobeString && targetString < _charStrings.Count ? targetString : throw new InvalidDataException();
        }

        if (_charset < 3)
        {
            throw new NotSupportedException("Its CFF table uses an expert character set.");
        }

        var format = _cff[_charset];
        var position = _charset + 1;
        for (var glyph = 1; glyph < _charStrings.Count;)
        {
            if (format == 0)
            {
                if (ReadUInt16(_cff, position) == targetString)
                {
                    return glyph;
                }

                position += 2;
                glyph++;
                continue;
            }

            var firstOfRange = ReadUInt16(_cff, position);
            var countAfterFirst = format == 1 ? _cff[position + 2] : ReadUInt16(_cff, position + 2);
            if (targetString >= firstOfRange && targetString <= firstOfRange + countAfterFirst)
            {
                return glyph + (targetString - firstOfRange);
            }

            glyph += countAfterFirst + 1;
            position += format == 1 ? 3 : 4;
        }

        throw new InvalidDataException();
    }

    private void Blend(CharString charString)
    {
        var count = (int)(charString.Pop() >> FixedShift);
        var regionCount = charString.VariationIndex < _regionCounts.Length ? _regionCounts[charString.VariationIndex] : 0;
        var first = charString.Count - (count * (regionCount + 1));
        if (count < 0 || first < 0)
        {
            throw new InvalidDataException();
        }

        charString.Count = first + count;
    }

    private static void Draw(CharString charString, int command)
    {
        var stack = charString.Stack;
        var count = charString.Count;
        switch (command)
        {
            case 1 or 3 or 18 or 23:
                charString.StemCount += count / 2;
                break;
            case 21 when count >= 2:
                charString.MoveTo(charString.X + stack[count - 2], charString.Y + stack[count - 1]);
                break;
            case 22 when count >= 1:
                charString.MoveTo(charString.X + stack[count - 1], charString.Y);
                break;
            case 4 when count >= 1:
                charString.MoveTo(charString.X, charString.Y + stack[count - 1]);
                break;
            case 5:
                for (var i = 0; i + 2 <= count; i += 2)
                {
                    charString.LineTo(charString.X + stack[i], charString.Y + stack[i + 1]);
                }

                break;
            case 6 or 7:
                DrawAlternatingLines(charString, isHorizontal: command == 6);
                break;
            case 8:
                for (var i = 0; i + 6 <= count; i += 6)
                {
                    charString.CurveBy(i);
                }

                break;
            case 24:
                DrawCurvesThenLine(charString);
                break;
            case 25:
                DrawLinesThenCurve(charString);
                break;
            case 26 or 27:
                DrawStraightCurves(charString, isHorizontal: command == 27);
                break;
            case 30 or 31:
                DrawAlternatingCurves(charString, isHorizontal: command == 31);
                break;
        }

        charString.Count = 0;
    }

    private static void DrawAlternatingLines(CharString charString, bool isHorizontal)
    {
        for (var i = 0; i < charString.Count; i++)
        {
            var delta = charString.Stack[i];
            if (isHorizontal)
            {
                charString.LineTo(charString.X + delta, charString.Y);
            }
            else
            {
                charString.LineTo(charString.X, charString.Y + delta);
            }

            isHorizontal = !isHorizontal;
        }
    }

    private static void DrawCurvesThenLine(CharString charString)
    {
        var i = 0;
        for (; charString.Count - i >= 8; i += 6)
        {
            charString.CurveBy(i);
        }

        if (charString.Count - i >= 2)
        {
            charString.LineTo(charString.X + charString.Stack[i], charString.Y + charString.Stack[i + 1]);
        }
    }

    private static void DrawLinesThenCurve(CharString charString)
    {
        var i = 0;
        for (; charString.Count - i >= 8; i += 2)
        {
            charString.LineTo(charString.X + charString.Stack[i], charString.Y + charString.Stack[i + 1]);
        }

        if (charString.Count - i >= 6)
        {
            charString.CurveBy(i);
        }
    }

    private static void DrawStraightCurves(CharString charString, bool isHorizontal)
    {
        var stack = charString.Stack;
        var i = charString.Count % 2;
        var across = i == 1 ? stack[0] : 0;
        for (; i + 4 <= charString.Count; i += 4)
        {
            var (along1, along2, alongEnd) = (stack[i], stack[i + 1], stack[i + 3]);
            if (isHorizontal)
            {
                var first = (X: charString.X + along1, Y: charString.Y + across);
                var second = (X: first.X + along2, Y: first.Y + stack[i + 2]);
                charString.CurveTo(first, second, (second.X + alongEnd, second.Y));
            }
            else
            {
                var first = (X: charString.X + across, Y: charString.Y + along1);
                var second = (X: first.X + along2, Y: first.Y + stack[i + 2]);
                charString.CurveTo(first, second, (second.X, second.Y + alongEnd));
            }

            across = 0;
        }
    }

    private static void DrawAlternatingCurves(CharString charString, bool isHorizontal)
    {
        var stack = charString.Stack;
        for (var i = 0; i + 4 <= charString.Count; i += 4)
        {
            var last = charString.Count - i == 5 ? stack[i + 4] : 0;
            if (isHorizontal)
            {
                var first = (X: charString.X + stack[i], charString.Y);
                var second = (X: first.X + stack[i + 1], Y: first.Y + stack[i + 2]);
                charString.CurveTo(first, second, (second.X + last, second.Y + stack[i + 3]));
            }
            else
            {
                var first = (charString.X, Y: charString.Y + stack[i]);
                var second = (X: first.X + stack[i + 1], Y: first.Y + stack[i + 2]);
                charString.CurveTo(first, second, (second.X + stack[i + 3], second.Y + last));
            }

            isHorizontal = !isHorizontal;
        }
    }

    private static void Flex(CharString charString, int command)
    {
        switch (command)
        {
            case 35 when charString.Count >= 12:
                charString.CurveBy(0);
                charString.CurveBy(6);
                break;
            case 34 when charString.Count >= 7:
                DrawHorizontalFlex(charString);
                break;
            case 36 when charString.Count >= 9:
                DrawHorizontalFlexWithRise(charString);
                break;
            case 37 when charString.Count >= 11:
                DrawFlexWithOneEnd(charString);
                break;
            case 34 or 35 or 36 or 37:
                throw new InvalidDataException();
            case 3 or 4 or 5 or 9 or 10 or 11 or 12 or 14 or 15 or 18 or 20 or 21 or 22 or 23 or 24 or 26 or 27 or 28 or 29 or 30:
                throw new NotSupportedException("Its outlines use arithmetic in their charstrings.");
        }

        charString.Count = 0;
    }

    private static void DrawHorizontalFlex(CharString charString)
    {
        var s = charString.Stack;
        var startY = charString.Y;
        var first = (X: charString.X + s[0], Y: startY);
        var second = (X: first.X + s[1], Y: first.Y + s[2]);
        var third = (X: second.X + s[3], second.Y);
        var fourth = (X: third.X + s[4], third.Y);
        var fifth = (X: fourth.X + s[5], Y: startY);
        charString.CurveTo(first, second, third);
        charString.CurveTo(fourth, fifth, (fifth.X + s[6], startY));
    }

    private static void DrawHorizontalFlexWithRise(CharString charString)
    {
        var s = charString.Stack;
        var startY = charString.Y;
        var first = (X: charString.X + s[0], Y: startY + s[1]);
        var second = (X: first.X + s[2], Y: first.Y + s[3]);
        var third = (X: second.X + s[4], second.Y);
        var fourth = (X: third.X + s[5], third.Y);
        var fifth = (X: fourth.X + s[6], Y: fourth.Y + s[7]);
        charString.CurveTo(first, second, third);
        charString.CurveTo(fourth, fifth, (fifth.X + s[8], startY));
    }

    private static void DrawFlexWithOneEnd(CharString charString)
    {
        var s = charString.Stack;
        var start = (charString.X, charString.Y);
        var points = new (long X, long Y)[5];
        var point = start;
        for (var i = 0; i < points.Length; i++)
        {
            point = (point.X + s[i * 2], point.Y + s[(i * 2) + 1]);
            points[i] = point;
        }

        var isEndHorizontal = Math.Abs(point.X - start.X) > Math.Abs(point.Y - start.Y);
        var end = isEndHorizontal ? (point.X + s[10], start.Y) : (start.X, point.Y + s[10]);
        charString.CurveTo(points[0], points[1], points[2]);
        charString.CurveTo(points[3], points[4], end);
    }

    private readonly record struct CffIndex(
        int Count,
        int OffsetSize,
        int Offsets,
        int Data,
        int End)
    {
        public static CffIndex Empty => default;

        public int Bias => Count < 1240 ? 107 : Count < 33900 ? 1131 : 32768;

        public static CffIndex Read(
            ReadOnlySpan<byte> cff,
            int position,
            bool isVersion2)
        {
            var count = isVersion2 ? (int)ReadUInt32(cff, position) : ReadUInt16(cff, position);
            var countSize = isVersion2 ? 4 : 2;
            if (count == 0)
            {
                return new CffIndex(0, 0, position + countSize, position + countSize, position + countSize);
            }

            var offsetSize = cff[position + countSize];
            var offsets = position + countSize + 1;
            var data = offsets + ((count + 1) * offsetSize) - 1;
            var index = new CffIndex(count, offsetSize, offsets, data, 0);
            return index with { End = data + index.ReadOffset(cff, count) };
        }

        public ReadOnlySpan<byte> Get(ReadOnlySpan<byte> cff, int item)
        {
            var (start, end) = GetRange(cff, item);
            return cff[start..end];
        }

        public (int Start, int End) GetRange(ReadOnlySpan<byte> cff, int item)
        {
            if (item < 0 || item >= Count)
            {
                throw new InvalidDataException();
            }

            var start = Data + ReadOffset(cff, item);
            var end = Data + ReadOffset(cff, item + 1);
            return end >= start ? (start, end) : throw new InvalidDataException();
        }

        private int ReadOffset(ReadOnlySpan<byte> cff, int item)
        {
            var offset = 0;
            for (var i = 0; i < OffsetSize; i++)
            {
                offset = (offset << 8) | cff[Offsets + (item * OffsetSize) + i];
            }

            return offset;
        }
    }

    private sealed class CharString(
        long scale,
        CffIndex localSubroutines,
        int variationIndex,
        bool isSeacComponent)
    {
        private ControlBox _box;
        private bool _isMovePending = true;
        private long _startX;
        private long _startY;

        public long[] Stack { get; } = new long[MaximumStackDepth];

        public int Count { get; set; }

        public int StemCount { get; set; }

        public bool HasEnded { get; set; }

        public long X { get; set; }

        public long Y { get; set; }

        public CffIndex LocalSubroutines { get; } = localSubroutines;

        public int VariationIndex { get; set; } = variationIndex;

        public bool IsSeacComponent { get; } = isSeacComponent;

        public ControlBox Box => _box;

        public void Push(long value)
        {
            if (Count >= Stack.Length)
            {
                throw new InvalidDataException();
            }

            Stack[Count++] = value;
        }

        public long Pop()
        {
            return Count > 0 ? Stack[--Count] : throw new InvalidDataException();
        }

        public void Include(ControlBox box)
        {
            if (!box.IsEmpty)
            {
                _box.Include(box.Left, box.Bottom);
                _box.Include(box.Right, box.Top);
            }
        }

        public void MoveTo(long x, long y)
        {
            ClosePath();
            (X, Y) = (x, y);
            (_startX, _startY) = (x, y);
        }

        public void ClosePath()
        {
            _isMovePending = true;
        }

        public void LineTo(long x, long y)
        {
            if (x == X && y == Y)
            {
                return;
            }

            BeginPath();
            Include(x, y);
            (X, Y) = (x, y);
        }

        public void CurveBy(int first)
        {
            var s = Stack;
            var control1 = (X: X + s[first], Y: Y + s[first + 1]);
            var control2 = (X: control1.X + s[first + 2], Y: control1.Y + s[first + 3]);
            CurveTo(control1, control2, (control2.X + s[first + 4], control2.Y + s[first + 5]));
        }

        public void CurveTo(
            (long X, long Y) control1,
            (long X, long Y) control2,
            (long X, long Y) end)
        {
            BeginPath();
            Include(control1.X, control1.Y);
            Include(control2.X, control2.Y);
            Include(end.X, end.Y);
            (X, Y) = end;
        }

        private void BeginPath()
        {
            if (_isMovePending)
            {
                Include(_startX, _startY);
                _isMovePending = false;
            }
        }

        private void Include(long x, long y)
        {
            var fontUnitsX = FixedPoint.Multiply(x, FontUnitScale) >> FixedToFontUnitShift;
            var fontUnitsY = FixedPoint.Multiply(y, FontUnitScale) >> FixedToFontUnitShift;
            _box.Include(FixedPoint.Multiply(fontUnitsX, scale), FixedPoint.Multiply(fontUnitsY, scale));
        }
    }
}
