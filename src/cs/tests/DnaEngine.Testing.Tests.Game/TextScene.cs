// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

/// <summary>
///     What the test game draws in TextGame, which DnaEngine.Testing.Tests checks.
/// </summary>
internal static class TextScene
{
    /// <summary>
    ///     The font's file, in the cooked assets.
    /// </summary>
    public const string FontPath = "Fonts/KenVectorFuture.font";

    /// <summary>
    ///     The size of the texts, in pixels per em.
    /// </summary>
    public const float Size = 48;

    /// <summary>
    ///     What the plain text says.
    /// </summary>
    public const string PlainString = "Hamburg";

    /// <summary>
    ///     What the text with effects says.
    /// </summary>
    public const string StyledString = "Outline";

    /// <summary>
    ///     What the text in 3D says: a letter that's heavier at the bottom, to see that it's upright.
    /// </summary>
    public const string WorldString = "L";

    /// <summary>
    ///     The window's width, in pixels.
    /// </summary>
    public const int Width = 480;

    /// <summary>
    ///     The window's height, in pixels.
    /// </summary>
    public const int Height = 160;

    /// <summary>
    ///     Where the 3D text starts on the screen: to the right of the others.
    /// </summary>
    public const int WorldLeft = 330;

    /// <summary>
    ///     Where the plain text's top left corner is, in pixels.
    /// </summary>
    public static readonly Vector2 PlainPosition = new(16, 8);

    /// <summary>
    ///     Where the top left corner of the text with effects is, in pixels.
    /// </summary>
    public static readonly Vector2 StyledPosition = new(16, 88);

    /// <summary>
    ///     How the text with effects is drawn.
    /// </summary>
    public static readonly TextStyle Style = new(Rgba32F.White)
    {
        OutlineColor = Rgba32F.Red,
        OutlineWidth = 0.08f,
        ShadowColor = Rgba32F.Blue,
        ShadowOffset = new Vector2(0.12f, 0.12f),
        ShadowSoftness = 0.05f
    };

    /// <summary>
    ///     Places the 3D text, an em high in meters, standing at the right of the world with y up, and turned a little.
    /// </summary>
    public static Matrix4x4 CreateWorldTransform(float textWidth, float textHeight)
    {
        var centered = Matrix4x4.CreateTranslation(-textWidth / 2, -textHeight / 2, 0);
        var upright = Matrix4x4.CreateScale(1, -1, 1);
        var turned = Matrix4x4.CreateRotationY(MathF.PI / 6);
        var placed = Matrix4x4.CreateTranslation(3.4f, 0, 0);
        return centered * upright * turned * placed;
    }

    /// <summary>
    ///     A camera 3 meters in front of the world's center, looking at it.
    /// </summary>
    public static Matrix4x4 CreateWorldViewProjection(float aspectRatio)
    {
        var view = Matrix4x4.CreateLookAt(new Vector3(0, 0, 3), Vector3.Zero, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 3, aspectRatio, 0.1f, 10);
        return view * projection;
    }
}
