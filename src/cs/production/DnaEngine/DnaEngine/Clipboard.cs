// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public static unsafe class Clipboard
{
    public static string GetText()
    {
        var application = Application._current;
        if (application?.InputReplay is { } replay)
        {
            return replay.TakeClipboardText();
        }

        var text = GetTextNow(application);
        application?.InputRecorder?.RecordClipboardText(text);
        return text;
    }

    public static bool TrySetText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (Application._current?.TestSession is { } testSession)
        {
            testSession.ClipboardText = text;
            return true;
        }

        if (Application._current?.IsReplayingInput == true)
        {
            return true;
        }

        var textPointer = Marshal.StringToCoTaskMemUTF8(text);
        bool isSuccess = SDL_SetClipboardText(new CString((byte*)textPointer));
        Marshal.FreeCoTaskMem(textPointer);
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_SetClipboardText));
        }

        return isSuccess;
    }

    private static string GetTextNow(Application? application)
    {
        if (application?.TestSession is { } testSession)
        {
            return testSession.ClipboardText;
        }

        var textC = SDL_GetClipboardText();
        var text = CString.ToString(textC);
        SDL_free((void*)(IntPtr)textC);
        return text;
    }
}
