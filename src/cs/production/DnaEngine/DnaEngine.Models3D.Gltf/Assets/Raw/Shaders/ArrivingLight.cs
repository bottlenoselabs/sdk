// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.Assetyard.Shaders.Shader;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal record struct ArrivingLight(Vector3 DirectionToLight, Vector3 Color)
{
    private const float NearestDistance = 0.01f;

    public static ArrivingLight Create(ModelLight light, Vector3 surfacePosition)
    {
        if (light.Kind == ModelLight.Directional)
        {
            return new ArrivingLight(-light.Direction, light.Color);
        }

        var offsetToLight = light.Position - surfacePosition;
        var distance = Max(Length(offsetToLight), NearestDistance);
        var directionToLight = offsetToLight / distance;
        var color = light.Color * GetAmountAtDistance(distance, light.Range);
        if (light.Kind == ModelLight.Spot)
        {
            color *= GetAmountInCone(light, -directionToLight);
        }

        return new ArrivingLight(directionToLight, color);
    }

    private static float GetAmountAtDistance(float distance, float range)
    {
        var spreadOut = 1 / (distance * distance);
        var distanceInRanges = distance / range;
        var leftBeforeRange = Saturate(1 - Pow(distanceInRanges, 4));
        return spreadOut * leftBeforeRange * leftBeforeRange;
    }

    private static float GetAmountInCone(ModelLight light, Vector3 directionFromLight)
    {
        var cosineFromMiddle = Dot(light.Direction, directionFromLight);
        var amount = Saturate((cosineFromMiddle * light.ConeScale) + light.ConeOffset);
        return amount * amount;
    }
}
