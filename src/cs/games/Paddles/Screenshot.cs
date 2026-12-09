// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Paddles;

internal static unsafe class Screenshot
{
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
