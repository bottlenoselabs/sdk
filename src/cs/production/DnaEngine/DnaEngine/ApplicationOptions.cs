// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class ApplicationOptions : BaseOptions
{
    internal const string RecordInputVariable = "BOTTLENOSELABS_DNAENGINE_RECORD_INPUT";

    internal const string ReplayInputVariable = "BOTTLENOSELABS_DNAENGINE_REPLAY_INPUT";

    internal const string RandomSeedVariable = "BOTTLENOSELABS_DNAENGINE_RANDOM_SEED";

    internal const string JobWorkerThreadsVariable = "BOTTLENOSELABS_DNAENGINE_JOB_WORKER_THREADS";

    internal const string BackgroundJobThreadsVariable = "BOTTLENOSELABS_DNAENGINE_BACKGROUND_JOB_THREADS";

    public ILoggerFactory? LoggerFactory { get; set; }

    public bool? IsEnabledLogFile { get; set; }

    public bool IsEnabledCrashDialog { get; set; } = true;

    public bool IsEnabledCrashWatcher { get; set; } = true;

    public bool IsRecordingInput { get; set; } = Environment.GetEnvironmentVariable(RecordInputVariable) == "1";

    public string? ReplayInputPath { get; set; } =
        Environment.GetEnvironmentVariable(ReplayInputVariable) is { Length: > 0 } path ? path : null;

    public long? RandomSeed { get; set; } =
        long.TryParse(Environment.GetEnvironmentVariable(RandomSeedVariable), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
            ? seed
            : null;

    public int? JobWorkerThreadCount { get; set; } = GetCount(Environment.GetEnvironmentVariable(JobWorkerThreadsVariable));

    public int? BackgroundJobThreadCount { get; set; } = GetCount(Environment.GetEnvironmentVariable(BackgroundJobThreadsVariable));

    public string? LogDirectory { get; set; }

    public string? AssetsDirectory { get; set; }

    public bool? IsEnabledAssetHotReload { get; set; }

    public bool IsEnabledPoolLeakTracking { get; set; }

    public MemoryOptions Memory { get; set; } = new();

    public bool IsHidden { get; set; } = Environment.GetEnvironmentVariable("BOTTLENOSELABS_DNAENGINE_HIDDEN") == "1";

    public IReadOnlyList<string> StartCommands { get; set; } = GetStartCommands(Environment.GetCommandLineArgs());

    public LogLevel SdlLogLevel { get; set; } = LogLevel.Warning;

    public ApplicationOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
        LoggerFactory ??= NullLoggerFactory.Instance;
    }

    internal static ImmutableArray<string> GetStartCommands(ReadOnlySpan<string> arguments)
    {
        const string option = "--command";
        var commands = ImmutableArray.CreateBuilder<string>();
        for (var i = 0; i < arguments.Length; i++)
        {
            var argument = arguments[i];
            if (argument == option && i + 1 < arguments.Length)
            {
                commands.Add(arguments[++i]);
            }
            else if (argument.StartsWith(option + "=", StringComparison.Ordinal))
            {
                commands.Add(argument[(option.Length + 1)..]);
            }
        }

        return commands.ToImmutable();
    }

    private static int? GetCount(string? text)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && count > 0 ? count : null;
    }

    protected override void OnReset()
    {
    }
}
