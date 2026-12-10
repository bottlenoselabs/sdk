// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct UploadJob
{
    private readonly GpuUploads? _uploads;
    private readonly long _first;
    private readonly long _last;

    internal UploadJob(
        GpuUploads uploads,
        long first,
        long last)
    {
        _uploads = uploads;
        _first = first;
        _last = last;
    }

    public bool IsValid => _uploads != null;

    public bool IsDone => _uploads != null && _uploads.IsUploaded(_last);

    public Result Result => _uploads?.GetResult(_first, _last) ?? Result.Success;

    public Result Wait()
    {
        _uploads?.UploadUntil(_last);
        return Result;
    }
}
