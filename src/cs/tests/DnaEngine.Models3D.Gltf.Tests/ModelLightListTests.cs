// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using Microsoft.Extensions.Logging.Abstractions;

namespace bottlenoselabs.DnaEngine.Models3D.Gltf.Tests;

public sealed class ModelLightListTests
{
    private static readonly Rgba32F Warm = new(1, 0.5f, 0.25f, 1);
    private static readonly Vector3 Downwards = Vector3.Normalize(new Vector3(1, -2, 0.5f));
    private static readonly Vector3 Position = new(5, 6, 7);
    private static readonly Matrix4x4 TurnedAndScaled = Matrix4x4.CreateScale(3) * Matrix4x4.CreateWorld(Position, Downwards, Vector3.UnitY);

    [Fact]
    public void ADirectionalLightShinesTheWayItsEntityFaces()
    {
        var lights = new ModelLightList();
        lights.Add(new DirectionalLight(Warm, 2), TurnedAndScaled);

        var light = Assert.Single(lights.AsSpan().ToArray());
        Assert.Equal(ModelLight.Directional, light.Kind);
        Assert.Equal(new Vector3(2, 1, 0.5f), light.Color);
        AssertClose(Downwards, light.Direction);
    }

    [Fact]
    public void APointLightIsWhereItsEntityIs()
    {
        var lights = new ModelLightList();
        lights.Add(new PointLight(Warm, 4, 12), TurnedAndScaled);

        var light = Assert.Single(lights.AsSpan().ToArray());
        Assert.Equal(ModelLight.Point, light.Kind);
        Assert.Equal(new Vector3(4, 2, 1), light.Color);
        Assert.Equal(Position, light.Position);
        Assert.Equal(12, light.Range);
    }

    [Fact]
    public void ASpotLightIsFullInsideItsInnerAngleAndGoneAtItsOuterAngle()
    {
        var lights = new ModelLightList();
        lights.Add(new SpotLight(Warm, 1, 20, 0.2f, 0.5f), TurnedAndScaled);

        var light = Assert.Single(lights.AsSpan().ToArray());
        Assert.Equal(ModelLight.Spot, light.Kind);
        Assert.Equal(Position, light.Position);
        Assert.Equal(20, light.Range);
        AssertClose(Downwards, light.Direction);
        Assert.Equal(1, GetAmountInCone(light, 0.2f), 0.0001f);
        Assert.Equal(0, GetAmountInCone(light, 0.5f), 0.0001f);
        Assert.InRange(GetAmountInCone(light, 0.35f), 0.1f, 0.9f);
        Assert.True(GetAmountInCone(light, 0.1f) > 1);
        Assert.True(GetAmountInCone(light, 0.6f) < 0);
    }

    [Theory]
    [InlineData(0.3f, 0.3f)]
    [InlineData(0.5f, 0.3f)]
    public void ASpotLightWhoseInnerAngleIsNotInsideItsOuterAngleEndsAtItsOuterAngle(float innerAngle, float outerAngle)
    {
        var lights = new ModelLightList();
        lights.Add(new SpotLight(Warm, 1, 20, innerAngle, outerAngle), Matrix4x4.Identity);

        var light = Assert.Single(lights.AsSpan().ToArray());
        Assert.True(float.IsFinite(light.ConeScale) && float.IsFinite(light.ConeOffset));
        Assert.True(GetAmountInCone(light, outerAngle - 0.01f) > 1);
        Assert.True(GetAmountInCone(light, outerAngle + 0.01f) < 0);
    }

    [Fact]
    public void LightsThatLightNothingAreLeftOut()
    {
        var lights = new ModelLightList();
        foreach (var intensity in new[] { 0, -1, float.NaN })
        {
            lights.Add(new DirectionalLight(Warm, intensity), Matrix4x4.Identity);
            lights.Add(new PointLight(Warm, intensity, 10), Matrix4x4.Identity);
            lights.Add(new SpotLight(Warm, intensity, 10, 0, 0.5f), Matrix4x4.Identity);
        }

        foreach (var range in new[] { 0, -1, float.NaN })
        {
            lights.Add(new PointLight(Warm, 1, range), Matrix4x4.Identity);
            lights.Add(new SpotLight(Warm, 1, range, 0, 0.5f), Matrix4x4.Identity);
        }

        var flat = Matrix4x4.CreateScale(1, 1, 0);
        lights.Add(new DirectionalLight(Warm, 1), flat);
        lights.Add(new SpotLight(Warm, 1, 10, 0, 0.5f), flat);
        Assert.Equal(0, lights.Count);

        lights.Add(new PointLight(Warm, 1, 10), flat);
        Assert.Equal(1, lights.Count);
    }

    [Fact]
    public void KeepsAsManyLightsAsItIsGiven()
    {
        var lights = new ModelLightList();
        for (var i = 0; i < 100; i++)
        {
            lights.Add(new PointLight(Warm, 1, i + 1), Matrix4x4.Identity);
        }

        Assert.Equal(100, lights.Count);
        Assert.True(lights.Capacity >= 100);
        Assert.Equal(Enumerable.Range(1, 100).Select(i => (float)i), lights.AsSpan().ToArray().Select(light => light.Range));

        lights.Clear();
        Assert.Equal(0, lights.Count);
        Assert.True(lights.AsSpan().IsEmpty);
    }

    [Fact]
    public void TakesTheLightsOfAWorldThatHaveATransform()
    {
        using var jobs = new Jobs(NullLogger.Instance, workerThreadCount: 1, backgroundThreadCount: 1);
        using var world = new World(jobs, NullLogger.Instance);
        var lamp = world.Create(new Transform3D(Matrix4x4.CreateTranslation(0, 3, 0)), new StringName("Lamp"u8));
        var bulb = world.Create(new Transform3D(Matrix4x4.CreateTranslation(1, 0, 0)), new PointLight(Warm, 1, 5));
        world.SetParent(bulb, lamp);
        _ = world.Create(new Transform3D(TurnedAndScaled), new DirectionalLight(Warm, 1));
        _ = world.Create(new Transform3D(TurnedAndScaled), new SpotLight(Warm, 1, 8, 0, 0.5f));
        _ = world.Create(new PointLight(Warm, 1, 99));
        world.RunSystems();

        var lights = new ModelLightList();
        world.Run(new AddDirectionalLightsSystem { Lights = lights });
        world.Run(new AddPointLightsSystem { Lights = lights });
        world.Run(new AddSpotLightsSystem { Lights = lights });

        var kinds = lights.AsSpan().ToArray().Select(light => light.Kind);
        Assert.Equal([ModelLight.Directional, ModelLight.Point, ModelLight.Spot], kinds);
        Assert.Equal(new Vector3(1, 3, 0), lights.AsSpan()[1].Position);
        Assert.Equal(5, lights.AsSpan()[1].Range);
    }

    private static float GetAmountInCone(ModelLight light, float angle)
    {
        return (MathF.Cos(angle) * light.ConeScale) + light.ConeOffset;
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True((expected - actual).Length() < 0.0001f, $"{actual} instead of {expected}");
    }
}
