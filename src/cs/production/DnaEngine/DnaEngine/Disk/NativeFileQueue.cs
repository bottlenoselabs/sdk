// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class NativeFileQueue : NativeHandleTyped<SDL_AsyncIOQueue>
{
    private readonly NativeFileSystem _fileSystem;
    private readonly Dictionary<IntPtr, string> _filePaths = [];
    private IntPtr _lastId;

    public int Count => _filePaths.Count;

    internal NativeFileQueue(NativeFileSystem fileSystem, SDL_AsyncIOQueue* handle)
        : base(handle)
    {
        _fileSystem = fileSystem;
    }

    public bool TryLoad(string filePath)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("NativeFileQueue.TryLoad is for a queue that isn't disposed, and this one was disposed.");
            return false;
        }

        var id = _lastId + 1;
        if (!_fileSystem.TryLoadFileAsync(filePath, HandleTyped, id))
        {
            return false;
        }

        _lastId = id;
        _filePaths.Add(id, filePath);
        return true;
    }

    public bool TryTake(out string filePath, out NativeFile? file)
    {
        if (Checks.IsEnabled && IsDisposed)
        {
            Checks.Fail("NativeFileQueue.TryTake is for a queue that isn't disposed, and this one was disposed.");
            filePath = string.Empty;
            file = null;
            return false;
        }

        SDL_AsyncIOOutcome outcome;
        if (!SDL_GetAsyncIOResult(HandleTyped, &outcome))
        {
            filePath = string.Empty;
            file = null;
            return false;
        }

        _filePaths.Remove((IntPtr)outcome.userdata, out filePath!);
        if (outcome.result != SDL_AsyncIOResult.SDL_ASYNCIO_COMPLETE)
        {
            SDL_free(outcome.buffer);
            file = null;
            return true;
        }

        file = _fileSystem.CreateFile(filePath, (IntPtr)outcome.buffer, (int)outcome.bytes_transferred);
        return true;
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyAsyncIOQueue(HandleTyped);
        base.Dispose(isDisposing);
    }
}
