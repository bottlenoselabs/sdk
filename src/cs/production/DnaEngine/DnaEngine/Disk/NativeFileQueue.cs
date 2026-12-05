// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Loads files in the background, so that the game goes on meanwhile. Start as many as you like with <see cref="TryLoad" />, and call
///     <see cref="TryTake" /> in each frame for those that are done. Get one from <see cref="NativeFileSystem.CreateQueue" />.
/// </summary>
/// <remarks>
///     <para>Only use it on one thread. Disposing it waits for the files that aren't done.</para>
/// </remarks>
[PublicAPI]
public sealed unsafe class NativeFileQueue : NativeHandleTyped<SDL_AsyncIOQueue>
{
    private readonly NativeFileSystem _fileSystem;
    private readonly Dictionary<IntPtr, string> _filePaths = [];
    private IntPtr _lastId;

    /// <summary>
    ///     Gets the number of files that aren't taken yet.
    /// </summary>
    public int Count => _filePaths.Count;

    internal NativeFileQueue(NativeFileSystem fileSystem, SDL_AsyncIOQueue* handle)
        : base(handle)
    {
        _fileSystem = fileSystem;
    }

    /// <summary>
    ///     Starts to load a file.
    /// </summary>
    /// <param name="filePath">The file's path, as for <see cref="NativeFileSystem.TryLoadFile" />.</param>
    /// <returns><c>true</c> if it started; otherwise, <c>false</c>, such as when there's no such file. It isn't in the queue then.</returns>
    public bool TryLoad(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        var id = _lastId + 1;
        if (!_fileSystem.TryLoadFileAsync(filePath, HandleTyped, id))
        {
            return false;
        }

        _lastId = id;
        _filePaths.Add(id, filePath);
        return true;
    }

    /// <summary>
    ///     Takes a file that's done out of the queue. They can be done in any order.
    /// </summary>
    /// <param name="filePath">The path that was given to <see cref="TryLoad" />.</param>
    /// <param name="file">The file, or <c>null</c> if reading it failed. Dispose it after use.</param>
    /// <returns><c>true</c> if one is done; otherwise, <c>false</c>.</returns>
    public bool TryTake(out string filePath, out NativeFile? file)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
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

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // Frees the files that aren't taken too
        SDL_DestroyAsyncIOQueue(HandleTyped);
        base.Dispose(isDisposing);
    }
}
