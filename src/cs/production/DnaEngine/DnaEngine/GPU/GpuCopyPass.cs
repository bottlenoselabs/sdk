// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed unsafe class GpuCopyPass : IDisposable
{
    private SDL_GPUCopyPass* _handle;

    public GpuCommandBuffer CommandBuffer { get; }

    internal GpuCopyPass(GpuCommandBuffer commandBuffer)
    {
        CommandBuffer = commandBuffer;
    }

    public void UploadToDataBuffer(
        GpuTransferBuffer? transferBuffer,
        int transferBufferOffset,
        GpuDataBuffer? dataBuffer,
        int dataBufferOffset,
        int dataBufferBytesCount,
        bool isCycled = false)
    {
        if (transferBuffer == null || dataBuffer == null)
        {
            return;
        }

        var bufferSourceLocation = default(SDL_GPUTransferBufferLocation);
        bufferSourceLocation.transfer_buffer = transferBuffer.HandleTyped;
        bufferSourceLocation.offset = (uint)transferBufferOffset;

        var bufferDestinationRegion = default(SDL_GPUBufferRegion);
        bufferDestinationRegion.buffer = dataBuffer.HandleTyped;
        bufferDestinationRegion.offset = (uint)dataBufferOffset;
        bufferDestinationRegion.size = (uint)dataBufferBytesCount;

        SDL_UploadToGPUBuffer(_handle, &bufferSourceLocation, &bufferDestinationRegion, isCycled);
    }

    public void UploadToTexture(
        GpuTransferBuffer? transferBuffer,
        int transferBufferOffset,
        GpuTexture? texture,
        int textureWidth,
        int textureHeight,
        int textureDepth = 1,
        bool isCycled = false,
        int pixelsPerRow = 0,
        int rowsPerLayer = 0)
    {
        if (transferBuffer == null || texture == null)
        {
            return;
        }

        UploadToTexture(
            transferBuffer,
            transferBufferOffset,
            new GpuTextureLocation { Texture = texture },
            textureWidth,
            textureHeight,
            textureDepth,
            isCycled,
            pixelsPerRow,
            rowsPerLayer);
    }

    public void UploadToTexture(
        GpuTransferBuffer? transferBuffer,
        int transferBufferOffset,
        in GpuTextureLocation destination,
        int width,
        int height,
        int depth = 1,
        bool isCycled = false,
        int pixelsPerRow = 0,
        int rowsPerLayer = 0)
    {
        ArgumentNullException.ThrowIfNull(transferBuffer);
        ArgumentNullException.ThrowIfNull(destination.Texture);

        var source = default(SDL_GPUTextureTransferInfo);
        source.transfer_buffer = transferBuffer.HandleTyped;
        source.offset = (uint)transferBufferOffset;
        source.pixels_per_row = (uint)pixelsPerRow;
        source.rows_per_layer = (uint)rowsPerLayer;
        var region = GetRegion(destination, width, height, depth);

        var isWithGaps = (pixelsPerRow != 0 && pixelsPerRow != width) || (rowsPerLayer != 0 && rowsPerLayer != height);
        if (isWithGaps && CommandBuffer.Device.Driver == GpuDriver.Metal)
        {
            UploadRowsToTexture(source, region, destination.Texture.Format, isCycled);
            return;
        }

        SDL_UploadToGPUTexture(_handle, &source, &region, isCycled);
    }

    public void CopyDataBuffer(
        GpuDataBuffer? source,
        int sourceOffset,
        GpuDataBuffer? destination,
        int destinationOffset,
        int bytesCount,
        bool isCycled = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        var sourceLocation = default(SDL_GPUBufferLocation);
        sourceLocation.buffer = source.HandleTyped;
        sourceLocation.offset = (uint)sourceOffset;
        var destinationLocation = default(SDL_GPUBufferLocation);
        destinationLocation.buffer = destination.HandleTyped;
        destinationLocation.offset = (uint)destinationOffset;
        SDL_CopyGPUBufferToBuffer(
            _handle,
            &sourceLocation,
            &destinationLocation,
            (uint)bytesCount,
            isCycled);
    }

    public void CopyTexture(
        in GpuTextureLocation source,
        in GpuTextureLocation destination,
        int width,
        int height,
        int depth = 1,
        bool isCycled = false)
    {
        ArgumentNullException.ThrowIfNull(source.Texture);
        ArgumentNullException.ThrowIfNull(destination.Texture);

        var sourceLocation = GetLocation(source);
        var destinationLocation = GetLocation(destination);
        SDL_CopyGPUTextureToTexture(
            _handle,
            &sourceLocation,
            &destinationLocation,
            (uint)width,
            (uint)height,
            (uint)depth,
            isCycled);
    }

    public void DownloadFromDataBuffer(
        GpuDataBuffer? dataBuffer,
        int dataBufferOffset,
        GpuTransferBuffer? transferBuffer,
        int transferBufferOffset,
        int bytesCount)
    {
        ArgumentNullException.ThrowIfNull(dataBuffer);
        ArgumentNullException.ThrowIfNull(transferBuffer);

        var source = default(SDL_GPUBufferRegion);
        source.buffer = dataBuffer.HandleTyped;
        source.offset = (uint)dataBufferOffset;
        source.size = (uint)bytesCount;
        var destination = default(SDL_GPUTransferBufferLocation);
        destination.transfer_buffer = transferBuffer.HandleTyped;
        destination.offset = (uint)transferBufferOffset;
        SDL_DownloadFromGPUBuffer(_handle, &source, &destination);
    }

    public void DownloadFromTexture(
        in GpuTextureLocation source,
        int width,
        int height,
        GpuTransferBuffer? transferBuffer,
        int transferBufferOffset = 0,
        int depth = 1)
    {
        ArgumentNullException.ThrowIfNull(source.Texture);
        ArgumentNullException.ThrowIfNull(transferBuffer);

        var sourceRegion = GetRegion(source, width, height, depth);
        var destination = default(SDL_GPUTextureTransferInfo);
        destination.transfer_buffer = transferBuffer.HandleTyped;
        destination.offset = (uint)transferBufferOffset;
        SDL_DownloadFromGPUTexture(_handle, &sourceRegion, &destination);
    }

    public void End()
    {
        if (_handle == null)
        {
            return;
        }

        SDL_EndGPUCopyPass(_handle);
        _handle = null;
    }

    public void Dispose()
    {
        End();
    }

    internal void Begin(SDL_GPUCopyPass* handle)
    {
        _handle = handle;
    }

    private static SDL_GPUTextureLocation GetLocation(in GpuTextureLocation location)
    {
        var result = default(SDL_GPUTextureLocation);
        result.texture = location.Texture.HandleTyped;
        result.mip_level = (uint)location.MipMapLevel;
        result.layer = (uint)location.Layer;
        result.x = (uint)location.X;
        result.y = (uint)location.Y;
        result.z = (uint)location.Z;
        return result;
    }

    private static SDL_GPUTextureRegion GetRegion(
        in GpuTextureLocation location,
        int width,
        int height,
        int depth)
    {
        var result = default(SDL_GPUTextureRegion);
        result.texture = location.Texture.HandleTyped;
        result.mip_level = (uint)location.MipMapLevel;
        result.layer = (uint)location.Layer;
        result.x = (uint)location.X;
        result.y = (uint)location.Y;
        result.z = (uint)location.Z;
        result.w = (uint)width;
        result.h = (uint)height;
        result.d = (uint)depth;
        return result;
    }

    private void UploadRowsToTexture(
        SDL_GPUTextureTransferInfo source,
        SDL_GPUTextureRegion destination,
        GpuTextureFormat textureFormat,
        bool isCycled)
    {
        var format = (SDL_GPUTextureFormat)textureFormat;
        var blockHeight = 1u;
        while (SDL_CalculateGPUTextureFormatSize(format, 1, blockHeight + 1, 1) == SDL_CalculateGPUTextureFormatSize(format, 1, 1, 1))
        {
            blockHeight++;
        }

        var pixelsPerRow = source.pixels_per_row == 0 ? destination.w : source.pixels_per_row;
        var rowsPerLayer = source.rows_per_layer == 0 ? destination.h : source.rows_per_layer;
        var bytesPerRow = SDL_CalculateGPUTextureFormatSize(format, pixelsPerRow, blockHeight, 1);
        var bytesPerLayer = SDL_CalculateGPUTextureFormatSize(format, pixelsPerRow, rowsPerLayer, 1);
        for (var z = 0u; z < destination.d; z++)
        {
            for (var y = 0u; y < destination.h; y += blockHeight)
            {
                var row = default(SDL_GPUTextureTransferInfo);
                row.transfer_buffer = source.transfer_buffer;
                row.offset = source.offset + (z * bytesPerLayer) + (y / blockHeight * bytesPerRow);
                var rowDestination = destination;
                rowDestination.y += y;
                rowDestination.z += z;
                rowDestination.h = Math.Min(blockHeight, destination.h - y);
                rowDestination.d = 1;

                SDL_UploadToGPUTexture(_handle, &row, &rowDestination, isCycled && y == 0 && z == 0);
            }
        }
    }
}
