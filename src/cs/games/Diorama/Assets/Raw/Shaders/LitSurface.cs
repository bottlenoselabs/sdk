// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using static bottlenoselabs.Assetyard.Shaders.Shader;

/// <summary>
///     What a pixel of a model is made of, and how light looks on it. Change the light while the game runs, to see hot reload.
/// </summary>
internal record struct LitSurface(
    Vector3 Normal,
    Vector3 ScatteredColor,
    Vector3 MirroredColor,
    float Roughness)
{
    private static readonly Vector3 DirectionToSun = Vector3.Normalize(new Vector3(0.5f, 0.8f, 0.6f));
    private static readonly Vector3 SunColor = new(1.6f, 1.5f, 1.3f);
    private static readonly Vector3 SkyColor = new(0.45f, 0.55f, 0.7f);
    private static readonly Vector3 GroundColor = new(0.2f, 0.18f, 0.15f);

    /// <summary>
    ///     Creates one from a material's values. Metals only mirror, in their own color. Everything else mirrors a little, and scatters the
    ///     rest.
    /// </summary>
    public static LitSurface Create(
        Vector3 normal,
        Vector3 baseColor,
        float metallic,
        float roughness)
    {
        var scatteredColor = baseColor * (1 - metallic);
        var mirroredColor = Lerp(new Vector3(0.04f), baseColor, metallic);
        // Without any roughness, the sun's reflection would be too small to see
        var visibleRoughness = Clamp(roughness, 0.05f, 1);
        return new LitSurface(normal, scatteredColor, mirroredColor, visibleRoughness);
    }

    /// <summary>
    ///     Gets the light of the sun that goes to the camera.
    /// </summary>
    public readonly Vector3 GetSunLight(Vector3 directionToCamera)
    {
        var sunLight = SunColor * Saturate(Dot(Normal, DirectionToSun));
        var reflectedColor = ScatteredColor + GetSunReflection(directionToCamera);
        return sunLight * reflectedColor;
    }

    /// <summary>
    ///     Gets the light of the sky and the ground that goes to the camera.
    /// </summary>
    public readonly Vector3 GetSurroundingLight(Vector3 directionToCamera)
    {
        // A rough surface mirrors what's all around its normal, and a smooth one what's in one direction
        var mirroredDirection = Reflect(-directionToCamera, Normal);
        var averageDirection = Lerp(mirroredDirection, Normal, Roughness);
        var scatteredLight = ScatteredColor * GetSurroundings(Normal);
        var mirroredLight = MirroredColor * GetSurroundings(averageDirection);
        return scatteredLight + mirroredLight;
    }

    // The light from the sky and the ground, from one direction
    private static Vector3 GetSurroundings(Vector3 direction)
    {
        var skyAmount = (direction.Y * 0.5f) + 0.5f;
        return Lerp(GroundColor, SkyColor, skyAmount);
    }

    // How much of the sun the surface mirrors (GGX): a small bright spot when it's smooth, a large dim one when it's rough
    private readonly Vector3 GetSunReflection(Vector3 directionToCamera)
    {
        // The surface is made of tiny mirrors. Those that face halfway between the sun and the camera mirror the one to the other
        var halfwayDirection = Normalize(DirectionToSun + directionToCamera);
        var alpha = Roughness * Roughness;
        var alphaSquared = alpha * alpha;

        // How many of them do
        var halfwayCosine = Saturate(Dot(Normal, halfwayDirection));
        var spread = Lerp(1, alphaSquared, halfwayCosine * halfwayCosine);
        var mirrorAmount = alphaSquared / (spread * spread);

        // How many aren't in the shadow of others, or behind them
        var shadowing = GetShadowing(DirectionToSun, alpha) * GetShadowing(directionToCamera, alpha);

        // Everything mirrors more when it's seen from the side (Fresnel)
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
