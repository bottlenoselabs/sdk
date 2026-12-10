// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct TextureLock : IDisposable
{
    private readonly Texture _texture;

    public Surface Surface { get; }

    internal TextureLock(Texture texture, Surface surface)
    {
        _texture = texture;
        Surface = surface;
    }

    public void Dispose()
    {
        _texture.Unlock(Surface);
    }
}
