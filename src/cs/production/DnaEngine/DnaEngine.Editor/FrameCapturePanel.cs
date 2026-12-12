// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.InteropServices;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.ImGui;

namespace bottlenoselabs.DnaEngine.Editor;

internal sealed class FrameCapturePanel
{
    private readonly GpuDevice _device;
    private readonly bool _isCollapsedAtFirst;
    private GpuFrameCapture? _capture;
    private string? _problem;

    public FrameCapturePanel(GpuDevice device, bool isCollapsedAtFirst)
    {
        _device = device;
        _isCollapsedAtFirst = isCollapsedAtFirst;
    }

    public void Show()
    {
        Gui.SetNextWindowPosition(new Vector2(512, 240));
        Gui.SetNextWindowSize(new Vector2(420, 124));
        Gui.SetNextWindowCollapsed(_isCollapsedAtFirst);
        if (Gui.Begin("Frame capture"))
        {
            if (Gui.Button("Capture frame"))
            {
                Capture();
            }

            ShowState();
        }

        Gui.End();
    }

    private void Capture()
    {
        var requested = Application.Current.CaptureNextFrame(_device);
        _capture = requested.IsError ? null : requested.Value;
        _problem = requested.IsError ? requested.Error.Message : null;
    }

    private void ShowState()
    {
        if (_problem != null)
        {
            Gui.TextWrapped(_problem);
        }
        else if (_capture == null)
        {
            Gui.TextDisabled("Captures every draw call of the next frame, for Xcode's Metal debugger.");
        }
        else if (!_capture.IsDone)
        {
            Gui.Text("Capturing the next frame");
        }
        else if (_capture.Result.IsError)
        {
            Gui.TextWrapped(_capture.Result.Error.Message);
        }
        else
        {
            Gui.TextWrapped(_capture.Path);
            if (Gui.SmallButton("Open"))
            {
                Open(_capture.Path);
            }

            Gui.SameLine();
            if (Gui.SmallButton("Show folder"))
            {
                Open(Path.GetDirectoryName(_capture.Path)!);
            }
        }
    }

    private static void Open(string path)
    {
        var url = Marshal.StringToCoTaskMemUTF8(new Uri(path).AbsoluteUri);
        _ = SDL.Interop.SDL_OpenURL(new CString(url));
        Marshal.FreeCoTaskMem(url);
    }
}
