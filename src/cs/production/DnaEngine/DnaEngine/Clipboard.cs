// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     The text that's copied and pasted between programs. Only use it on the main thread, after the application has started.
/// </summary>
/// <remarks>
///     <para>
///         When a test runs the application, it has a clipboard of its own, and the computer's stays as it is. A replay of input has the text
///         that the recorded run pasted, and doesn't copy to the computer's.
///     </para>
/// </remarks>
[PublicAPI]
public static unsafe class Clipboard
{
    /// <summary>
    ///     Gets the text to paste.
    /// </summary>
    /// <returns>The text, or an empty string if there's none.</returns>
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

    /// <summary>
    ///     Copies a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><c>true</c> if it's copied; otherwise, <c>false</c>, such as when another program uses the clipboard just now.</returns>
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

        // A copy that's ours to free. It's empty if this fails
        var textC = SDL_GetClipboardText();
        var text = CString.ToString(textC);
        SDL_free((void*)(IntPtr)textC);
        return text;
    }
}
