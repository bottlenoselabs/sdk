// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.Assetyard.Shaders.Shader;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal record struct LitSurface(
    Vector3 Normal,
    Vector3 ScatteredColor,
    Vector3 MirroredColor,
    float Roughness)
{
    public static LitSurface Create(
        Vector3 normal,
        Vector3 baseColor,
        float metallic,
        float roughness)
    {
        var scatteredColor = baseColor * (1 - metallic);
        var mirroredColor = Lerp(new Vector3(0.04f), baseColor, metallic);
        var visibleRoughness = Clamp(roughness, 0.05f, 1);
        return new LitSurface(normal, scatteredColor, mirroredColor, visibleRoughness);
    }

    public readonly Vector3 GetLight(ArrivingLight light, Vector3 directionToCamera)
    {
        var lightOnSurface = light.Color * Saturate(Dot(Normal, light.DirectionToLight));
        var reflectedColor = ScatteredColor + GetReflection(light.DirectionToLight, directionToCamera);
        return lightOnSurface * reflectedColor;
    }

    public readonly Vector3 GetSurroundingLight(
        Vector3 directionToCamera,
        Vector3 skyColor,
        Vector3 groundColor)
    {
        var mirroredDirection = Reflect(-directionToCamera, Normal);
        var averageDirection = Lerp(mirroredDirection, Normal, Roughness);
        var scatteredLight = ScatteredColor * GetSurroundings(Normal, skyColor, groundColor);
        var mirroredLight = MirroredColor * GetSurroundings(averageDirection, skyColor, groundColor);
        return scatteredLight + mirroredLight;
    }

    private static Vector3 GetSurroundings(
        Vector3 direction,
        Vector3 skyColor,
        Vector3 groundColor)
    {
        var skyAmount = (direction.Y * 0.5f) + 0.5f;
        return Lerp(groundColor, skyColor, skyAmount);
    }

    private readonly Vector3 GetReflection(Vector3 directionToLight, Vector3 directionToCamera)
    {
        var halfwayDirection = Normalize(directionToLight + directionToCamera);
        var alpha = Roughness * Roughness;
        var alphaSquared = alpha * alpha;

        var halfwayCosine = Saturate(Dot(Normal, halfwayDirection));
        var spread = Lerp(1, alphaSquared, halfwayCosine * halfwayCosine);
        var mirrorAmount = alphaSquared / (spread * spread);

        var shadowing = GetShadowing(directionToLight, alpha) * GetShadowing(directionToCamera, alpha);

        var cameraCosine = Saturate(Dot(directionToCamera, halfwayDirection));
        var sideAmount = Pow(1 - cameraCosine, 5);
        var color = Lerp(MirroredColor, Vector3.One, sideAmount);
        return color * (mirrorAmount * 0.25f / shadowing);
    }

    private readonly float GetShadowing(Vector3 direction, float alpha)
    {
        var cosine = Saturate(Dot(Normal, direction));
        return Lerp(alpha * 0.5f, 1, cosine);
    }
}
