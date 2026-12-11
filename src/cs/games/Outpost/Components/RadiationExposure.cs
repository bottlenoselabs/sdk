// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Outpost;

internal record struct RadiationExposure(
    Entity Source,
    TimeSpan UntilDose)
{
    public const int Dose = 6;
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
}
