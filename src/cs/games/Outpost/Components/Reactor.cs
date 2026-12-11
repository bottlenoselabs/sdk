// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

internal record struct Reactor(
    float Temperature,
    int VentCount)
{
    public const float MaximumTemperature = 1200;
    private const float OverheatingTemperature = 1000;
    private const float RadiatingTemperature = 1100;
    private const float Heating = 4;
    private const float VentCooling = 180;
    private const float LowestTemperature = 420;

    public readonly bool IsOverheating => Temperature > OverheatingTemperature;

    public readonly bool IsRadiating => Temperature >= RadiatingTemperature;

    public void Heat(float seconds)
    {
        Temperature = Math.Min(Temperature + (Heating * seconds), MaximumTemperature);
    }

    public void Vent()
    {
        Temperature = Math.Max(Temperature - VentCooling, LowestTemperature);
        VentCount++;
    }
}
