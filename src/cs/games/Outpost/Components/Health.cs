// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

internal record struct Health(int Value)
{
    public const int Maximum = 100;
    private const int Low = 40;
    private const int Least = 10;

    public readonly bool IsLow => Value < Low;

    public void Hurt(int damage)
    {
        Value = Math.Max(Value - damage, Least);
    }

    public void Heal(int amount)
    {
        Value = Math.Min(Value + amount, Maximum);
    }
}
