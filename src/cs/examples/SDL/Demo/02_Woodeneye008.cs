// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Demo;

internal sealed class Woodeneye008(Game game) : RendererExample(game)
{
    private const int BoxScale = 16;
    private const int FloorLineDistance = 2;

    private const float PlayerRadius = 0.5f;
    private const float PlayerHeight = 1.5f;
    private const float RadiansPerMouseUnit = MathF.Tau / 8192;

    private const float Acceleration = 60;
    private const float Gravity = 25;
    private const float JumpSpeed = 8.4375f;

    private const float DragRate = 6;

    private const float NearPlane = 1;
    private const int CircleSidesCount = 32;
    private const int CrosshairSize = 10;

    private static readonly Rgba8U BoxColor = new(64, 64, 64, 255);
    private static readonly TimeSpan MinFrameTime = TimeSpan.FromMilliseconds(1);

    private static readonly ImmutableArray<(int StartCorner, int EndCorner)> BoxEdges =
    [
        (0, 1), (1, 3), (3, 2), (2, 0),
        (7, 6), (6, 4), (4, 5), (5, 7),
        (6, 2), (3, 7), (0, 4), (5, 1)
    ];

    private static readonly Vector3 Body = new(0, PlayerRadius - PlayerHeight, 0);

    private readonly List<(Vector3 Start, Vector3 End)> _boxLines = CreateBoxLines();
    private readonly Vector2[] _circle = new Vector2[CircleSidesCount + 1];

    private readonly Player[] _players =
    [
        new(new Vector3(8, 0, 8), MathF.Tau * 1 / 8, new Rgba8U(0, 255, 0, 255)),
        new(new Vector3(-8, 0, -8), MathF.Tau * 5 / 8, new Rgba8U(255, 0, 255, 255)),
        new(new Vector3(8, 0, -8), MathF.Tau * 3 / 8, new Rgba8U(255, 0, 0, 255)),
        new(new Vector3(-8, 0, 8), MathF.Tau * 7 / 8, new Rgba8U(0, 255, 255, 255))
    ];

    private int _playersCount = 1;
    private long _frameStart;
    private TimeSpan _lastCountTime;
    private int _framesCount;
    private string _framesText = string.Empty;

    [Flags]
    private enum Controls
    {
        None = 0,
        Forward = 1,
        Left = 2,
        Back = 4,
        Right = 8,
        Jump = 16
    }

    private IEnumerable<Player> ActivePlayers => _players.Take(_playersCount);

    public override bool TryStart()
    {
        Renderer.SetLogicalSize(0, 0, LogicalPresentation.Disabled);
        _ = Renderer.TrySetVSyncMode(VSyncMode.Disabled);
        _ = Game.Window.TrySetRelativeMouseMode(true);
        Keyboard.IsToldApartOnWindows = true;
        return true;
    }

    public override void OnStop()
    {
        _ = Renderer.TrySetVSyncMode(VSyncMode.EnabledEveryRefresh);
        _ = Game.Window.TrySetRelativeMouseMode(false);
        Keyboard.IsToldApartOnWindows = false;
    }

    public override void OnMouseMove(in MouseMoveEvent e)
    {
        if (FindByMouse(e.MouseId) is { } player)
        {
            var mouseUnits = new Vector2(MathF.Truncate(e.PositionDelta.X), MathF.Truncate(e.PositionDelta.Y));
            player.Yaw = (player.Yaw - (mouseUnits.X * RadiansPerMouseUnit)) % MathF.Tau;
            player.Pitch = Math.Clamp(player.Pitch - (mouseUnits.Y * RadiansPerMouseUnit), -MathF.PI / 2, MathF.PI / 2);
        }
        else if (e.MouseId != 0 && Array.Find(_players, other => other.MouseId == 0) is { } newPlayer)
        {
            newPlayer.MouseId = e.MouseId;
            Join(newPlayer);
        }
    }

    public override void OnMouseDown(in MouseButtonEvent e)
    {
        if (FindByMouse(e.MouseId) is { } player)
        {
            Shoot(player);
        }
    }

    public override void OnMouseDisconnected(int mouseId)
    {
        foreach (var player in ActivePlayers.Where(player => player.MouseId == mouseId))
        {
            player.MouseId = 0;
        }
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        if (FindByKeyboard(e.KeyboardId) is { } player)
        {
            player.Controls |= GetControl(e.Key);
        }
        else if (e.KeyboardId != 0 && Array.Find(_players, other => other.KeyboardId == 0) is { } newPlayer)
        {
            newPlayer.KeyboardId = e.KeyboardId;
            Join(newPlayer);
        }
    }

    public override void OnKeyUp(in KeyboardEvent e)
    {
        if (FindByKeyboard(e.KeyboardId) is { } player)
        {
            player.Controls &= ~GetControl(e.Key);
        }
    }

    public override void OnKeyboardDisconnected(int keyboardId)
    {
        foreach (var player in ActivePlayers.Where(player => player.KeyboardId == keyboardId))
        {
            player.KeyboardId = 0;
        }
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        _frameStart = Stopwatch.GetTimestamp();
        foreach (var player in ActivePlayers)
        {
            Move(player, deltaTime.TotalSeconds);
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();

        var columnsCount = _playersCount > 2 ? 2 : 1;
        var rowsCount = _playersCount > 1 ? 2 : 1;
        var windowSize = Game.Window.SizeInPixels;
        var viewSize = new Vector2(windowSize.Width, windowSize.Height) / new Vector2(columnsCount, rowsCount);
        for (var i = 0; i < _playersCount; i++)
        {
            var columnAndRow = new Vector2(i % columnsCount, (float)i / columnsCount);
            DrawView(_players[i], columnAndRow * viewSize, viewSize);
        }

        Renderer.ClipRectangle = null;
        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderDebugText(_framesText, 0, 0);
        Renderer.Present();

        CountFrame();
        WaitForNextFrame();
    }

    private static List<(Vector3 Start, Vector3 End)> CreateBoxLines()
    {
        var lines = new List<(Vector3 Start, Vector3 End)>();

        foreach (var (startCorner, endCorner) in BoxEdges)
        {
            lines.Add((GetCorner(startCorner), GetCorner(endCorner)));
        }

        for (var position = -BoxScale; position < BoxScale; position += FloorLineDistance)
        {
            lines.Add((new Vector3(-BoxScale, -BoxScale, position), new Vector3(BoxScale, -BoxScale, position)));
            lines.Add((new Vector3(position, -BoxScale, -BoxScale), new Vector3(position, -BoxScale, BoxScale)));
        }

        return lines;
    }

    private static Vector3 GetCorner(int corner)
    {
        var isPositive = new Vector3(corner & 1, (corner >> 1) & 1, (corner >> 2) & 1);
        return ((isPositive * 2) - Vector3.One) * BoxScale;
    }

    private static Controls GetControl(KeyboardKey key)
    {
        return key switch
        {
            KeyboardKey.W => Controls.Forward,
            KeyboardKey.A => Controls.Left,
            KeyboardKey.S => Controls.Back,
            KeyboardKey.D => Controls.Right,
            KeyboardKey.Space => Controls.Jump,
            _ => Controls.None
        };
    }

    private Player? FindByMouse(int mouseId)
    {
        return ActivePlayers.FirstOrDefault(player => player.MouseId == mouseId);
    }

    private Player? FindByKeyboard(int keyboardId)
    {
        return ActivePlayers.FirstOrDefault(player => player.KeyboardId == keyboardId);
    }

    private void Join(Player player)
    {
        _playersCount = Math.Max(_playersCount, Array.IndexOf(_players, player) + 1);
    }

    private static void Move(Player player, double seconds)
    {
        var walkDirection = Vector3.Transform(player.WalkDirection, Quaternion.CreateFromAxisAngle(Vector3.UnitY, player.Yaw));
        var topVelocity = walkDirection * (Acceleration / DragRate);
        var fallVelocity = player.Velocity.Y;
        var walkVelocity = player.Velocity with { Y = 0 };

        var change = 1 - Math.Exp(-seconds * DragRate);
        var walkDistance = (topVelocity * (float)(seconds - (change / DragRate))) + (walkVelocity * (float)(change / DragRate));
        var fallDistance = (fallVelocity * seconds) - (0.5 * Gravity * seconds * seconds);
        var velocity = Vector3.Lerp(walkVelocity, topVelocity, (float)change);
        velocity.Y = (float)(fallVelocity - (Gravity * seconds));

        var position = player.Position + walkDistance + (Vector3.UnitY * (float)fallDistance);
        var highest = new Vector3(BoxScale - PlayerRadius);
        var lowest = (-highest) with { Y = PlayerHeight - BoxScale };
        player.Position = Vector3.Clamp(position, lowest, highest);

        velocity.X = position.X == player.Position.X ? velocity.X : 0;
        velocity.Z = position.Z == player.Position.Z ? velocity.Z : 0;
        if (position.Y != player.Position.Y)
        {
            velocity.Y = player.Controls.HasFlag(Controls.Jump) ? JumpSpeed : 0;
        }

        player.Velocity = velocity;
    }

    private void Shoot(Player shooter)
    {
        var direction = Vector3.Transform(-Vector3.UnitZ, shooter.Rotation);
        foreach (var target in ActivePlayers.Where(player => player != shooter))
        {
            var head = target.Position - shooter.Position;
            if (IsHit(direction, head) || IsHit(direction, head + Body))
            {
                target.Position = new Vector3(SDL_rand(256) - 128, SDL_rand(256) - 128, SDL_rand(256) - 128) * BoxScale / 256;
            }
        }
    }

    private static bool IsHit(Vector3 direction, Vector3 center)
    {
        var distanceAlongLine = Vector3.Dot(direction, center);
        var squaredDistanceToLine = center.LengthSquared() - (distanceAlongLine * distanceAlongLine);
        return distanceAlongLine >= 0 && squaredDistanceToLine <= PlayerRadius * PlayerRadius;
    }

    private void DrawView(
        Player player,
        Vector2 position,
        Vector2 size)
    {
        Renderer.ClipRectangle = new Rectangle((int)position.X, (int)position.Y, (int)size.X, (int)size.Y);
        var center = position + (size / 2);
        var focalLength = size.Length() / 2;

        var toView = Quaternion.Conjugate(player.Rotation);
        Renderer.DrawColor = BoxColor;
        foreach (var (lineStart, lineEnd) in _boxLines)
        {
            var start = Vector3.Transform(lineStart - player.Position, toView);
            var end = Vector3.Transform(lineEnd - player.Position, toView);
            if (TryClip(ref start, ref end))
            {
                var startPoint = center + Project(start, focalLength);
                var endPoint = center + Project(end, focalLength);
                Renderer.RenderLine(startPoint.X, startPoint.Y, endPoint.X, endPoint.Y);
            }
        }

        foreach (var target in ActivePlayers.Where(other => other != player))
        {
            Renderer.DrawColor = target.Color;
            var head = target.Position - player.Position;
            DrawSphere(Vector3.Transform(head, toView), center, focalLength);
            DrawSphere(Vector3.Transform(head + Body, toView), center, focalLength);
        }

        Renderer.DrawColor = Rgba8U.White;
        Renderer.RenderLine(center.X, center.Y - CrosshairSize, center.X, center.Y + CrosshairSize);
        Renderer.RenderLine(center.X - CrosshairSize, center.Y, center.X + CrosshairSize, center.Y);
    }

    private static bool TryClip(ref Vector3 start, ref Vector3 end)
    {
        if (start.Z >= -NearPlane && end.Z >= -NearPlane)
        {
            return false;
        }

        var cut = Vector3.Lerp(start, end, (-NearPlane - start.Z) / (end.Z - start.Z));
        if (start.Z > -NearPlane)
        {
            start = cut;
        }
        else if (end.Z > -NearPlane)
        {
            end = cut;
        }

        return true;
    }

    private static Vector2 Project(Vector3 point, float focalLength)
    {
        return new Vector2(point.X, -point.Y) * (focalLength / -point.Z);
    }

    private void DrawSphere(
        Vector3 sphereCenter,
        Vector2 viewCenter,
        float focalLength)
    {
        if (sphereCenter.Z >= 0)
        {
            return;
        }

        var circleCenter = viewCenter + Project(sphereCenter, focalLength);
        var circleRadius = PlayerRadius * focalLength / -sphereCenter.Z;
        for (var i = 0; i < _circle.Length; i++)
        {
            var angle = MathF.Tau * i / CircleSidesCount;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            _circle[i] = circleCenter + (direction * circleRadius);
        }

        Renderer.RenderLines(_circle);
    }

    private void CountFrame()
    {
        if (Time - _lastCountTime >= TimeSpan.FromSeconds(1))
        {
            _lastCountTime = Time;
            _framesText = $"{_framesCount} fps";
            _framesCount = 0;
        }

        _framesCount++;
    }

    private void WaitForNextFrame()
    {
        var remainingTime = MinFrameTime - Stopwatch.GetElapsedTime(_frameStart);
        if (remainingTime > TimeSpan.Zero)
        {
            SDL_DelayNS((ulong)remainingTime.TotalNanoseconds);
        }
    }

    private sealed class Player(
        Vector3 position,
        float yaw,
        Rgba8U color)
    {
        public int MouseId { get; set; }

        public int KeyboardId { get; set; }

        public Controls Controls { get; set; }

        public Vector3 Position { get; set; } = position;

        public Vector3 Velocity { get; set; }

        public float Yaw { get; set; } = yaw;

        public float Pitch { get; set; } = -MathF.Tau / 32;

        public Rgba8U Color { get; } = color;

        public Quaternion Rotation => Quaternion.CreateFromYawPitchRoll(Yaw, Pitch, 0);

        public Vector3 WalkDirection
        {
            get
            {
                var right = GetAmount(Controls.Right) - GetAmount(Controls.Left);
                var back = GetAmount(Controls.Back) - GetAmount(Controls.Forward);
                var direction = new Vector3(right, 0, back);
                return direction == Vector3.Zero ? direction : Vector3.Normalize(direction);
            }
        }

        private int GetAmount(Controls control)
        {
            return Controls.HasFlag(control) ? 1 : 0;
        }
    }
}
