// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     A mouse cursor, which the operating system draws: so it moves as soon as the mouse does, even when the game's frames are slow. Set
///     it with <see cref="Application.Cursor" />.
/// </summary>
[PublicAPI]
public sealed unsafe class Cursor : NativeHandleTyped<SDL_Cursor>
{
    private Cursor(SDL_Cursor* handle)
        : base(handle)
    {
    }

    /// <summary>
    ///     Tries to create a cursor from an image.
    /// </summary>
    /// <param name="image">
    ///     The image, for displays at 100% scale, such as 32 by 32 pixels. Its transparent pixels are where the cursor isn't. It isn't
    ///     needed after this.
    /// </param>
    /// <param name="hotSpotX">The x of the pixel in <paramref name="image" /> that points, such as an arrow's tip, from the left.</param>
    /// <param name="hotSpotY">The y of the pixel in <paramref name="image" /> that points, from the top.</param>
    /// <param name="cursor">The cursor if it was created; otherwise, <c>null</c>.</param>
    /// <param name="largerImages">
    ///     The same image, larger, for displays at a larger scale, such as 64 by 64 pixels for 200%, so the cursor is sharp on them. The
    ///     operating system picks the closest one, and scales it if it isn't the same. They aren't needed after this.
    /// </param>
    /// <returns><c>true</c> if the cursor was created; otherwise, <c>false</c>, such as if the hot spot isn't in the image.</returns>
    public static bool TryCreate(
        Surface image,
        int hotSpotX,
        int hotSpotY,
        [NotNullWhen(true)] out Cursor? cursor,
        params ReadOnlySpan<Surface> largerImages)
    {
        ArgumentNullException.ThrowIfNull(image);
        cursor = null;

        // The larger images go on a copy, so the image given doesn't keep them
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

    /// <summary>
    ///     Tries to create one of the operating system's cursors.
    /// </summary>
    /// <param name="systemCursor">Which one.</param>
    /// <param name="cursor">The cursor if it was created; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the cursor was created; otherwise, <c>false</c>, such as on a platform without that cursor.</returns>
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

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // SDL goes back to the default cursor if it's this one
        SDL_DestroyCursor(HandleTyped);
        base.Dispose(isDisposing);
    }
}
