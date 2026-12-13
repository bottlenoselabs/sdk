// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.Sdk.Game.Dna.Framework.Memory;

[InlineArray(MaximumCount)]
internal struct MemoryOptionsBudgets
{
    public const int MaximumCount = MemoryInstanceBudgets.MaximumCount - MemoryManager.DefaultBudgetCount;

    private MemoryBudgetOptions _first;
}
