// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Text;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

[PublicAPI]
public readonly record struct UIPlacement(
    Matrix4x4 Transform,
    Matrix4x4 ViewProjection,
    bool IsDepthTested)
{
    public bool IsMouseTransparent { get; init; }

    public static UIPlacement OnScreen(
        Vector2 position,
        Vector2 screenSize,
        float scale = 1)
    {
        var transform = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(new Vector3(position, 0));
        var projection = TextRenderer.CreateScreenProjection(screenSize.X, screenSize.Y);
        return new UIPlacement(transform, projection, false);
    }

    public static bool TryOverWorldPosition(
        Vector3 worldPosition,
        Matrix4x4 viewProjection,
        Vector2 screenSize,
        Vector2 panelSize,
        Vector2 anchor,
        out UIPlacement placement,
        float scale = 1)
    {
        if (!TryProjectToScreen(worldPosition, viewProjection, screenSize, out var screenPosition))
        {
            placement = default;
            return false;
        }

        var anchorOffset = panelSize * anchor * scale;
        placement = OnScreen(screenPosition - anchorOffset, screenSize, scale);
        return true;
    }

    public static UIPlacement InWorld(
        Vector3 center,
        Quaternion rotation,
        float unitsPerMeter,
        Vector2 panelSize,
        Matrix4x4 viewProjection,
        bool isDepthTested = true)
    {
        var panelToCenter = CreatePanelToCenter(unitsPerMeter, panelSize);
        var centerToWorld = Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(center);
        return new UIPlacement(panelToCenter * centerToWorld, viewProjection, isDepthTested);
    }

    public static UIPlacement OnObject(
        Matrix4x4 objectTransform,
        Vector3 center,
        Quaternion rotation,
        float unitsPerMeter,
        Vector2 panelSize,
        Matrix4x4 viewProjection)
    {
        var inObject = InWorld(center, rotation, unitsPerMeter, panelSize, viewProjection);
        return inObject with { Transform = inObject.Transform * objectTransform };
    }

    public static UIPlacement FacingCamera(
        Vector3 center,
        Matrix4x4 view,
        float unitsPerMeter,
        Vector2 panelSize,
        Matrix4x4 viewProjection,
        bool isDepthTested = true)
    {
        var cameraRotation = Matrix4x4.Transpose(view with { M41 = 0, M42 = 0, M43 = 0 });
        var panelToCenter = CreatePanelToCenter(unitsPerMeter, panelSize);
        var centerToWorld = cameraRotation * Matrix4x4.CreateTranslation(center);
        return new UIPlacement(panelToCenter * centerToWorld, viewProjection, isDepthTested);
    }

    public static bool TryProjectToScreen(
        Vector3 worldPosition,
        Matrix4x4 viewProjection,
        Vector2 screenSize,
        out Vector2 screenPosition)
    {
        var clipPosition = Vector4.Transform(new Vector4(worldPosition, 1), viewProjection);
        if (clipPosition.W <= 0)
        {
            screenPosition = default;
            return false;
        }

        var deviceCoordinates = new Vector2(clipPosition.X, clipPosition.Y) / clipPosition.W;
        var fromTopLeft = new Vector2(deviceCoordinates.X + 1, 1 - deviceCoordinates.Y) / 2;
        screenPosition = fromTopLeft * screenSize;
        return true;
    }

    private static Matrix4x4 CreatePanelToCenter(float unitsPerMeter, Vector2 panelSize)
    {
        var centered = Matrix4x4.CreateTranslation(new Vector3(-panelSize / 2, 0));
        var upright = Matrix4x4.CreateScale(1 / unitsPerMeter, -1 / unitsPerMeter, 1 / unitsPerMeter);
        return centered * upright;
    }
}
