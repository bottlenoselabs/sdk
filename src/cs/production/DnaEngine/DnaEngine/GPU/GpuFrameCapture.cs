// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public sealed class GpuFrameCapture
{
    internal GpuFrameCapture(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public bool IsDone { get; private set; }

    public Result Result { get; private set; }

    internal void Finish(Result result)
    {
        Result = result;
        IsDone = true;
    }
}
