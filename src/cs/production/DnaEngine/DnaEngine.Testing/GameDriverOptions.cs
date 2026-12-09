// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Testing;

[PublicAPI]
public sealed class GameDriverOptions
{
    public IList<string> Arguments { get; init; } = [];

    public IDictionary<string, string?> Environment { get; init; } = new Dictionary<string, string?>();

    public string? WorkingDirectory { get; init; }

    public long RandomSeed { get; init; }

    public string? ReplayInputPath { get; init; }

    public TimeSpan FrameTime { get; init; } = TimeSpan.FromSeconds(1.0 / 60);

    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(1);
}
