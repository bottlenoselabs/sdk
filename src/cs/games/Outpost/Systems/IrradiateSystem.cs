// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Outpost;

internal partial struct IrradiateSystem : ISystem
{
    public ReadOnlyComponents<Reactor> Reactors;

    public void Execute(
        ref Health health,
        ref RadiationExposure exposure,
        in FrameTime time)
    {
        if (!Reactors.Get(exposure.Source).IsRadiating)
        {
            exposure.UntilDose = RadiationExposure.Interval;
            return;
        }

        exposure.UntilDose -= time.DeltaTime;
        if (exposure.UntilDose <= TimeSpan.Zero)
        {
            exposure.UntilDose += RadiationExposure.Interval;
            health.Hurt(RadiationExposure.Dose);
        }
    }
}
