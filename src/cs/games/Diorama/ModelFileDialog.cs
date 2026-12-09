// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.SDL;
using Microsoft.Extensions.Logging;

namespace Diorama;

internal static unsafe partial class ModelFileDialog
{
    private static readonly Interop.SDL_DialogFileFilter* Filter = CreateFilter();

    private static string? _chosenPath;

    public static void Show(Window window)
    {
        Interop.SDL_ShowOpenFileDialog(
            new Interop.SDL_DialogFileCallback(&OnClosed),
            null,
            window.HandleTyped,
            Filter,
            1,
            default,
            false);
    }

    public static string? TakeChosenPath()
    {
        return Interlocked.Exchange(ref _chosenPath, null);
    }

    private static Interop.SDL_DialogFileFilter* CreateFilter()
    {
        var filter = (Interop.SDL_DialogFileFilter*)NativeMemory.Alloc((nuint)sizeof(Interop.SDL_DialogFileFilter));
        filter->name = new CString("3D models (.glb)"u8);
        filter->pattern = new CString("glb"u8);
        return filter;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnClosed(
        void* userData,
        CString* files,
        int filterIndex)
    {
        if (files == null)
        {
            LogFailed(Application.Current.Logger, CString.ToString(Interop.SDL_GetError()));
        }
        else if (!files[0].IsNull)
        {
            Interlocked.Exchange(ref _chosenPath, CString.ToString(files[0]));
        }
    }

    [LoggerMessage(LogLevel.Error, "The dialog to open a model can't be shown: {Message}")]
    private static partial void LogFailed(ILogger logger, string message);
}
