// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal static class Markers
{
    public const int WaypointPanel = 20;
    public const int RingPanel = 21;
    public const int LabelPanel = 22;

    private const int CrateItems = 2;
    private const float FadedDistance = 3;
    private const float FadeDistance = 2;

    private static readonly Vector2 WaypointSize = new(200, 70);
    private static readonly Vector2 RingSize = new(400, 400);
    private static readonly Vector2 LabelSize = new(300, 84);

    public static void Describe(
        GameUI ui,
        Vector3 cratePosition,
        Vector3 reactorPosition,
        Vector3 eyePosition,
        Matrix4x4 view,
        Matrix4x4 viewProjection,
        Vector2 screenSize)
    {
        ui.Style = Styles.Marker;
        DescribeRing(ui, reactorPosition, viewProjection);
        DescribeLabel(ui, cratePosition, view, viewProjection);
        DescribeWaypoint(ui, reactorPosition, eyePosition, viewProjection, screenSize);
    }

    private static void DescribeRing(
        GameUI ui,
        Vector3 reactorPosition,
        Matrix4x4 viewProjection)
    {
        var center = new Vector3(reactorPosition.X, 0.01f, reactorPosition.Z + 1.2f);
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
        Vector3 cratePosition,
        Matrix4x4 view,
        Matrix4x4 viewProjection)
    {
        var center = cratePosition + new Vector3(0, 1.5f, 0);
        ui.BeginPanel(LabelPanel, UIPlacement.FacingCamera(center, view, 400, LabelSize, viewProjection) with { IsMouseTransparent = true }, LabelSize);
        ui.BeginBox(LabelSize, Styles.Label);
        ui.Text(Texts.Markers.SupplyCrate, 24);
        ui.Text(Texts.Markers.Items(CrateItems), 16, Colors.WithAlpha(Colors.Amber, 0.7f));
        ui.EndBox();
        ui.EndPanel();
    }

    private static void DescribeWaypoint(
        GameUI ui,
        Vector3 reactorPosition,
        Vector3 eyePosition,
        Matrix4x4 viewProjection,
        Vector2 screenSize)
    {
        var place = reactorPosition + new Vector3(0, 1.9f, 0);
        var scale = screenSize.Y / Hud.DesignHeight;
        var diamondMiddle = new Vector2(0.5f, 16 / WaypointSize.Y);
        if (!UIPlacement.TryOverWorldPosition(place, viewProjection, screenSize, WaypointSize, diamondMiddle, out var placement, scale))
        {
            return;
        }

        var distance = Vector3.Distance(eyePosition, place);
        var opacity = Math.Clamp((distance - FadedDistance) / FadeDistance, 0, 1);
        if (opacity <= 0)
        {
            return;
        }

        ui.BeginPanel(WaypointPanel, placement with { IsMouseTransparent = true }, WaypointSize, opacity: opacity);
        ui.BeginBox(new Vector2(WaypointSize.X, 0), Styles.Marker.Panel, 0);
        ui.Box(new Vector2(32), Styles.Diamond);
        ui.Text(Texts.Markers.Reactor((long)MathF.Round(distance, MidpointRounding.AwayFromZero)));
        ui.EndBox();
        ui.EndPanel();
    }
}
