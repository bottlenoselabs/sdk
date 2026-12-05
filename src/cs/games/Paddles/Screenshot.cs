// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Paddles;

/// <summary>
///     Saves what the renderer has drawn so far to a .bmp file, with SDL's bindings directly; the idiomatic API has no screenshots.
/// </summary>
internal static unsafe class Screenshot
{
    /// <summary>
    ///     Call before <see cref="Renderer2D.Present" />, which leaves the drawn frame undefined.
    /// </summary>
    public static bool TrySave(Renderer2D renderer, string filePath)
    {
        var surface = SDL_RenderReadPixels(renderer.HandleTyped, null);
        if (surface == null)
        {
            return false;
        }

        try
        {
            var filePathUtf8 = Encoding.UTF8.GetBytes(filePath + '\0');
            fixed (byte* filePathPointer = filePathUtf8)
            {
                return SDL_SaveBMP(surface, filePathPointer);
            }
        }
        finally
        {
            SDL_DestroySurface(surface);
        }
    }
}
