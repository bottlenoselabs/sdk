// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents a context for transferring data to or from the GPU to the application.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="GpuCopyPass" /> instances are <b>not</b> pooled and must not be used or referenced after calling
///         <see cref="GpuRenderPass.End" />. To get a <see cref="GpuCopyPass" /> instance call
///         <see cref="GpuCommandBuffer.BeginCopyPass" />.
///     </para>
/// </remarks>
[PublicAPI]
public sealed unsafe class GpuCopyPass : IDisposable
{
    private SDL_GPUCopyPass* _handle;

    /// <summary>
    ///     Gets the <see cref="CommandBuffer" /> instance associated with the render pass.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="CommandBuffer" /> is <c>null</c> when <see cref="Disposable.IsDisposed" /> is <c>true</c>.
    ///     </para>
    /// </remarks>
    public GpuCommandBuffer CommandBuffer { get; }

    internal GpuCopyPass(GpuCommandBuffer commandBuffer)
    {
        CommandBuffer = commandBuffer;
    }

    /// <summary>
    ///     Uploads data to a data buffer.
    /// </summary>
    /// <param name="transferBuffer">The transfer buffer used as the source.</param>
    /// <param name="transferBufferOffset">The starting byte of the data in the transfer buffer.</param>
    /// <param name="dataBuffer">The data buffer used as the destination.</param>
    /// <param name="dataBufferOffset">The starting byte within the data buffer to upload data to.</param>
    /// <param name="dataBufferBytesCount">The size in bytes of the data to upload to the data buffer.</param>
    /// <param name="isCycled">
    ///     If <c>true</c>, cycles the data buffer if it is already bound. If <c>false</c>, does not cycle the
    ///     data buffer, overwriting the data.
    /// </param>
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

    /// <summary>
    ///     Uploads data to a texture, from its top left.
    /// </summary>
    /// <param name="transferBuffer">The transfer buffer used as the source.</param>
    /// <param name="transferBufferOffset">The starting byte of the data in the transfer buffer.</param>
    /// <param name="texture">The texture used as the destination.</param>
    /// <param name="textureWidth">The width of the texture.</param>
    /// <param name="textureHeight">The height of the texture.</param>
    /// <param name="textureDepth">The depth of the texture.</param>
    /// <param name="isCycled">
    ///     If <c>true</c>, cycles the texture if it is already bound. If <c>false</c>, does not cycle the texture, overwriting the data.
    /// </param>
    /// <param name="pixelsPerRow">
    ///     How many pixels there are from the start of a row to the start of the next one in the transfer buffer, if there's
    ///     something between them; or 0 if there isn't.
    /// </param>
    /// <param name="rowsPerLayer">
    ///     How many rows there are from the start of a layer or slice to the start of the next one in the transfer buffer, if
    ///     there's something between them; or 0 if there isn't.
    /// </param>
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

    /// <summary>
    ///     Uploads data to a part of a texture, such as one of its layers or mipmap levels.
    /// </summary>
    /// <param name="transferBuffer">The transfer buffer used as the source.</param>
    /// <param name="transferBufferOffset">The starting byte of the data in the transfer buffer.</param>
    /// <param name="destination">Where to upload to.</param>
    /// <param name="width">The number of pixels in each row to upload.</param>
    /// <param name="height">The number of rows to upload.</param>
    /// <param name="depth">The number of slices to upload, if it's a 3D texture.</param>
    /// <param name="isCycled">
    ///     If <c>true</c>, cycles the texture if it is already bound. If <c>false</c>, does not cycle the texture, overwriting the data.
    /// </param>
    /// <param name="pixelsPerRow">
    ///     How many pixels there are from the start of a row to the start of the next one in the transfer buffer, if there's
    ///     something between them; or 0 if there isn't.
    /// </param>
    /// <param name="rowsPerLayer">
    ///     How many rows there are from the start of a layer or slice to the start of the next one in the transfer buffer, if
    ///     there's something between them; or 0 if there isn't.
    /// </param>
    /// <exception cref="ArgumentNullException">
    ///     <paramref name="transferBuffer" /> or the texture of <paramref name="destination" /> is null.
    /// </exception>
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

        // SDL's code for Metal ignores both, as of SDL 3.4.20
        var isWithGaps = (pixelsPerRow != 0 && pixelsPerRow != width) || (rowsPerLayer != 0 && rowsPerLayer != height);
        if (isWithGaps && CommandBuffer.Device.Driver == GpuDriver.Metal)
        {
            UploadRowsToTexture(source, region, destination.Texture.Format, isCycled);
            return;
        }

        SDL_UploadToGPUTexture(_handle, &source, &region, isCycled);
    }

    /// <summary>
    ///     Copies data from one data buffer to another one.
    /// </summary>
    /// <param name="source">The data buffer to copy from.</param>
    /// <param name="sourceOffset">The starting byte of the data in <paramref name="source" />.</param>
    /// <param name="destination">The data buffer to copy to.</param>
    /// <param name="destinationOffset">The starting byte within <paramref name="destination" />.</param>
    /// <param name="bytesCount">The size in bytes of the data to copy.</param>
    /// <param name="isCycled">
    ///     If <c>true</c>, cycles the destination if it is already bound. If <c>false</c>, does not cycle it, overwriting the data.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="source" /> or <paramref name="destination" /> is null.</exception>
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

    /// <summary>
    ///     Copies pixels from one texture to another one of the same format. To change the size or the format, use
    ///     <see cref="GpuCommandBuffer.BlitTexture" />.
    /// </summary>
    /// <param name="source">Where to copy from.</param>
    /// <param name="destination">Where to copy to.</param>
    /// <param name="width">The number of pixels in each row to copy.</param>
    /// <param name="height">The number of rows to copy.</param>
    /// <param name="depth">The number of slices to copy, if they're 3D textures.</param>
    /// <param name="isCycled">
    ///     If <c>true</c>, cycles the destination if it is already bound. If <c>false</c>, does not cycle it, overwriting the data.
    /// </param>
    /// <exception cref="ArgumentNullException">The texture of <paramref name="source" /> or <paramref name="destination" /> is null.</exception>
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

    /// <summary>
    ///     Downloads data from a data buffer.
    /// </summary>
    /// <param name="dataBuffer">The data buffer used as the source.</param>
    /// <param name="dataBufferOffset">The starting byte of the data in the data buffer.</param>
    /// <param name="transferBuffer">
    ///     The transfer buffer used as the destination, from <see cref="GpuDevice.TryCreateDownloadTransferBuffer" />. The data is there
    ///     when the GPU is done with the command buffer: see <see cref="GpuCommandBuffer.TrySubmitWithFence" />.
    /// </param>
    /// <param name="transferBufferOffset">The starting byte within the transfer buffer to download data to.</param>
    /// <param name="bytesCount">The size in bytes of the data to download.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataBuffer" /> or <paramref name="transferBuffer" /> is null.</exception>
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

    /// <summary>
    ///     Downloads pixels from a texture. There's nothing between the rows in the transfer buffer.
    /// </summary>
    /// <param name="source">Where to download from.</param>
    /// <param name="width">The number of pixels in each row to download.</param>
    /// <param name="height">The number of rows to download.</param>
    /// <param name="transferBuffer">
    ///     The transfer buffer used as the destination, from <see cref="GpuDevice.TryCreateDownloadTransferBuffer" />. The pixels are there
    ///     when the GPU is done with the command buffer: see <see cref="GpuCommandBuffer.TrySubmitWithFence" />.
    /// </param>
    /// <param name="transferBufferOffset">The starting byte within the transfer buffer to download pixels to.</param>
    /// <param name="depth">The number of slices to download, if it's a 3D texture.</param>
    /// <exception cref="ArgumentNullException">
    ///     The texture of <paramref name="source" /> or <paramref name="transferBuffer" /> is null.
    /// </exception>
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

    /// <summary>
    ///     Ends the copy pass.
    /// </summary>
    public void End()
    {
        if (_handle == null)
        {
            return;
        }

        SDL_EndGPUCopyPass(_handle);
        _handle = null;
    }

    /// <summary>
    ///     Ends the copy pass, if it isn't already.
    /// </summary>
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

    // Each row on its own, so that there's nothing between the rows of an upload
    private void UploadRowsToTexture(
        SDL_GPUTextureTransferInfo source,
        SDL_GPUTextureRegion destination,
        GpuTextureFormat textureFormat,
        bool isCycled)
    {
        // Compressed formats have blocks of more than one row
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

                // Only the first one: cycling again would lose the rows before
                SDL_UploadToGPUTexture(_handle, &row, &rowDestination, isCycled && y == 0 && z == 0);
            }
        }
    }
}
