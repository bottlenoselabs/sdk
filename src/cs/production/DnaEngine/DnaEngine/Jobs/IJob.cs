// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.ComponentModel;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public interface IJob
{
    void Execute();

    [EditorBrowsable(EditorBrowsableState.Never)]
    void ListJobData(ref JobDataList list);
}

[PublicAPI]
public interface IJob<TResult>
{
    TResult Execute();

    [EditorBrowsable(EditorBrowsableState.Never)]
    void ListJobData(ref JobDataList list);
}
