// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed class UploadJobCheck(GpuDevice device)
{
    private const int Size = (TextureLoadingCheck.UploadBytesPerFrame * 3) + 1024;

    private readonly byte[] _data = CreateData();
    private GpuDataBuffer? _buffer;
    private UploadJob _uploadJob;
    private int _frameCount;

    public string Result { get; private set; } = "not started";

    public void UploadAsJob()
    {
        if (!device.TryCreateDataBuffer<byte>(Size, out _buffer, "Upload check"))
        {
            Result = "failed: the buffer wasn't created";
            return;
        }

        _frameCount = 0;
        Result = "uploading";
        _uploadJob = device.UploadJob().AddBuffer(_buffer, _data).Schedule();
    }

    public void Update()
    {
        if (!_uploadJob.IsValid || _buffer == null)
        {
            return;
        }

        _frameCount++;
        if (!_uploadJob.IsDone)
        {
            return;
        }

        var error = _uploadJob.Error;
        _uploadJob = default;
        using (_buffer)
        {
            Result = error != null ? $"failed: {error}" :
                Download(_buffer).AsSpan().SequenceEqual(_data) ? $"uploaded in {_frameCount} frames" :
                "the buffer on the GPU isn't what was uploaded";
        }

        _buffer = null;
    }

    private static byte[] CreateData()
    {
        var data = new byte[Size];
        new RandomNumbers(2).NextBytes(data);
        return data;
    }

    private byte[] Download(GpuDataBuffer buffer)
    {
        if (!device.TryCreateDownloadTransferBuffer(Size, out var transferBuffer))
        {
            throw new InvalidOperationException("Creating what the buffer is downloaded with failed.");
        }

        using (transferBuffer)
        {
            var commandBuffer = device.GetCommandBuffer();
            using (var copyPass = commandBuffer.BeginCopyPass())
            {
                copyPass.DownloadFromDataBuffer(buffer, 0, transferBuffer, 0, Size);
                copyPass.End();
            }

            if (!commandBuffer.TrySubmitWithFence(out var fence))
            {
                throw new InvalidOperationException("Submitting the download failed.");
            }

            using (fence)
            {
                if (!fence.TryWait())
                {
                    throw new InvalidOperationException("Waiting for the download failed.");
                }
            }

            var data = transferBuffer.MapAsSpan().ToArray();
            transferBuffer.Unmap();
            return data;
        }
    }
}
