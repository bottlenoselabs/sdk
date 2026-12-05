// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     Spatial: at places in the world, but not part of it. The marker over the reactor's door keeps its size on the screen and is seen
///     through what's in front of it; the ring on the floor is hidden by the crate in front of it; the crate's label turns to face the
///     player.
/// </summary>
internal static class Markers
{
    public const int WaypointPanel = 20;
    public const int RingPanel = 21;
    public const int LabelPanel = 22;

    // Meters from the door where the waypoint has faded out, and over how many before that it fades
    private const float FadedDistance = 3;
    private const float FadeDistance = 2;

    private static readonly Vector2 WaypointSize = new(200, 70);
    private static readonly Vector2 RingSize = new(400, 400);
    private static readonly Vector2 LabelSize = new(300, 84);

    public static void Describe(
        GameUI ui,
        Vector3 cameraPosition,
        Matrix4x4 view,
        Matrix4x4 viewProjection,
        Vector2 screenSize)
    {
        ui.Style = Styles.Marker;
        DescribeRing(ui, viewProjection);
        DescribeLabel(ui, view, viewProjection);
        DescribeWaypoint(ui, cameraPosition, viewProjection, screenSize);
    }

    private static void DescribeRing(GameUI ui, Matrix4x4 viewProjection)
    {
        // Lying on the floor in front of the door: turned to face up
        var center = new Vector3(Scene.ReactorDoorPosition.X, 0.01f, Scene.ReactorDoorPosition.Z + 1.2f);
        var facingUp = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        ui.BeginPanel(RingPanel, UIPlacement.InWorld(center, facingUp, 250, RingSize, viewProjection) with { IsMouseTransparent = true }, RingSize);
        ui.PlaceNextAt(new Vector2(30));
        ui.Box(new Vector2(340), Styles.Ring);
        ui.PlaceNextAt(new Vector2(110));
        ui.Box(new Vector2(180), Styles.ThinRing);
        ui.EndPanel();
    }

    private static void DescribeLabel(
        GameUI ui,
        Matrix4x4 view,
        Matrix4x4 viewProjection)
    {
        var center = Scene.CratePosition + new Vector3(0, 1.5f, 0);
        ui.BeginPanel(LabelPanel, UIPlacement.FacingCamera(center, view, 400, LabelSize, viewProjection) with { IsMouseTransparent = true }, LabelSize);
        ui.BeginBox(LabelSize, Styles.Label);
        ui.Text("SUPPLY CRATE", 24);
        ui.Text("2 ITEMS", 16, Colors.WithAlpha(Colors.Amber, 0.7f));
        ui.EndBox();
        ui.EndPanel();
    }

    private static void DescribeWaypoint(
        GameUI ui,
        Vector3 cameraPosition,
        Matrix4x4 viewProjection,
        Vector2 screenSize)
    {
        // Over the door, with the diamond's middle on the place
        var place = Scene.ReactorDoorPosition + new Vector3(0, 1.9f, 0);
        var scale = screenSize.Y / Hud.DesignHeight;
        var diamondMiddle = new Vector2(0.5f, 16 / WaypointSize.Y);
        if (!UIPlacement.TryOverWorldPosition(place, viewProjection, screenSize, WaypointSize, diamondMiddle, out var placement, scale))
        {
            return;
        }

        // It fades out near the door, which is in sight by then: markers everywhere are only noise
        var distance = Vector3.Distance(cameraPosition, place);
        var opacity = Math.Clamp((distance - FadedDistance) / FadeDistance, 0, 1);
        if (opacity <= 0)
        {
            return;
        }

        ui.BeginPanel(WaypointPanel, placement with { IsMouseTransparent = true }, WaypointSize, opacity: opacity);
        // As wide as the panel, and as tall as what's in it, with that in its middle
        ui.BeginBox(new Vector2(WaypointSize.X, 0), Styles.Marker.Panel, 0);
        ui.Box(new Vector2(32), Styles.Diamond);
        ui.Text($"REACTOR {distance:0} M");
        ui.EndBox();
        ui.EndPanel();
    }
}
