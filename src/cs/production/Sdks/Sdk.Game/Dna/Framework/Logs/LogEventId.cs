// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Logs;

internal static class LogEventId
{
    public const int NativeFunctionFailed = 0;
    public const int NativeLog = 1;
    public const int LogFileFailed = 2;
    public const int InputRecordingFailed = 3;
    public const int ReplayOfOtherApplication = 4;
    public const int CheckFailed = 5;
    public const int ReplayOpenFailed = 6;
    public const int CrashWatcherFailed = 7;

    public const int JobsStarted = 40;
    public const int JobFailed = 41;
    public const int ReplayDiverged = 42;

    public const int AssetsWatching = 20;
    public const int AssetsWatchFailed = 21;
    public const int ShaderReloaded = 22;
    public const int ShaderReloadFailed = 23;
    public const int PipelineRebuildFailed = 24;
    public const int ShaderLoadFailed = 25;
    public const int UniformSizeWrong = 26;
    public const int TextureLoadFailed = 27;
    public const int TextureReloaded = 28;
    public const int TextureReloadFailed = 29;
    public const int TextureDecompressed = 30;
    public const int GpuUploadFailed = 31;
    public const int GpuFrameCaptured = 32;
    public const int GpuFrameCaptureFailed = 33;

    public const int TextsLanguage = 50;
    public const int TextsLoadFailed = 51;
    public const int TextsMissing = 52;
    public const int TextMissing = 53;

    public const int MemorySizeRaised = 60;
    public const int MemorySizeLowered = 61;
    public const int MemoryOverBudget = 62;

    public const int PoolDisposed = 10;
    public const int PoolObjectCreated = 11;
    public const int PoolObjectLeased = 12;
    public const int PoolObjectReturned = 13;
    public const int PoolObjectLeaked = 14;
}
