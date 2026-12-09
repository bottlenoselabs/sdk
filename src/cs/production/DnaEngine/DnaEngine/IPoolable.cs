// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public interface IPoolable<TSelf>
    where TSelf : class, IPoolable<TSelf>
{
    Pool<TSelf> Pool { get; }

    void Initialize(Pool<TSelf> pool, PoolReturnDelegate<TSelf> poolReturn);

    void Reset();
}
