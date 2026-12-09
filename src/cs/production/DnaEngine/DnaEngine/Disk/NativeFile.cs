// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public unsafe class NativeFile : Poolable<NativeFile>
{
    private string? _filePath;
    private IntPtr _dataPointer;
    private int _dataSize;

    private bool _hasData;

    public NativeFileSystem FileSystem { get; }

    public string? FilePath => _filePath;

    public bool HasData => _dataPointer != IntPtr.Zero;

    public IntPtr Data => _dataPointer;

    public int Size => _dataSize;

    public ReadOnlySpan<byte> Bytes => new((void*)_dataPointer, _dataSize);

    internal NativeFile(NativeFileSystem fileSystem)
    {
        FileSystem = fileSystem;
    }

    internal void Set(
        string filePath,
        IntPtr dataPointer,
        int dataSize)
    {
        _filePath = filePath;
        _dataPointer = dataPointer;
        _dataSize = dataSize;
        _hasData = true;
    }

    protected override void Reset()
    {
        var hasData = Interlocked.CompareExchange(ref _hasData, true, false);
        if (hasData)
        {
            SDL_free((void*)_dataPointer);
            _dataPointer = IntPtr.Zero;
        }

        _dataSize = 0;
        _filePath = null;
    }
}
