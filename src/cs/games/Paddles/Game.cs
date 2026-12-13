// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.Editor;
using bottlenoselabs.SDL;

namespace Paddles;

internal sealed partial class Game(
    ApplicationOptions options,
    int? frameCount,
    string? screenshotFilePath) : Application(options)
{
    private const float PaddleMargin = 36;
    private static readonly TimeSpan AutoPlayFrameTime = TimeSpan.FromSeconds(1.0 / 60);
    private static readonly Rgba8U LeftColor = 0x4FD1C5FF;
    private static readonly Rgba8U RightColor = 0xF6886BFF;

    private Window _window = null!;
    private GameEditor? _editor;
    private Entity _left;
    private Entity _right;
    private Entity _ball;
    private int _frameNumber;
    private int _gamesFinished;

    private bool _isLeftUpDown;
    private bool _isLeftDownDown;
    private bool _isRightUpDown;
    private bool _isRightDownDown;

    private bool IsAutoPlaying => frameCount != null;

    private bool IsGameOver => World.GetSingleton<Match>().IsOver;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions
        {
            Title = "Paddles",
            Width = Court.Width,
            Height = Court.Height,
            IsResizable = false,
            IsEnabledCreateRenderer = true
        };
        if (!CreateWindow(windowOptions).TryGetValue(out var window))
        {
            Exit();
            return;
        }

        _window = window;

        _ball = World.Create(
            new Position(Ball.StartPosition),
            new Velocity(Vector2.Zero),
            new Ball(Ball.ServeSpeed, PaddleHitCount: 0),
            new Box(new Vector2(Ball.Size), Rgba8U.White));
        World.Set(_ball, new StringName("Ball"u8));
        _left = CreatePaddle(PaddleMargin, LeftColor);
        _right = CreatePaddle(Court.Width - PaddleMargin - Paddle.Width, RightColor);
        World.Set(_left, new StringName("Left paddle"u8));
        World.Set(_right, new StringName("Right paddle"u8));
        World.Set(_right, new ComputerPlayer(_ball));
        if (IsAutoPlaying)
        {
            World.Set(_left, new ComputerPlayer(_ball));
        }

        World.SetSingleton(Match.First);

        var positions = World.GetReadOnlyComponents<Position>();
        World.AddSystem(new MovePaddlesSystem());
        World.AddSystem(new FollowBallSystem
        {
            Positions = positions,
            Velocities = World.GetReadOnlyComponents<Velocity>(),
            Balls = World.GetReadOnlyComponents<Ball>()
        });
        World.AddSystem(new MoveBallSystem { LeftPaddle = _left, RightPaddle = _right, Positions = positions });
        World.AddSystem(new ServeSystem(), SystemPhase.LateUpdate);
        World.AddSystem(new ScoreSystem(), SystemPhase.LateUpdate);

        if (GameEditor.Create(_window).TryGetValue(out _editor))
        {
            _editor.IsShown = false;
            _editor.SelectedEntity = _ball;
        }
    }

    protected override bool OnPreviewEvent(in Interop.SDL_Event e)
    {
        return _editor?.HandleEvent(e) == true;
    }

    protected override void OnKeyDown(in KeyboardEvent e)
    {
        if (e.IsRepeat)
        {
            return;
        }

        switch (e.Key)
        {
            case KeyboardKey.Escape:
                Exit();
                break;
            case KeyboardKey.Space when IsGameOver:
                StartNewGame();
                break;
            case KeyboardKey.Space when World.Get<Velocity>(_ball).Value == Vector2.Zero:
                World.GetSingleton<Match>().ServeCountdown = TimeSpan.Zero;
                break;
            default:
                SetKey(e.Key, isDown: true);
                break;
        }
    }

    protected override void OnKeyUp(in KeyboardEvent e)
    {
        SetKey(e.Key, isDown: false);
    }

    protected override void OnUpdate(TimeSpan deltaTime)
    {
        if (IsAutoPlaying)
        {
            World.SetSingleton(new FrameTime(AutoPlayFrameTime));
        }

        _frameNumber++;

        if (IsGameOver && IsAutoPlaying)
        {
            _gamesFinished++;
            StartNewGame();
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        _editor?.BeginFrame(deltaTime);
        var renderer = _window.Renderer!;
        Court.Draw(renderer);

        const float scoreY = 40;
        const float scoreGap = 48;
        var match = World.GetSingleton<Match>();
        var isBlinkOff = match.IsOver && (_frameNumber / 30 % 2 == 0);
        if (!(isBlinkOff && match.LeftScore >= Match.WinningScore))
        {
            renderer.DrawColor = LeftColor;
            Digits.Draw(renderer, match.LeftScore, (Court.Width / 2) - scoreGap - Digits.MeasureWidth(match.LeftScore), scoreY);
        }

        if (!(isBlinkOff && match.RightScore >= Match.WinningScore))
        {
            renderer.DrawColor = RightColor;
            Digits.Draw(renderer, match.RightScore, (Court.Width / 2) + scoreGap, scoreY);
        }

        World.Run(new DrawBoxesSystem { Renderer = renderer });

        if (_frameNumber >= frameCount)
        {
            FinishAutoPlay(renderer);
        }

        _editor?.Draw(renderer);
        renderer.Present();
    }

    [DeveloperCommand("The score: the left player's, a dash, and the right one's")]
    private string Score()
    {
        var match = World.GetSingleton<Match>();
        return string.Create(CultureInfo.InvariantCulture, $"{match.LeftScore}-{match.RightScore}");
    }

    [DeveloperCommand("How high the paddles are: the left one, and the right one", Name = "paddles")]
    private string PaddleHeights()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{World.Get<Position>(_left).Value.Y} {World.Get<Position>(_right).Value.Y}");
    }

    [DeveloperCommand("Where the ball is: how far from the left, and how far from the top", Name = "ball")]
    private string BallPosition()
    {
        var position = World.Get<Position>(_ball).Value;
        return string.Create(CultureInfo.InvariantCulture, $"{position.X} {position.Y}");
    }

    protected override void OnExit()
    {
        _editor?.Dispose();
        _window?.Dispose();
    }

    private Entity CreatePaddle(float x, Rgba8U color)
    {
        return World.Create(
            new Position(new Vector2(x, Paddle.StartY)),
            new Paddle(Direction: 0),
            new Box(new Vector2(Paddle.Width, Paddle.Height), color));
    }

    private void FinishAutoPlay(Renderer2D renderer)
    {
        var match = World.GetSingleton<Match>();
        var paddleHitCount = World.Get<Ball>(_ball).PaddleHitCount;
        Console.WriteLine($"Paddles: {match.LeftScore}–{match.RightScore} after {_frameNumber} frames, {_gamesFinished} games finished, {paddleHitCount} paddle hits");
        if (screenshotFilePath != null)
        {
            var isSaved = Screenshot.TrySave(renderer, screenshotFilePath);
            Console.WriteLine(isSaved ? $"Paddles: saved {screenshotFilePath}" : $"Paddles: couldn't save {screenshotFilePath}");
        }

        Exit();
    }

    private static float Direction(bool isUpDown, bool isDownDown)
    {
        return (isDownDown ? 1 : 0) - (isUpDown ? 1 : 0);
    }

    private void SetKey(KeyboardKey key, bool isDown)
    {
        switch (key)
        {
            case KeyboardKey.W:
                _isLeftUpDown = isDown;
                break;
            case KeyboardKey.S:
                _isLeftDownDown = isDown;
                break;
            case KeyboardKey.Up:
                _isRightUpDown = isDown;
                LetPersonPlayRight(isDown);
                break;
            case KeyboardKey.Down:
                _isRightDownDown = isDown;
                LetPersonPlayRight(isDown);
                break;
            default:
                return;
        }

        World.Set(_left, new Paddle(Direction(_isLeftUpDown, _isLeftDownDown)));
        World.Set(_right, new Paddle(Direction(_isRightUpDown, _isRightDownDown)));
    }

    private void LetPersonPlayRight(bool isDown)
    {
        if (isDown && !IsAutoPlaying && World.Has<ComputerPlayer>(_right))
        {
            World.Remove<ComputerPlayer>(_right);
        }
    }

    private void StartNewGame()
    {
        World.GetSingleton<Match>().StartNewGame();
        Paddle.Reset(ref World.GetRef<Position>(_left));
        Paddle.Reset(ref World.GetRef<Position>(_right));
        World.GetRef<Ball>(_ball).Reset(ref World.GetRef<Position>(_ball), ref World.GetRef<Velocity>(_ball));
        if (World.Has<Hidden>(_ball))
        {
            World.Remove<Hidden>(_ball);
        }
    }
}
