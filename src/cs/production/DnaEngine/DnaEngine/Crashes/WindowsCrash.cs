// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record WindowsCrash(
    uint Code,
    ulong Address,
    ulong? AccessKind,
    ulong? AccessAddress,
    ImmutableArray<WindowsCrashFrame> Frames)
{
    public const uint AccessViolation = 0xC0000005;
    public const uint InPageError = 0xC0000006;

    private const string Message = "crash";
    private const char FieldSeparator = ' ';
    private const int HeaderFieldCount = 5;
    private const int FrameFieldCount = 3;
    private const int LinesBeforeFrames = 2;

    private static ReadOnlySpan<byte> MessageLine => "crash\n"u8;

    public static bool HasAccess(uint code, uint parameterCount)
    {
        return code is AccessViolation or InPageError && parameterCount >= 2;
    }

    public static bool TryRead(string text, out WindowsCrash? crash)
    {
        crash = null;
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < LinesBeforeFrames || lines[0] != Message)
        {
            return false;
        }

        var header = lines[1].Split(FieldSeparator);
        if (header.Length != HeaderFieldCount ||
            !uint.TryParse(header[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) ||
            !TryReadNumber(header[1], out var address) ||
            header[2] is not ("0" or "1") ||
            !TryReadNumber(header[3], out var accessKind) ||
            !TryReadNumber(header[4], out var accessAddress))
        {
            return false;
        }

        var frames = ImmutableArray.CreateBuilder<WindowsCrashFrame>();
        foreach (var line in lines.AsSpan(LinesBeforeFrames))
        {
            var fields = line.Split(FieldSeparator, FrameFieldCount);
            if (fields.Length != FrameFieldCount ||
                !TryReadNumber(fields[0], out var frameAddress) ||
                !TryReadNumber(fields[1], out var moduleBase))
            {
                break;
            }

            frames.Add(new WindowsCrashFrame(frameAddress, moduleBase, fields[2]));
        }

        var hasAccess = header[2] == "1";
        crash = new WindowsCrash(code, address, hasAccess ? accessKind : null, hasAccess ? accessAddress : null, frames.ToImmutable());
        return true;
    }

    private static bool TryReadNumber(string text, out ulong number)
    {
        return ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number);
    }

    public ref struct Writer(Span<byte> destination)
    {
        private readonly Span<byte> _destination = destination;
        private int _length;

        public readonly int Length => _length;

        public void WriteHeader(
            uint code,
            ulong address,
            bool hasAccess,
            ulong accessKind,
            ulong accessAddress)
        {
            WriteText(MessageLine);
            WriteNumber(code);
            WriteSeparator();
            WriteNumber(address);
            WriteSeparator();
            WriteNumber(hasAccess ? 1u : 0u);
            WriteSeparator();
            WriteNumber(hasAccess ? accessKind : 0);
            WriteSeparator();
            WriteNumber(hasAccess ? accessAddress : 0);
            WriteLineEnd();
        }

        public void WriteFrame(
            ulong address,
            ulong moduleBase,
            ReadOnlySpan<char> moduleName)
        {
            WriteNumber(address);
            WriteSeparator();
            WriteNumber(moduleBase);
            WriteSeparator();
            if (Encoding.UTF8.TryGetBytes(moduleName, _destination[_length..], out var written))
            {
                _length += written;
            }

            WriteLineEnd();
        }

        private void WriteText(ReadOnlySpan<byte> text)
        {
            if (text.TryCopyTo(_destination[_length..]))
            {
                _length += text.Length;
            }
        }

        private void WriteNumber(ulong number)
        {
            if (number.TryFormat(_destination[_length..], out var written, "X", CultureInfo.InvariantCulture))
            {
                _length += written;
            }
        }

        private void WriteSeparator()
        {
            WriteText(" "u8);
        }

        private void WriteLineEnd()
        {
            WriteText("\n"u8);
        }
    }
}
