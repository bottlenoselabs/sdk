// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;

namespace bottlenoselabs.DnaEngine.UI.Tests;

/// <summary>
///     Where panels are, for each type of game UI: on the screen, over a place in the world, in the world, on an object, and facing the
///     camera.
/// </summary>
public sealed class UIPlacementTests
{
    private static readonly Vector2 ScreenSize = new(800, 600);
    private static readonly Vector2 PanelSize = new(400, 200);

    [Fact]
    public void OnTheScreenUnitsArePixelsFromThePanelsCorner()
    {
        var placement = UIPlacement.OnScreen(new Vector2(100, 50), ScreenSize);

        Assert.False(placement.IsDepthTested);
        AssertNear(new Vector2(110, 70), ToScreen(placement, new Vector2(10, 20)));
    }

    [Fact]
    public void OnTheScreenUnitsAreScaled()
    {
        var placement = UIPlacement.OnScreen(new Vector2(100, 50), ScreenSize, scale: 2);

        AssertNear(new Vector2(120, 90), ToScreen(placement, new Vector2(10, 20)));
    }

    [Fact]
    public void OverAPlaceInTheWorldThePanelsAnchorIsWhereThePlaceIs()
    {
        var viewProjection = CreateViewProjection(Vector3.Zero);
        var place = new Vector3(1, 0.5f, -5);
        Assert.True(UIPlacement.TryProjectToScreen(place, viewProjection, ScreenSize, out var placeOnScreen));

        // The middle of its bottom edge
        Assert.True(UIPlacement.TryOverWorldPosition(place, viewProjection, ScreenSize, PanelSize, new Vector2(0.5f, 1), out var placement));

        AssertNear(placeOnScreen, ToScreen(placement, new Vector2(200, 200)));
    }

    [Fact]
    public void APlaceBehindTheCameraIsntOnTheScreen()
    {
        var viewProjection = CreateViewProjection(Vector3.Zero);

        Assert.False(UIPlacement.TryProjectToScreen(new Vector3(0, 0, 5), viewProjection, ScreenSize, out _));
        Assert.False(UIPlacement.TryOverWorldPosition(new Vector3(0, 0, 5), viewProjection, ScreenSize, PanelSize, Vector2.Zero, out _));
    }

    [Fact]
    public void TheMiddleOfTheScreenIsWhereTheCameraLooks()
    {
        var viewProjection = CreateViewProjection(Vector3.Zero);

        Assert.True(UIPlacement.TryProjectToScreen(new Vector3(0, 0, -5), viewProjection, ScreenSize, out var position));

        AssertNear(ScreenSize / 2, position);
    }

    [Fact]
    public void InTheWorldThePanelIsAroundItsCenterWithYUp()
    {
        var center = new Vector3(1, 2, 3);

        var placement = UIPlacement.InWorld(center, Quaternion.Identity, 100, PanelSize, Matrix4x4.Identity);

        Assert.True(placement.IsDepthTested);
        AssertNear(center, ToWorld(placement, PanelSize / 2));
        // Its top left corner: 2 meters to the left, and 1 up
        AssertNear(center + new Vector3(-2, 1, 0), ToWorld(placement, Vector2.Zero));
    }

    [Fact]
    public void InTheWorldThePanelTurns()
    {
        // A quarter turn to the left: what faced +z faces +x, so the panel's x goes along -z
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

        var placement = UIPlacement.InWorld(Vector3.Zero, turn, 100, PanelSize, Matrix4x4.Identity);

        AssertNear(new Vector3(0, 0, -1), ToWorld(placement, (PanelSize / 2) + new Vector2(100, 0)));
    }

    [Fact]
    public void OnAnObjectThePanelMovesWithIt()
    {
        var objectTransform = Matrix4x4.CreateTranslation(10, 0, 0);

        var placement = UIPlacement.OnObject(objectTransform, new Vector3(0, 1, 0), Quaternion.Identity, 100, PanelSize, Matrix4x4.Identity);

        AssertNear(new Vector3(10, 1, 0), ToWorld(placement, PanelSize / 2));
    }

    [Fact]
    public void FacingTheCameraThePanelsXIsTheCamerasRight()
    {
        // A camera on the right, looking at the panel along -x: its right is -z
        var view = Matrix4x4.CreateLookAt(new Vector3(5, 0, 0), Vector3.Zero, Vector3.UnitY);

        var placement = UIPlacement.FacingCamera(Vector3.Zero, view, 100, PanelSize, Matrix4x4.Identity);

        AssertNear(new Vector3(0, 0, -1), ToWorld(placement, (PanelSize / 2) + new Vector2(100, 0)));
        AssertNear(new Vector3(0, 1, 0), ToWorld(placement, (PanelSize / 2) - new Vector2(0, 100)));
    }

    private static Matrix4x4 CreateViewProjection(Vector3 cameraPosition)
    {
        var view = Matrix4x4.CreateLookAt(cameraPosition, cameraPosition - Vector3.UnitZ, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, ScreenSize.X / ScreenSize.Y, 0.1f, 100);
        return view * projection;
    }

    private static Vector3 ToWorld(UIPlacement placement, Vector2 positionInPanel)
    {
        return Vector3.Transform(new Vector3(positionInPanel, 0), placement.Transform);
    }

    private static Vector2 ToScreen(UIPlacement placement, Vector2 positionInPanel)
    {
        var panelToClip = placement.Transform * placement.ViewProjection;
        Assert.True(UIPlacement.TryProjectToScreen(new Vector3(positionInPanel, 0), panelToClip, ScreenSize, out var position));
        return position;
    }

    private static void AssertNear(Vector2 expected, Vector2 actual)
    {
        Assert.True(Vector2.Distance(expected, actual) < 0.01f, $"Expected {expected}, and it's {actual}");
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.001f, $"Expected {expected}, and it's {actual}");
    }
}
