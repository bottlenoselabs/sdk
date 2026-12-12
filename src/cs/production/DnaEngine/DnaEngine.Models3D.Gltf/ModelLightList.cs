// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Models3D.Gltf;

internal sealed class ModelLightList
{
    private const float NarrowestConeEdge = 0.001f;

    private ModelLight[] _lights = new ModelLight[8];

    public int Count { get; private set; }

    public int Capacity => _lights.Length;

    public static Vector3 GetColor(Rgba32F color, float intensity)
    {
        return new Vector3(color.R, color.G, color.B) * intensity;
    }

    public ReadOnlySpan<ModelLight> AsSpan()
    {
        return _lights.AsSpan(0, Count);
    }

    public void Clear()
    {
        Count = 0;
    }

    public void Add(in DirectionalLight light, Matrix4x4 world)
    {
        if (light.Intensity > 0 && TryGetDirection(world, out var direction))
        {
            Add(new ModelLight(GetColor(light.Color, light.Intensity), ModelLight.Directional, default, 0, direction, 0, 0));
        }
    }

    public void Add(in PointLight light, Matrix4x4 world)
    {
        if (light.Intensity > 0 && light.Range > 0)
        {
            Add(new ModelLight(GetColor(light.Color, light.Intensity), ModelLight.Point, world.Translation, light.Range, default, 0, 0));
        }
    }

    public void Add(in SpotLight light, Matrix4x4 world)
    {
        if (!(light.Intensity > 0) || !(light.Range > 0) || !TryGetDirection(world, out var direction))
        {
            return;
        }

        var innerCosine = MathF.Cos(light.InnerAngle);
        var outerCosine = MathF.Cos(light.OuterAngle);
        var coneScale = 1 / MathF.Max(innerCosine - outerCosine, NarrowestConeEdge);
        var coneOffset = -outerCosine * coneScale;
        Add(new ModelLight(GetColor(light.Color, light.Intensity), ModelLight.Spot, world.Translation, light.Range, direction, coneScale, coneOffset));
    }

    private static bool TryGetDirection(Matrix4x4 world, out Vector3 direction)
    {
        var forward = Vector3.TransformNormal(-Vector3.UnitZ, world);
        var length = forward.Length();
        direction = forward / length;
        return length > 0 && float.IsFinite(length);
    }

    private void Add(in ModelLight light)
    {
        if (Count == _lights.Length)
        {
            Array.Resize(ref _lights, _lights.Length * 2);
        }

        _lights[Count++] = light;
    }
}
