// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The pixels of a <see cref="Texture" /> while they're written. Dispose it to give them to the GPU. See <see cref="Texture.Lock" />.
/// </summary>
[PublicAPI]
public readonly ref struct TextureLock
{
    private readonly Texture _texture;

    /// <summary>
    ///     Gets the pixels to write. Don't use it after the lock is disposed.
    /// </summary>
    public Surface Surface { get; }

    internal TextureLock(Texture texture, Surface surface)
    {
        _texture = texture;
        Surface = surface;
    }

    /// <summary>
    ///     Gives the pixels to the GPU.
    /// </summary>
    public void Dispose()
    {
        _texture.Unlock(Surface);
    }
}
