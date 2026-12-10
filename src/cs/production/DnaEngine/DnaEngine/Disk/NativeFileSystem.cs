// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

public sealed unsafe class NativeFileSystem : Disposable
{
    private readonly ArenaNativeAllocator _filePathAllocator;
    private readonly Pool<NativeFile> _poolFile;

    internal NativeFileSystem(ILogger<NativeFileSystem> logger, bool isEnabledPoolLeakTracking)
    {
        _filePathAllocator = new ArenaNativeAllocator(1024);
        _poolFile = new Pool<NativeFile>(logger, () => new NativeFile(this), "Files", isEnabledTrackLeaks: isEnabledPoolLeakTracking);
    }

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

    public NativeFileQueue CreateQueue()
    {
        var handle = SDL_CreateAsyncIOQueue();
        if (handle == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_CreateAsyncIOQueue), isExceptionThrown: true);
        }

        return new NativeFileQueue(this, handle);
    }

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

    public bool TryLoadImage(
        string filePath,
        [NotNullWhen(true)] out Surface? surface,
        PixelFormat? desiredPixelFormat = null)
    {
        if (!CheckPixelFormat(desiredPixelFormat))
        {
            surface = null;
            return false;
        }

        var fullFilePath = GetFullFilePath(filePath);

        _filePathAllocator.Reset();
        var fullFilePathC = _filePathAllocator.AllocateCString(fullFilePath);
        var surfacePointer = SDL_LoadSurface(fullFilePathC);
        _filePathAllocator.Reset();
        return TryCreateSurface(surfacePointer, nameof(SDL_LoadSurface), desiredPixelFormat, out surface);
    }

    public bool TryLoadImage(
        NativeFile file,
        [NotNullWhen(true)] out Surface? surface,
        PixelFormat? desiredPixelFormat = null)
    {
        if (!CheckPixelFormat(desiredPixelFormat))
        {
            surface = null;
            return false;
        }

        var stream = SDL_IOFromMem((void*)file.Data, (ulong)file.Size);
        if (stream == null)
        {
            Error.NativeFunctionFailed(nameof(SDL_IOFromMem));
            surface = null;
            return false;
        }

        return TryCreateSurface(SDL_LoadSurface_IO(stream, true), nameof(SDL_LoadSurface_IO), desiredPixelFormat, out surface);
    }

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

    private static bool CheckPixelFormat(PixelFormat? desiredPixelFormat)
    {
        if (!Checks.IsEnabled || desiredPixelFormat == null ||
            (desiredPixelFormat.Value != PixelFormat.Unknown && Enum.IsDefined(desiredPixelFormat.Value)))
        {
            return true;
        }

        Checks.Fail($"NativeFileSystem.TryLoadImage converts an image to a pixel format that SDL has, and {desiredPixelFormat.Value} isn't one.");
        return false;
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
