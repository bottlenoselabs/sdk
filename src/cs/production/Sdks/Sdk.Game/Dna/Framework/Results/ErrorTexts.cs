// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Results;

internal static unsafe class ErrorTexts
{
    private const long Writing = -1;

    [ThreadStatic]
    private static nint _current;

    public static ErrorThreadTexts* BeginWrite(out long sequence, out Span<byte> destination)
    {
        var texts = GetCurrent();
        sequence = texts->LastSequence + 1;
        texts->LastSequence = sequence;
        ref var entry = ref GetEntry(texts, sequence);
        Volatile.Write(ref entry.Sequence, Writing);
        destination = entry.Bytes;
        return texts;
    }

    public static void EndWrite(
        ErrorThreadTexts* texts,
        long sequence,
        int length)
    {
        ref var entry = ref GetEntry(texts, sequence);
        entry.Length = length;
        Volatile.Write(ref entry.Sequence, sequence);
    }

    public static bool TryRead(
        ErrorThreadTexts* texts,
        long sequence,
        Span<byte> destination,
        out int bytesWritten)
    {
        bytesWritten = 0;
        if (texts == null)
        {
            return false;
        }

        ref var entry = ref GetEntry(texts, sequence);
        if (Volatile.Read(ref entry.Sequence) != sequence)
        {
            return false;
        }

        var length = Math.Min(entry.Length, ErrorTextBytes.Length);
        var isCopied = ((ReadOnlySpan<byte>)entry.Bytes)[..length].TryCopyTo(destination);
        Interlocked.MemoryBarrier();
        if (!isCopied || Volatile.Read(ref entry.Sequence) != sequence)
        {
            return false;
        }

        bytesWritten = length;
        return true;
    }

    public static ReadOnlySpan<byte> GetName(ErrorCode code)
    {
        return code switch
        {
            ErrorCode.None => ""u8,
            ErrorCode.NativeFunctionFailed => "A native function failed."u8,
            ErrorCode.NativeLibraryMissing => "A native library is missing."u8,
            ErrorCode.NotSupported => "It isn't supported."u8,
            ErrorCode.FileMissing => "A file is missing."u8,
            ErrorCode.FileUnreadable => "A file can't be read."u8,
            ErrorCode.FileUnwritable => "A file can't be written."u8,
            ErrorCode.FileDamaged => "A file is damaged."u8,
            ErrorCode.WrongVersion => "It's the wrong version."u8,
            ErrorCode.NotParsed => "It couldn't be parsed."u8,
            ErrorCode.OutOfRange => "A value is out of range."u8,
            ErrorCode.Disposed => "It was disposed of."u8,
            ErrorCode.NotFound => "It wasn't found."u8,
            ErrorCode.OutOfMemory => "There's no more memory."u8,
            _ => "An error."u8,
        };
    }

    private static ErrorThreadTexts* GetCurrent()
    {
        if (_current == 0)
        {
            _current = (nint)NativeMemory.AllocZeroed((nuint)sizeof(ErrorThreadTexts));
        }

        return (ErrorThreadTexts*)_current;
    }

    private static ref ErrorTextEntry GetEntry(ErrorThreadTexts* texts, long sequence)
    {
        return ref texts->Entries[(int)(sequence % ErrorTextEntries.Length)];
    }
}
