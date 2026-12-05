// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Text;
using JetBrains.Annotations;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     Where a panel of a <see cref="GameUI" /> is, for each of the four types of game UI: on an object in the world (diegetic), on the
///     screen (non-diegetic, such as a HUD), at a place in the world (spatial, such as a waypoint), or over the whole screen (meta, such as a
///     skill tree). A panel's units start at its top left corner, with x to the right and y down.
/// </summary>
/// <param name="Transform">From the panel's units to the world's, or to the screen's pixels.</param>
/// <param name="ViewProjection">The camera's view and projection, multiplied, or the screen's projection.</param>
/// <param name="IsDepthTested">
///     Whether what's closer in the world hides the panel, with a depth texture. Panels that are depth tested are drawn first, then the
///     others in the order they were begun.
/// </param>
[PublicAPI]
public readonly record struct UIPlacement(
    Matrix4x4 Transform,
    Matrix4x4 ViewProjection,
    bool IsDepthTested)
{
    /// <summary>
    ///     Gets a value indicating whether the mouse goes through the panel to what's under it, such as for a screen effect or a marker
    ///     that has no buttons. Otherwise the panel takes the mouse, even where it has no button, so a click on it isn't for what's
    ///     under it.
    /// </summary>
    public bool IsMouseTransparent { get; init; }

    /// <summary>
    ///     Places a panel on the screen, such as a HUD or a menu, where its units are pixels times <paramref name="scale" />.
    /// </summary>
    /// <param name="position">Where the panel's top left corner is, in pixels from the screen's.</param>
    /// <param name="screenSize">The width and height of the window or texture it's drawn in, in pixels.</param>
    /// <param name="scale">How many pixels a unit is, such as the window's pixel density, or its height over the height it was designed for.</param>
    /// <returns>The placement.</returns>
    public static UIPlacement OnScreen(
        Vector2 position,
        Vector2 screenSize,
        float scale = 1)
    {
        var transform = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(new Vector3(position, 0));
        var projection = TextRenderer.CreateScreenProjection(screenSize.X, screenSize.Y);
        return new UIPlacement(transform, projection, false);
    }

    /// <summary>
    ///     Places a panel on the screen over a place in the world, such as a waypoint or a name over a character: it keeps its size however
    ///     far the place is.
    /// </summary>
    /// <param name="worldPosition">The place in the world.</param>
    /// <param name="viewProjection">The camera's view and projection, multiplied.</param>
    /// <param name="screenSize">The width and height of the window or texture it's drawn in, in pixels.</param>
    /// <param name="panelSize">The panel's width and height, in its units, as given to <see cref="GameUI.BeginPanel" />.</param>
    /// <param name="anchor">
    ///     Which point of the panel is over the place, from (0, 0) at its top left corner to (1, 1) at its bottom right one, such as (0.5, 1)
    ///     for the middle of its bottom edge.
    /// </param>
    /// <param name="placement">The placement.</param>
    /// <param name="scale">How many pixels a unit is.</param>
    /// <returns>Whether the place is in front of the camera: if it isn't, there's nothing to draw.</returns>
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

    /// <summary>
    ///     Places a panel in a 3D world where y is up, such as a screen on a wall or a hologram in front of the player.
    /// </summary>
    /// <param name="center">Where the panel's center is in the world.</param>
    /// <param name="rotation">How the panel is turned. Without one, it faces the world's +z, to a camera that looks along -z.</param>
    /// <param name="unitsPerMeter">How many of the panel's units a meter of the world is, such as 400.</param>
    /// <param name="panelSize">The panel's width and height, in its units, as given to <see cref="GameUI.BeginPanel" />.</param>
    /// <param name="viewProjection">The camera's view and projection, multiplied.</param>
    /// <param name="isDepthTested">Whether what's closer in the world hides the panel. A marker seen through walls isn't.</param>
    /// <returns>The placement.</returns>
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

    /// <summary>
    ///     Places a panel on an object in a 3D world where y is up, such as the screen of a device on the player's wrist: it moves and turns
    ///     with the object.
    /// </summary>
    /// <param name="objectTransform">The object's transform, from its space to the world's.</param>
    /// <param name="center">Where the panel's center is in the object's space.</param>
    /// <param name="rotation">How the panel is turned in the object's space. Without one, it faces the object's +z.</param>
    /// <param name="unitsPerMeter">How many of the panel's units a meter of the object's space is.</param>
    /// <param name="panelSize">The panel's width and height, in its units, as given to <see cref="GameUI.BeginPanel" />.</param>
    /// <param name="viewProjection">The camera's view and projection, multiplied.</param>
    /// <returns>The placement.</returns>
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

    /// <summary>
    ///     Places a panel in a 3D world where y is up, turned to face the camera, such as a marker over an objective: it gets smaller with
    ///     distance, like what's around it.
    /// </summary>
    /// <param name="center">Where the panel's center is in the world.</param>
    /// <param name="view">The camera's view: the panel takes its rotation.</param>
    /// <param name="unitsPerMeter">How many of the panel's units a meter of the world is.</param>
    /// <param name="panelSize">The panel's width and height, in its units, as given to <see cref="GameUI.BeginPanel" />.</param>
    /// <param name="viewProjection">The camera's view and projection, multiplied.</param>
    /// <param name="isDepthTested">Whether what's closer in the world hides the panel. A marker seen through walls isn't.</param>
    /// <returns>The placement.</returns>
    public static UIPlacement FacingCamera(
        Vector3 center,
        Matrix4x4 view,
        float unitsPerMeter,
        Vector2 panelSize,
        Matrix4x4 viewProjection,
        bool isDepthTested = true)
    {
        // The view's rotation turns the world to the camera, so its inverse, the transpose, turns the panel to face it
        var cameraRotation = Matrix4x4.Transpose(view with { M41 = 0, M42 = 0, M43 = 0 });
        var panelToCenter = CreatePanelToCenter(unitsPerMeter, panelSize);
        var centerToWorld = cameraRotation * Matrix4x4.CreateTranslation(center);
        return new UIPlacement(panelToCenter * centerToWorld, viewProjection, isDepthTested);
    }

    /// <summary>
    ///     Finds where a place in the world is on the screen.
    /// </summary>
    /// <param name="worldPosition">The place in the world.</param>
    /// <param name="viewProjection">The camera's view and projection, multiplied.</param>
    /// <param name="screenSize">The width and height of the window or texture, in pixels.</param>
    /// <param name="screenPosition">Where it is on the screen, in pixels from the top left corner, with y down.</param>
    /// <returns>Whether it's in front of the camera.</returns>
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
        // The panel's units are y down, from its top left corner, and the world's are meters, y up, from the panel's center
        var centered = Matrix4x4.CreateTranslation(new Vector3(-panelSize / 2, 0));
        var upright = Matrix4x4.CreateScale(1 / unitsPerMeter, -1 / unitsPerMeter, 1 / unitsPerMeter);
        return centered * upright;
    }
}
