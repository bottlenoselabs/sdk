// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal static class TextScene
{
    public const string FontPath = "Fonts/KenVectorFuture.font";

    public const float Size = 48;

    public const string PlainString = "Hamburg";

    public const string StyledString = "Outline";

    public const string WorldString = "L";

    public const int Width = 480;

    public const int Height = 160;

    public const int WorldLeft = 330;

    public static readonly Vector2 PlainPosition = new(16, 8);

    public static readonly Vector2 StyledPosition = new(16, 88);

    public static readonly TextStyle Style = new(Rgba32F.White)
    {
        OutlineColor = Rgba32F.Red,
        OutlineWidth = 0.08f,
        ShadowColor = Rgba32F.Blue,
        ShadowOffset = new Vector2(0.12f, 0.12f),
        ShadowSoftness = 0.05f
    };

    public static Matrix4x4 CreateWorldTransform(float textWidth, float textHeight)
    {
        var centered = Matrix4x4.CreateTranslation(-textWidth / 2, -textHeight / 2, 0);
        var upright = Matrix4x4.CreateScale(1, -1, 1);
        var turned = Matrix4x4.CreateRotationY(MathF.PI / 6);
        var placed = Matrix4x4.CreateTranslation(3.4f, 0, 0);
        return centered * upright * turned * placed;
    }

    public static Matrix4x4 CreateWorldViewProjection(float aspectRatio)
    {
        var view = Matrix4x4.CreateLookAt(new Vector3(0, 0, 3), Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, aspectRatio, 0.1f, 10);
        return view * projection;
    }
}
