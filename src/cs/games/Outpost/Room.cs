// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;

namespace Outpost;

internal static class Room
{
    private static readonly Vector3 TerminalScreenCenter = new(-1.6f, 1.45f, 1.2f);
    private static readonly Quaternion TerminalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.45f);
    private static readonly Vector3 CratePosition = new(1.9f, 0.5f, 0.4f);
    private static readonly Vector3 ReactorDoorPosition = new(2.2f, 1.3f, -4.9f);
    private static readonly Vector3 BackCratePosition = new(-0.6f, 0.45f, -3.9f);

    private static readonly Vector2 Minimum = new(-5, -5);
    private static readonly Vector2 Maximum = new(6, 6);

    private static readonly (Vector2 Center, float Radius)[] Obstacles =
    [
        (OnFloor(CratePosition), 0.7f),
        (OnFloor(BackCratePosition), 0.65f),
        (OnFloor(Vector3.Transform(new Vector3(0, -1, -0.3f), CreateTerminalTransform())), 0.8f)
    ];

    private static readonly Vector4 FloorColor = new(0.10f, 0.11f, 0.13f, 1);
    private static readonly Vector4 WallColor = new(0.15f, 0.16f, 0.19f, 1);
    private static readonly Vector4 CrateColor = new(0.35f, 0.28f, 0.18f, 1);
    private static readonly Vector4 MetalColor = new(0.22f, 0.25f, 0.29f, 1);
    private static readonly Vector4 DoorColor = new(0.45f, 0.30f, 0.08f, 1);

    public static void CreateWalls(World world)
    {
        CreateBlock(world, Matrix4x4.CreateScale(12, 0.1f, 12) * Matrix4x4.CreateTranslation(0.5f, -0.05f, 0.5f), FloorColor);
        CreateBlock(world, Matrix4x4.CreateScale(12, 0.1f, 12) * Matrix4x4.CreateTranslation(0.5f, 4.05f, 0.5f), FloorColor);
        CreateBlock(world, Matrix4x4.CreateScale(11.4f, 4, 0.2f) * Matrix4x4.CreateTranslation(0.5f, 2, Minimum.Y - 0.1f), WallColor);
        CreateBlock(world, Matrix4x4.CreateScale(11.4f, 4, 0.2f) * Matrix4x4.CreateTranslation(0.5f, 2, Maximum.Y + 0.1f), WallColor);
        CreateBlock(world, Matrix4x4.CreateScale(0.2f, 4, 11.4f) * Matrix4x4.CreateTranslation(Minimum.X - 0.1f, 2, 0.5f), WallColor);
        CreateBlock(world, Matrix4x4.CreateScale(0.2f, 4, 11.4f) * Matrix4x4.CreateTranslation(Maximum.X + 0.1f, 2, 0.5f), WallColor);
    }

    public static Entity CreateTerminal(World world)
    {
        var screen = world.Create(new Transform3D(CreateTerminalTransform()), new StringName("Terminal"u8));
        CreateBlock(world, Matrix4x4.CreateScale(1.4f, 0.9f, 0.7f) * Matrix4x4.CreateTranslation(0, -1, -0.3f), MetalColor, screen);
        CreateBlock(world, Matrix4x4.CreateScale(1.3f, 0.9f, 0.1f) * Matrix4x4.CreateTranslation(0, 0, -0.06f), MetalColor, screen);
        CreateBlock(world, Matrix4x4.CreateScale(0.1f, 0.4f, 0.1f) * Matrix4x4.CreateTranslation(0, -0.6f, -0.1f), MetalColor, screen);
        return screen;
    }

    public static Entity CreateCrates(World world)
    {
        var crate = CreateBlock(world, Matrix4x4.CreateTranslation(CratePosition), CrateColor);
        world.Set(crate, new StringName("Crate"u8));
        var smallCrateTransform = Matrix4x4.CreateScale(0.6f) * Matrix4x4.CreateRotationY(0.4f) * Matrix4x4.CreateTranslation(0.1f, 0.8f, 0);
        CreateBlock(world, smallCrateTransform, CrateColor, crate);
        CreateBlock(world, Matrix4x4.CreateScale(0.9f) * Matrix4x4.CreateRotationY(-0.3f) * Matrix4x4.CreateTranslation(BackCratePosition), CrateColor);
        return crate;
    }

    public static Entity CreateReactor(World world, in Reactor reactor)
    {
        var door = world.Create(new Transform3D(Matrix4x4.CreateTranslation(ReactorDoorPosition)), reactor, new StringName("Reactor"u8));
        CreateBlock(world, Matrix4x4.CreateScale(1.6f, 2.6f, 0.2f), DoorColor, door);
        return door;
    }

    public static Vector2 PushOutOfObstacles(Vector2 position, float radius)
    {
        foreach (var (center, obstacleRadius) in Obstacles)
        {
            var fromCenter = position - center;
            var distance = fromCenter.Length();
            var closest = obstacleRadius + radius;
            if (distance < closest)
            {
                var away = distance > 0 ? fromCenter / distance : Vector2.UnitX;
                position = center + (away * closest);
            }
        }

        return Vector2.Clamp(position, Minimum + new Vector2(radius), Maximum - new Vector2(radius));
    }

    private static Matrix4x4 CreateTerminalTransform()
    {
        return Matrix4x4.CreateFromQuaternion(TerminalRotation) * Matrix4x4.CreateTranslation(TerminalScreenCenter);
    }

    private static Vector2 OnFloor(Vector3 position)
    {
        return new Vector2(position.X, position.Z);
    }

    private static Entity CreateBlock(
        World world,
        Matrix4x4 transform,
        Vector4 color)
    {
        return world.Create(new Transform3D(transform), new Block(color));
    }

    private static void CreateBlock(
        World world,
        Matrix4x4 transform,
        Vector4 color,
        Entity parent)
    {
        var block = CreateBlock(world, transform, color);
        world.SetParent(block, parent);
    }
}
