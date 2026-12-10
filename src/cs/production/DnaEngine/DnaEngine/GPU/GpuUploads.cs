// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal sealed partial class GpuUploads : IDisposable
{
    private const int Alignment = 16;

    private readonly GpuDevice _device;
    private readonly ILogger _logger;
    private readonly List<GpuUpload> _queue = [];
    private readonly List<GpuUploadStep> _steps = [];
    private readonly List<(long First, long Last)> _failed = [];
    private readonly Stack<GpuUploadList> _lists = [];
    private int _first;
    private int _firstUploaded;
    private long _queuedSequence;
    private long _uploadedSequence;
    private int _buildingCount;
    private bool _isDisposed;
    private GpuTransferBuffer? _staging;

    public GpuUploads(
        GpuDevice device,
        ILogger logger,
        int bytesPerFrame)
    {
        _device = device;
        _logger = logger;
        BytesPerFrame = Math.Max(bytesPerFrame, Alignment);
    }

    public int BytesPerFrame { get; }

    public bool IsEmpty => _first == _queue.Count;

    public UploadJobBuilder CreateBuilder()
    {
        _buildingCount++;
        return new UploadJobBuilder(this, _lists.Count > 0 ? _lists.Pop() : new GpuUploadList());
    }

    public UploadJob Schedule(GpuUploadList list)
    {
        _buildingCount = Math.Max(_buildingCount - 1, 0);
        var first = _queuedSequence + 1;
        foreach (var upload in list.Items)
        {
            _queue.Add(upload with { Sequence = ++_queuedSequence });
        }

        list.Items.Clear();
        list.Version++;
        _lists.Push(list);
        if (_isDisposed)
        {
            FailAll();
        }

        return new UploadJob(this, first, _queuedSequence);
    }

    public bool IsUploaded(long sequence)
    {
        return _uploadedSequence >= sequence;
    }

    public Result GetResult(long first, long last)
    {
        foreach (var (failedFirst, failedLast) in _failed)
        {
            if (failedFirst <= last && first <= failedLast)
            {
                return new Error(ErrorCode.NativeFunctionFailed, "The GPU couldn't take its data.");
            }
        }

        return Result.Success;
    }

    public void UploadFrame()
    {
        CheckBuilding();
        if (IsEmpty)
        {
            return;
        }

        Upload();
        ReleaseWhenEmpty();
    }

    public void UploadUntil(long sequence)
    {
        while (!IsEmpty && _uploadedSequence < sequence)
        {
            Upload();
        }

        ReleaseWhenEmpty();
    }

    public void Dispose()
    {
        _isDisposed = true;
        FailAll();
        _staging?.Dispose();
        _staging = null;
    }

    private static int Align(int offset)
    {
        return (offset + Alignment - 1) / Alignment * Alignment;
    }

    private void Upload()
    {
        var transferLength = PlanSteps();
        GpuTransferBuffer? temporaryBuffer = null;
        try
        {
            var isStaged = transferLength <= BytesPerFrame;
            if (transferLength > 0 &&
                ((isStaged && _staging == null && !_device.CreateUploadTransferBuffer(BytesPerFrame).TryGetValue(out _staging)) ||
                 (!isStaged && !_device.CreateUploadTransferBuffer(transferLength).TryGetValue(out temporaryBuffer))))
            {
                FailAll();
                return;
            }

            var transferBuffer = transferLength == 0 ? null : isStaged ? _staging : temporaryBuffer;
            if ((transferBuffer != null && !TryCopyToTransferBuffer(transferBuffer, isStaged)) || !TryRecord(transferBuffer))
            {
                FailAll();
                return;
            }

            FinishSteps();
        }
        finally
        {
            temporaryBuffer?.Dispose();
        }
    }

    private bool TryRecord(GpuTransferBuffer? transferBuffer)
    {
        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return false;
        }

        if (transferBuffer != null)
        {
            using var copyPass = commandBuffer.BeginCopyPass();
            foreach (var step in _steps)
            {
                var upload = _queue[step.Upload];
                if (upload.Buffer != null)
                {
                    copyPass.UploadToDataBuffer(transferBuffer, step.TransferOffset, upload.Buffer, upload.BufferOffset + step.Offset, step.Length);
                }
                else if (upload is { Texture: { } texture, IsGeneratingMipmaps: false })
                {
                    var location = new GpuTextureLocation { Texture = texture, MipMapLevel = upload.Level };
                    copyPass.UploadToTexture(transferBuffer, step.TransferOffset, location, upload.Width, upload.Height);
                }
            }

            copyPass.End();
        }

        foreach (var step in _steps)
        {
            if (_queue[step.Upload] is { Texture: { } texture, IsGeneratingMipmaps: true })
            {
                commandBuffer.GenerateMipmaps(texture);
            }
        }

        commandBuffer.Submit();
        return true;
    }

    private int PlanSteps()
    {
        _steps.Clear();
        var spent = 0L;
        var transferLength = 0L;
        var index = _first;
        var uploaded = _firstUploaded;
        while (index < _queue.Count && spent < BytesPerFrame)
        {
            var upload = _queue[index];
            var remaining = upload.Data.Length - uploaded;
            int length;
            if (upload.Buffer != null)
            {
                var available = BytesPerFrame - spent;
                var fitting = Math.Max((int)(available / Alignment * Alignment), Alignment);
                length = remaining <= available ? remaining : Math.Min(remaining, fitting);
                spent += length;
            }
            else
            {
                if (_steps.Count > 0 && spent + upload.Cost > BytesPerFrame)
                {
                    break;
                }

                length = remaining;
                spent += upload.Cost;
            }

            var transferOffset = Align((int)transferLength);
            if (_steps.Count > 0 && (long)transferOffset + length > int.MaxValue)
            {
                break;
            }

            _steps.Add(new GpuUploadStep(index, uploaded, length, transferOffset));
            transferLength = transferOffset + length;
            uploaded += length;
            if (uploaded == upload.Data.Length)
            {
                index++;
                uploaded = 0;
            }
        }

        return (int)transferLength;
    }

    private bool TryCopyToTransferBuffer(GpuTransferBuffer transferBuffer, bool isCycled)
    {
        var destination = transferBuffer.MapAsSpan(isCycled);
        if (destination.IsEmpty)
        {
            return false;
        }

        foreach (var step in _steps)
        {
            _queue[step.Upload].Data.Span.Slice(step.Offset, step.Length).CopyTo(destination[step.TransferOffset..]);
        }

        transferBuffer.Unmap();
        return true;
    }

    private void FinishSteps()
    {
        var last = _steps[^1];
        var isLastUploaded = last.Offset + last.Length == _queue[last.Upload].Data.Length;
        foreach (var step in _steps)
        {
            var upload = _queue[step.Upload];
            if (step.Offset + step.Length == upload.Data.Length)
            {
                _uploadedSequence = upload.Sequence;
                _queue[step.Upload] = default;
            }
        }

        _first = isLastUploaded ? last.Upload + 1 : last.Upload;
        _firstUploaded = isLastUploaded ? 0 : last.Offset + last.Length;
        _steps.Clear();
        if (_first > 64 && _first * 2 > _queue.Count)
        {
            _queue.RemoveRange(0, _first);
            _first = 0;
        }
    }

    private void FailAll()
    {
        if (!IsEmpty)
        {
            _failed.Add((_queue[_first].Sequence, _queuedSequence));
            LogUploadFailed(_logger, _queuedSequence - _queue[_first].Sequence + 1);
        }

        _uploadedSequence = _queuedSequence;
        _queue.Clear();
        _steps.Clear();
        _first = 0;
        _firstUploaded = 0;
    }

    private void ReleaseWhenEmpty()
    {
        if (!IsEmpty)
        {
            return;
        }

        _queue.Clear();
        _first = 0;
        _firstUploaded = 0;
        _staging?.Dispose();
        _staging = null;
    }

    private void CheckBuilding()
    {
        if (_buildingCount == 0)
        {
            return;
        }

        _buildingCount = 0;
        if (Checks.IsEnabled)
        {
            Checks.Fail(_logger, "An UploadJobBuilder that GpuDevice.UploadJob gave wasn't scheduled in the frame that it was made in. Call its Schedule after adding what it uploads.");
        }
    }

    [LoggerMessage(LogEventId.GpuUploadFailed, LogLevel.Error, "Uploading to the GPU failed, so the {Count} uploads that were left are lost")]
    private static partial void LogUploadFailed(ILogger logger, long count);
}
