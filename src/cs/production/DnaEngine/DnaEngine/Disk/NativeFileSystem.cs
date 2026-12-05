// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Represents a file system using SDL.
/// </summary>
/// <remarks>
///     <para>
///         It's recommended to use <see cref="NativeFileSystem" /> instead of .NET's APIs for IO because
///         <see cref="NativeFileSystem" /> uses SDL internally which is guaranteed to be work across SDL platforms.
///     </para>
/// </remarks>
public sealed unsafe class NativeFileSystem : Disposable
{
    private readonly ArenaNativeAllocator _filePathAllocator;
    private readonly Pool<NativeFile> _poolFile;

    internal NativeFileSystem(ILogger<NativeFileSystem> logger, bool isEnabledPoolLeakTracking)
    {
        _filePathAllocator = new ArenaNativeAllocator(1024);
        _poolFile = new Pool<NativeFile>(logger, () => new NativeFile(this), "Files", isEnabledTrackLeaks: isEnabledPoolLeakTracking);
    }

    /// <summary>
    ///     Attempts to load a file given a specified file path.
    /// </summary>
    /// <param name="filePath">
    ///     The path to the file. If the path is relative, it is assumed to be relative to
    ///     <see cref="AppContext.BaseDirectory" />.
    /// </param>
    /// <param name="file">The resulting file if successfully loaded; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the file was successfully loaded; otherwise, <c>false</c>.</returns>
    /// <remarks>
    ///     <para>
    ///         <see cref="TryLoadFile" /> is not thread safe.
    ///     </para>
    /// </remarks>
    public bool TryLoadFile(
        string filePath,
        out NativeFile file)
    {
        var fullFilePath = GetFullFilePath(filePath);

        ulong dataSize;
        _filePathAllocator.Reset();
        var fullFilePathC = _filePathAllocator.AllocateCString(fullFilePath);
        var filePointer = SDL_LoadFile(fullFilePathC, &dataSize);
        _filePathAllocator.Reset();
        if (filePointer == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_LoadFile));
            file = null!;
            return false;
        }

        var createdFile = CreateFile(fullFilePath, (IntPtr)filePointer, (int)dataSize);
        file = createdFile!;
        return createdFile != null;
    }

    /// <summary>
    ///     Creates a queue that loads files in the background.
    /// </summary>
    /// <returns>The queue.</returns>
    /// <exception cref="NativeFunctionFailedException">Native function failed.</exception>
    public NativeFileQueue CreateQueue()
    {
        var handle = SDL_CreateAsyncIOQueue();
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateAsyncIOQueue), isExceptionThrown: true);
        }

        return new NativeFileQueue(this, handle);
    }

    /// <summary>
    ///     Attempts to load the sound of a WAV file.
    /// </summary>
    /// <param name="filePath">
    ///     The path to the file. If the path is relative, it is assumed to be relative to
    ///     <see cref="AppContext.BaseDirectory" />.
    /// </param>
    /// <param name="audio">The sound if successfully loaded; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the sound was successfully loaded; otherwise, <c>false</c>.</returns>
    /// <remarks>
    ///     <para>
    ///         <see cref="TryLoadAudio" /> is not thread safe.
    ///     </para>
    /// </remarks>
    public bool TryLoadAudio(string filePath, [NotNullWhen(true)] out AudioData? audio)
    {
        SDL_AudioSpec spec;
        byte* data;
        uint size;
        _filePathAllocator.Reset();
        var filePathC = _filePathAllocator.AllocateCString(GetFullFilePath(filePath));
        bool isSuccess = SDL_LoadWAV(filePathC, &spec, &data, &size);
        _filePathAllocator.Reset();
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_LoadWAV));
            audio = null;
            return false;
        }

        audio = new AudioData(new AudioSpec(spec), data, (int)size);
        return true;
    }

    /// <summary>
    ///     Attempts to load a file as an image and create a new <see cref="Surface" /> instance given the specified
    ///     file path.
    /// </summary>
    /// <param name="filePath">
    ///     The path to the file. If the path is relative, it is assumed to be relative to
    ///     <see cref="AppContext.BaseDirectory" />.
    /// </param>
    /// <param name="surface">The resulting surface if successfully loaded; otherwise, <c>null</c>.</param>
    /// <param name="desiredPixelFormat">
    ///     The desired pixel format of the image. If the image after loaded is not already in this pixel format, the
    ///     image will attempt to be converted to this pixel format. Use <c>null</c> to disable conversion and have the
    ///     image in the same pixel format as the file format.
    /// </param>
    /// <returns><c>true</c> if the image was successfully loaded; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentException">Invalid <paramref name="desiredPixelFormat" />.</exception>
    /// <remarks>
    ///     <para>
    ///         Loads BMP and PNG files.
    ///     </para>
    ///     <para>
    ///         <see cref="TryLoadImage(string, out Surface?, PixelFormat?)" /> is not thread safe.
    ///     </para>
    /// </remarks>
    public bool TryLoadImage(
        string filePath,
        [NotNullWhen(true)] out Surface? surface,
        PixelFormat? desiredPixelFormat = null)
    {
        ThrowIfInvalid(desiredPixelFormat);
        var fullFilePath = GetFullFilePath(filePath);

        _filePathAllocator.Reset();
        var fullFilePathC = _filePathAllocator.AllocateCString(fullFilePath);
        var surfacePointer = SDL_LoadSurface(fullFilePathC);
        _filePathAllocator.Reset();
        return TryCreateSurface(surfacePointer, nameof(SDL_LoadSurface), desiredPixelFormat, out surface);
    }

    /// <summary>
    ///     Attempts to create a new <see cref="Surface" /> instance from an image file that's loaded already, such as with a
    ///     <see cref="NativeFileQueue" />.
    /// </summary>
    /// <param name="file">The file. It isn't needed for the surface anymore after this.</param>
    /// <param name="surface">The resulting surface if the file is an image; otherwise, <c>null</c>.</param>
    /// <param name="desiredPixelFormat">
    ///     The desired pixel format of the image. Use <c>null</c> to have the image in the same pixel format as the file format.
    /// </param>
    /// <returns><c>true</c> if the file is an image; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentException">Invalid <paramref name="desiredPixelFormat" />.</exception>
    /// <remarks>
    ///     <para>
    ///         Reads BMP and PNG files.
    ///     </para>
    /// </remarks>
    public bool TryLoadImage(
        NativeFile file,
        [NotNullWhen(true)] out Surface? surface,
        PixelFormat? desiredPixelFormat = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        ThrowIfInvalid(desiredPixelFormat);
        var stream = SDL_IOFromMem((void*)file.Data, (ulong)file.Size);
        if (stream == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_IOFromMem));
            surface = null;
            return false;
        }

        return TryCreateSurface(SDL_LoadSurface_IO(stream, true), nameof(SDL_LoadSurface_IO), desiredPixelFormat, out surface);
    }

    /// <summary>
    ///     Attempts to load a file as a graphics shader and create a new <see cref="GpuGraphicsShader" /> instance
    ///     using the specified file path.
    /// </summary>
    /// <param name="filePath">
    ///     The path to the file. If the path is relative, it is assumed to be relative to
    ///     <see cref="AppContext.BaseDirectory" />.
    /// </param>
    /// <param name="device">The <see cref="GpuDevice" /> instance.</param>
    /// <param name="options">The <see cref="GpuGraphicsShaderOptions" /> instance.</param>
    /// <param name="shader">If successful, a new <see cref="GpuGraphicsShader" /> instance; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was successfully created; otherwise, <c>false</c>.</returns>
    public bool TryLoadGraphicsShader(
        string filePath,
        GpuDevice device,
        GpuGraphicsShaderOptions options,
        [NotNullWhen(true)] out GpuGraphicsShader? shader)
    {
        if (!TryLoadFile(filePath, out var file))
        {
            shader = null;
            return false;
        }

        if (!options.TrySetFromFile(file))
        {
            shader = null;
            file.Dispose();
            return false;
        }

        if (!device.TryCreateGraphicsShader(options, out shader))
        {
            shader = null;
            file.Dispose();
            return false;
        }

        file.Dispose();
        return true;
    }

    /// <summary>
    ///     Attempts to load a file as a compute shader and create a new <see cref="GpuComputeShader" /> instance
    ///     using the specified file path.
    /// </summary>
    /// <param name="filePath">
    ///     The path to the file. If the path is relative, it is assumed to be relative to
    ///     <see cref="AppContext.BaseDirectory" />.
    /// </param>
    /// <param name="device">The <see cref="GpuDevice" /> instance.</param>
    /// <param name="options">The <see cref="GpuComputeShaderOptions" /> instance.</param>
    /// <param name="shader">If successful, a new <see cref="GpuComputeShader" /> instance; otherwise, <c>null</c>.</param>
    /// <returns><c>true</c> if the shader was successfully created; otherwise, <c>false</c>.</returns>
    public bool TryLoadComputeShader(
        string filePath,
        GpuDevice device,
        GpuComputeShaderOptions options,
        [NotNullWhen(true)] out GpuComputeShader? shader)
    {
        if (!TryLoadFile(filePath, out var file))
        {
            shader = null;
            return false;
        }

        if (!options.TrySetFromFile(file))
        {
            shader = null;
            file.Dispose();
            return false;
        }

        if (!device.TryCreateComputeShader(options, out shader))
        {
            shader = null;
            file.Dispose();
            return false;
        }

        file.Dispose();
        return true;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        _poolFile.Dispose();
        _filePathAllocator.Dispose();
    }

    internal bool TryLoadFileAsync(
        string filePath,
        SDL_AsyncIOQueue* queue,
        IntPtr id)
    {
        _filePathAllocator.Reset();
        var filePathC = _filePathAllocator.AllocateCString(GetFullFilePath(filePath));
        bool isSuccess = SDL_LoadFileAsync(filePathC, queue, (void*)id);
        _filePathAllocator.Reset();
        if (!isSuccess)
        {
            Error.NativeFunctionFailed(nameof(SDL_LoadFileAsync));
        }

        return isSuccess;
    }

    // Takes over the data. It's null if the file system is disposed
    internal NativeFile? CreateFile(
        string filePath,
        IntPtr data,
        int size)
    {
        var file = _poolFile.GetOrCreate();
        if (file == null)
        {
            SDL_free((void*)data);
            return null;
        }

        file.Set(GetFullFilePath(filePath), data, size);
        return file;
    }

    private static void ThrowIfInvalid(PixelFormat? desiredPixelFormat)
    {
        if (desiredPixelFormat != null &&
            (desiredPixelFormat.Value == PixelFormat.Unknown || !Enum.IsDefined(desiredPixelFormat.Value)))
        {
            throw new ArgumentException("Invalid desired pixel format.");
        }
    }

    private static bool TryCreateSurface(
        SDL_Surface* surfacePointer,
        string functionName,
        PixelFormat? desiredPixelFormat,
        [NotNullWhen(true)] out Surface? surface)
    {
        surface = null;
        if (surfacePointer == null)
        {
            Error.NativeFunctionFailed(functionName);
            return false;
        }

        if (desiredPixelFormat is { } pixelFormat && surfacePointer->format != (SDL_PixelFormat)pixelFormat)
        {
            var convertedSurfacePointer = SDL_ConvertSurface(surfacePointer, (SDL_PixelFormat)pixelFormat);
            SDL_DestroySurface(surfacePointer);
            if (convertedSurfacePointer == null)
            {
                Error.NativeFunctionFailed(nameof(SDL_ConvertSurface));
                return false;
            }

            surfacePointer = convertedSurfacePointer;
        }

        surface = new Surface(surfacePointer);
        return true;
    }

    private static string GetFullFilePath(string filePath)
    {
        var fullFilePath = filePath;
        if (!Path.IsPathRooted(filePath))
        {
            fullFilePath = Path.Combine(AppContext.BaseDirectory, filePath);
        }

        return fullFilePath;
    }
}
