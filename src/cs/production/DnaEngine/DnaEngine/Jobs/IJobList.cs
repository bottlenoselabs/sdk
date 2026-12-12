// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

internal interface IJobList
{
    int Reserve(int threadCount, int batchCount);

    void BeginBatch(int thread);

    void EndBatch(int thread, int segment);
}
