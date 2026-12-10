// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public readonly record struct Loaded<T>
    where T : class, IDisposable
{
    public Loaded(T result, UploadJob uploadJob)
    {
        ArgumentNullException.ThrowIfNull(result);
        Result = result;
        UploadJob = uploadJob;
    }

    public Loaded(string error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    public T? Result { get; }

    public string? Error { get; }

    public UploadJob UploadJob { get; }
}
