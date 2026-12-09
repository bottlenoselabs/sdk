// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Cursor : NativeHandleTyped<SDL_Cursor>
{
    private Cursor(SDL_Cursor* handle)
        : base(handle)
    {
    }

    public static bool TryCreate(
        Surface image,
        int hotSpotX,
        int hotSpotY,
        [NotNullWhen(true)] out Cursor? cursor,
        params ReadOnlySpan<Surface> largerImages)
    {
        ArgumentNullException.ThrowIfNull(image);
        cursor = null;

        var withLargerImages = largerImages.IsEmpty ? image.HandleTyped : SDL_DuplicateSurface(image.HandleTyped);
        if (withLargerImages == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_DuplicateSurface));
            return false;
        }

        try
        {
            foreach (var largerImage in largerImages)
            {
                ArgumentNullException.ThrowIfNull(largerImage);
                if (!SDL_AddSurfaceAlternateImage(withLargerImages, largerImage.HandleTyped))
                {
                    Error.NativeFunctionFailed(nameof(SDL_AddSurfaceAlternateImage));
                    return false;
                }
            }

            var handle = SDL_CreateColorCursor(withLargerImages, hotSpotX, hotSpotY);
            if (handle == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_CreateColorCursor));
                return false;
            }

            cursor = new Cursor(handle);
            return true;
        }
        finally
        {
            if (withLargerImages != image.HandleTyped)
            {
                SDL_DestroySurface(withLargerImages);
            }
        }
    }

    public static bool TryCreateSystem(SystemCursor systemCursor, [NotNullWhen(true)] out Cursor? cursor)
    {
        var handle = SDL_CreateSystemCursor((SDL_SystemCursor)systemCursor);
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateSystemCursor));
            cursor = null;
            return false;
        }

        cursor = new Cursor(handle);
        return true;
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyCursor(HandleTyped);
        base.Dispose(isDisposing);
    }
}
