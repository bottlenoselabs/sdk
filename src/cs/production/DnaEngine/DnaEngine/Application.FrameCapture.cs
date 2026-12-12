// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;

namespace bottlenoselabs.DnaEngine;

public unsafe partial class Application
{
    private const string FrameCaptureFolder = "FrameCaptures";

    public Result<GpuFrameCapture> CaptureNextFrame(GpuDevice device)
    {
        var (product, company, _) = GetIdentity();
        var name = ToFileName(product);
        var userDirectory = IsTesting ? null : GetUserDirectory(company == null ? null : ToFileName(company), name);
        userDirectory ??= Path.Combine(Path.GetTempPath(), name);
        var time = DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        var folder = Path.Combine(userDirectory, FrameCaptureFolder);
        var path = Path.Combine(folder, $"{name}_{time}Z{GpuDevice.FrameCaptureExtension}");
        for (var number = 2; Directory.Exists(path) || File.Exists(path); number++)
        {
            path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}_{time}Z_{number}{GpuDevice.FrameCaptureExtension}"));
        }

        return device.CaptureNextFrame(path);
    }

    private Command CreateCaptureFrameCommand()
    {
        return new Command("capture-frame", "Captures the next frame that the game draws, for a GPU debugger", CaptureFrame)
        {
            IsDeveloper = true,
            Parameters = [new CommandParameter("path", "string") { IsOptional = true }]
        };
    }

    private CommandResult CaptureFrame(ReadOnlySpan<string> arguments)
    {
        GpuDevice? device = null;
        foreach (var candidate in _gpuDevices)
        {
            device ??= candidate.IsDisposed ? null : candidate;
        }

        if (device == null)
        {
            return new Error(ErrorCode.NotFound, "The game has no GPU device, so there's no frame of one to capture.");
        }

        var requested = arguments.Length == 1 ? device.CaptureNextFrame(arguments[0]) : CaptureNextFrame(device);
        return requested.TryGetValue(out var capture)
            ? $"The next frame that the game draws is captured to {capture.Path}"
            : requested.Error;
    }
}
