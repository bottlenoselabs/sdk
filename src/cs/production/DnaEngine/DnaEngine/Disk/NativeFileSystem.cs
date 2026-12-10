// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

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

    public Result<NativeFile> LoadFile(string filePath)
    {
        var fullFilePath = GetFullFilePath(filePath);

        ulong dataSize;
        _filePathAllocator.Reset();
        var fullFilePathC = _filePathAllocator.AllocateCString(fullFilePath);
        var filePointer = SDL_LoadFile(fullFilePathC, &dataSize);
        _filePathAllocator.Reset();
        if (filePointer == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_LoadFile));
        }

        var file = CreateFile(fullFilePath, (IntPtr)filePointer, (int)dataSize);
        if (file == null)
        {
            return new Error(ErrorCode.OutOfRange, $"{fullFilePath} isn't loaded: every file in the pool is in use.");
        }

        return file;
    }

    public Result<NativeFileQueue> CreateQueue()
    {
        var handle = SDL_CreateAsyncIOQueue();
        if (handle == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_CreateAsyncIOQueue));
        }

        return new NativeFileQueue(this, handle);
    }

    public Result<AudioData> LoadAudio(string filePath)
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
            return Error.NativeFunctionFailed(nameof(SDL_LoadWAV));
        }

        return new AudioData(new AudioSpec(spec), data, (int)size);
    }

    public Result<Surface> LoadImage(
        string filePath,
        PixelFormat? desiredPixelFormat = null)
    {
        var pixelFormatResult = CheckPixelFormat(desiredPixelFormat);
        if (pixelFormatResult.IsError)
        {
            return pixelFormatResult.Error;
        }

        var fullFilePath = GetFullFilePath(filePath);

        _filePathAllocator.Reset();
        var fullFilePathC = _filePathAllocator.AllocateCString(fullFilePath);
        var surfacePointer = SDL_LoadSurface(fullFilePathC);
        _filePathAllocator.Reset();
        return CreateSurface(surfacePointer, nameof(SDL_LoadSurface), desiredPixelFormat);
    }

    public Result<Surface> LoadImage(
        NativeFile file,
        PixelFormat? desiredPixelFormat = null)
    {
        var pixelFormatResult = CheckPixelFormat(desiredPixelFormat);
        if (pixelFormatResult.IsError)
        {
            return pixelFormatResult.Error;
        }

        var stream = SDL_IOFromMem((void*)file.Data, (ulong)file.Size);
        if (stream == null)
        {
            return Error.NativeFunctionFailed(nameof(SDL_IOFromMem));
        }

        return CreateSurface(SDL_LoadSurface_IO(stream, true), nameof(SDL_LoadSurface_IO), desiredPixelFormat);
    }

    public Result<GpuGraphicsShader> LoadGraphicsShader(
        string filePath,
        GpuDevice device,
        GpuGraphicsShaderOptions options)
    {
        var fileResult = LoadFile(filePath);
        if (!fileResult.TryGetValue(out var file))
        {
            return fileResult.Error;
        }

        var optionsResult = options.SetFromFile(file);
        var shader = optionsResult.IsError ? optionsResult.Error : device.CreateGraphicsShader(options);
        file.Dispose();
        return shader;
    }

    public Result<GpuComputeShader> LoadComputeShader(
        string filePath,
        GpuDevice device,
        GpuComputeShaderOptions options)
    {
        var fileResult = LoadFile(filePath);
        if (!fileResult.TryGetValue(out var file))
        {
            return fileResult.Error;
        }

        var optionsResult = options.SetFromFile(file);
        var shader = optionsResult.IsError ? optionsResult.Error : device.CreateComputeShader(options);
        file.Dispose();
        return shader;
    }

    protected override void Dispose(bool isDisposing)
    {
        _poolFile.Dispose();
        _filePathAllocator.Dispose();
    }

    internal Result LoadFileAsync(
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
            return Error.NativeFunctionFailed(nameof(SDL_LoadFileAsync));
        }

        return Result.Success;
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

    private static Result CheckPixelFormat(PixelFormat? desiredPixelFormat)
    {
        if (desiredPixelFormat == null ||
            (desiredPixelFormat.Value != PixelFormat.Unknown && Enum.IsDefined(desiredPixelFormat.Value)))
        {
            return Result.Success;
        }

        if (Checks.IsEnabled)
        {
            Checks.Fail($"NativeFileSystem.LoadImage converts an image to a pixel format that SDL has, and {desiredPixelFormat.Value} isn't one.");
        }

        return new Error(ErrorCode.NotSupported, $"{desiredPixelFormat.Value} isn't a pixel format that SDL has.");
    }

    private static Result<Surface> CreateSurface(
        SDL_Surface* surfacePointer,
        string functionName,
        PixelFormat? desiredPixelFormat)
    {
        if (surfacePointer == null)
        {
            return Error.NativeFunctionFailed(functionName);
        }

        if (desiredPixelFormat is { } pixelFormat && surfacePointer->format != (SDL_PixelFormat)pixelFormat)
        {
            var convertedSurfacePointer = SDL_ConvertSurface(surfacePointer, (SDL_PixelFormat)pixelFormat);
            SDL_DestroySurface(surfacePointer);
            if (convertedSurfacePointer == null)
            {
                return Error.NativeFunctionFailed(nameof(SDL_ConvertSurface));
            }

            surfacePointer = convertedSurfacePointer;
        }

        return new Surface(surfacePointer);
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
