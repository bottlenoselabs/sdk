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

    public Result Load(string filePath)
    {
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("NativeFileQueue.Load is for a queue that isn't disposed, and this one was disposed.");
            }

            return new Error(ErrorCode.Disposed, "The file queue is disposed.");
        }

        var id = _lastId + 1;
        var loadResult = _fileSystem.LoadFileAsync(filePath, HandleTyped, id);
        if (loadResult.IsError)
        {
            return loadResult;
        }

        _lastId = id;
        _filePaths.Add(id, filePath);
        return Result.Success;
    }

    public bool TryTake(out string filePath, out Result<NativeFile> file)
    {
        filePath = string.Empty;
        file = default;
        if (IsDisposed)
        {
            if (Checks.IsEnabled)
            {
                Checks.Fail("NativeFileQueue.TryTake is for a queue that isn't disposed, and this one was disposed.");
            }

            return false;
        }

        SDL_AsyncIOOutcome outcome;
        if (!SDL_GetAsyncIOResult(HandleTyped, &outcome))
        {
            return false;
        }

        _filePaths.Remove((IntPtr)outcome.userdata, out filePath!);
        if (outcome.result != SDL_AsyncIOResult.SDL_ASYNCIO_COMPLETE)
        {
            SDL_free(outcome.buffer);
            file = outcome.result == SDL_AsyncIOResult.SDL_ASYNCIO_CANCELED
                ? new Error(ErrorCode.FileUnreadable, $"Loading {filePath} was cancelled.")
                : new Error(ErrorCode.FileUnreadable, $"{filePath} isn't loaded: {Error.GetNativeMessage()}");
            return true;
        }

        var loadedFile = _fileSystem.CreateFile(filePath, (IntPtr)outcome.buffer, (int)outcome.bytes_transferred);
        file = loadedFile == null
            ? new Error(ErrorCode.OutOfRange, $"{filePath} isn't loaded: every file in the pool is in use.")
            : loadedFile;
        return true;
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyAsyncIOQueue(HandleTyped);
        base.Dispose(isDisposing);
    }
}
