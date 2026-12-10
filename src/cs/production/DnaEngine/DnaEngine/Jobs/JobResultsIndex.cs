// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal static class JobResultsIndex
{
    private static int _count = -1;

    public static int Next()
    {
        return Interlocked.Increment(ref _count);
    }
}

internal static class JobResultsIndex<TResult>
{
    public static readonly int Value = JobResultsIndex.Next();
}
