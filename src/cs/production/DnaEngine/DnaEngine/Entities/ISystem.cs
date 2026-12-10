// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.ComponentModel;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public interface ISystem
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    void DescribeQuery(ref SystemQueryBuilder query);

    [EditorBrowsable(EditorBrowsableState.Never)]
    void ExecuteChunk(in SystemChunk chunk);

    [EditorBrowsable(EditorBrowsableState.Never)]
    void ListJobData(ref JobDataList list);
}
