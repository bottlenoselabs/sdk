// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

public sealed unsafe partial class GpuDevice
{
    public const string FrameCaptureExtension = ".gputrace";

    private readonly bool _isLowPowerMode;
    private GpuFrameCapture? _nextFrameCapture;
    private GpuFrameCapture? _startedFrameCapture;

    public bool CanCaptureFrames => Commands.IsEnabledDeveloperCommands && Driver == GpuDriver.Metal && OperatingSystem.IsMacOS();

    internal bool IsFrameCaptureRequested => _nextFrameCapture != null;

    public Result<GpuFrameCapture> CaptureNextFrame(string path)
    {
        if (!Commands.IsEnabledDeveloperCommands)
        {
            return new Error(ErrorCode.NotSupported, "Frames are only captured in a build with developer commands.");
        }

        if (!CanCaptureFrames)
        {
            return new Error(ErrorCode.NotSupported, $"Frames are only captured with Metal on macOS for now, and this GPU device uses {Driver}.");
        }

        if (_nextFrameCapture != null || _startedFrameCapture != null)
        {
            return new Error(ErrorCode.NotSupported, "A frame is being captured already.");
        }

        var fullPath = Path.GetFullPath(path);
        if (!fullPath.EndsWith(FrameCaptureExtension, StringComparison.OrdinalIgnoreCase))
        {
            return new Error(ErrorCode.NotSupported, $"'{fullPath}' doesn't end with {FrameCaptureExtension}, and Metal only writes a capture to a path that does.");
        }

        if (File.Exists(fullPath) || Directory.Exists(fullPath))
        {
            return new Error(ErrorCode.FileUnwritable, $"'{fullPath}' is there already, and a capture doesn't replace one.");
        }

        var allowed = MetalFrameCapture.CheckAllowed();
        if (allowed.IsError)
        {
            return allowed.Error;
        }

        _nextFrameCapture = new GpuFrameCapture(fullPath);
        return _nextFrameCapture;
    }

    internal void StartFrameCapture()
    {
        if (!Commands.IsEnabledDeveloperCommands || _nextFrameCapture is not { } capture)
        {
            return;
        }

        _nextFrameCapture = null;
        var started = CreateFolder(capture.Path);
        if (!started.IsError)
        {
            started = MetalFrameCapture.Start(capture.Path, _isLowPowerMode);
        }

        if (started.IsError)
        {
            capture.Finish(started);
            LogFrameCaptureFailed(_logger, capture.Path, started.Error.Message);
            return;
        }

        _startedFrameCapture = capture;
    }

    internal void StopFrameCapture()
    {
        if (!Commands.IsEnabledDeveloperCommands || _startedFrameCapture is not { } capture)
        {
            return;
        }

        _startedFrameCapture = null;
        MetalFrameCapture.Stop();
        if (!Directory.Exists(capture.Path) && !File.Exists(capture.Path))
        {
            var error = new Error(ErrorCode.FileUnwritable, "Metal stopped the capture without writing it.");
            capture.Finish(error);
            LogFrameCaptureFailed(_logger, capture.Path, error.Message);
            return;
        }

        capture.Finish(Result.Success);
        LogFrameCaptured(_logger, capture.Path);
    }

    private void EndFrameCaptures()
    {
        if (!Commands.IsEnabledDeveloperCommands)
        {
            return;
        }

        StopFrameCapture();
        if (_nextFrameCapture is not { } capture)
        {
            return;
        }

        _nextFrameCapture = null;
        var error = new Error(ErrorCode.Disposed, "The GPU device was disposed before the game drew a frame.");
        capture.Finish(error);
        LogFrameCaptureFailed(_logger, capture.Path, error.Message);
    }

    private static Result CreateFolder(string path)
    {
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            return Result.Success;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new Error(ErrorCode.FileUnwritable, $"'{path}': {e.Message}");
        }
    }

    [LoggerMessage(LogEventId.GpuFrameCaptured, LogLevel.Information, "Captured a frame for Xcode's Metal debugger: {Path}")]
    private static partial void LogFrameCaptured(ILogger logger, string path);

    [LoggerMessage(LogEventId.GpuFrameCaptureFailed, LogLevel.Warning, "The frame wasn't captured to {Path}. {Error}")]
    private static partial void LogFrameCaptureFailed(
        ILogger logger,
        string path,
        string error);
}
