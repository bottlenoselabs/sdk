// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class Cursor : NativeHandleTyped<SDL_Cursor>
{
    private Cursor(SDL_Cursor* handle)
        : base(handle)
    {
    }

    public static Result<Cursor> Create(
        Surface image,
        int hotSpotX,
        int hotSpotY,
        params ReadOnlySpan<Surface> largerImages)
    {
        var withLargerImages = largerImages.IsEmpty ? image.HandleTyped : SDL_DuplicateSurface(image.HandleTyped);
        if (withLargerImages == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_DuplicateSurface));
        }

        try
        {
            foreach (var largerImage in largerImages)
            {
                if (!SDL_AddSurfaceAlternateImage(withLargerImages, largerImage.HandleTyped))
                {
                    return Error.NativeFunctionFailed(nameof(SDL_AddSurfaceAlternateImage));
                }
            }

            var handle = SDL_CreateColorCursor(withLargerImages, hotSpotX, hotSpotY);
            if (handle == null)
            {
                return Error.NativeFunctionFailed(nameof(SDL_CreateColorCursor));
            }

            return new Cursor(handle);
        }
        finally
        {
            if (withLargerImages != image.HandleTyped)
            {
                SDL_DestroySurface(withLargerImages);
            }
        }
    }

    public static Result<Cursor> CreateSystem(SystemCursor systemCursor)
    {
        var handle = SDL_CreateSystemCursor((SDL_SystemCursor)systemCursor);
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateSystemCursor));
        }

        return new Cursor(handle);
    }

    protected override void Dispose(bool isDisposing)
    {
        SDL_DestroyCursor(HandleTyped);
        base.Dispose(isDisposing);
    }
}
