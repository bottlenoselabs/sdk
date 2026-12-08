// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using bottlenoselabs.DnaEngine;

namespace Paddles;

/// <summary>
///     The game: SDL calls <see cref="OnUpdate" /> and then <see cref="OnDraw" /> once per frame until the window is closed.
/// </summary>
internal sealed partial class Game(
    ApplicationOptions options,
    int? frameCount,
    string? screenshotFilePath) : Application(options)
{
    private const int WinningScore = 7;
    private const float PaddleMargin = 36;
    private static readonly TimeSpan ServeDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AutoPlayFrameTime = TimeSpan.FromSeconds(1.0 / 60);

    private readonly Paddle _left = new(PaddleMargin, 0x4FD1C5FF);
    private readonly Paddle _right = new(Court.Width - PaddleMargin - Paddle.Width, 0xF6886BFF);
    private readonly Ball _ball = new();

    private Window _window = null!;
    private int _leftScore;
    private int _rightScore;
    private int _serveNumber;
    private int _serveDirection = 1;
    private TimeSpan _serveCountdown = ServeDelay;
    private bool _isRightPlayedByPerson;
    private int _frameNumber;
    private int _gamesFinished;

    // Keys held down
    private bool _isLeftUpDown;
    private bool _isLeftDownDown;
    private bool _isRightUpDown;
    private bool _isRightDownDown;

    private bool IsAutoPlaying => frameCount != null;

    private bool IsGameOver => _leftScore >= WinningScore || _rightScore >= WinningScore;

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
        _window = CreateWindow(windowOptions);
        _ball.Reset();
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
            case KeyboardKey.Space when !_ball.IsMoving:
                _serveCountdown = TimeSpan.Zero;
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
            // A fixed step, so a number of frames is always the same game time, even when frames aren't paced by a display
            deltaTime = AutoPlayFrameTime;
        }

        _frameNumber++;

        if (IsGameOver)
        {
            if (IsAutoPlaying)
            {
                _gamesFinished++;
                StartNewGame();
            }

            return;
        }

        MovePaddles(deltaTime);

        if (!_ball.IsMoving)
        {
            _serveCountdown -= deltaTime;
            if (_serveCountdown <= TimeSpan.Zero)
            {
                _ball.Serve(_serveDirection, _serveNumber++);
            }

            return;
        }

        _ball.Update(deltaTime, _left, _right);

        // A point when the ball leaves the court; the side that lost the point is served to next
        if (_ball.Position.X + Ball.Size < 0)
        {
            _rightScore++;
            StartServe(direction: -1);
        }
        else if (_ball.Position.X > Court.Width)
        {
            _leftScore++;
            StartServe(direction: 1);
        }
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        var renderer = _window.Renderer!;
        Court.Draw(renderer);

        // Scores, either side of the middle line; the winner's score blinks when the game is over
        const float scoreY = 40;
        const float scoreGap = 48;
        var isBlinkOff = IsGameOver && (_frameNumber / 30 % 2 == 0);
        if (!(isBlinkOff && _leftScore >= WinningScore))
        {
            renderer.DrawColor = _left.Color;
            Digits.Draw(renderer, _leftScore, (Court.Width / 2) - scoreGap - Digits.MeasureWidth(_leftScore), scoreY);
        }

        if (!(isBlinkOff && _rightScore >= WinningScore))
        {
            renderer.DrawColor = _right.Color;
            Digits.Draw(renderer, _rightScore, (Court.Width / 2) + scoreGap, scoreY);
        }

        renderer.DrawColor = _left.Color;
        renderer.RenderRectangleFill(_left.Bounds);
        renderer.DrawColor = _right.Color;
        renderer.RenderRectangleFill(_right.Bounds);

        if (!IsGameOver)
        {
            renderer.DrawColor = Rgba8U.White;
            renderer.RenderRectangleFill(_ball.Bounds);
        }

        if (_frameNumber >= frameCount)
        {
            FinishAutoPlay(renderer);
        }

        renderer.Present();
    }

    // For the tests in tests/DnaEngine.Testing.Tests
    [DeveloperCommand("The score: the left player's, a dash, and the right one's")]
    private string Score()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_leftScore}-{_rightScore}");
    }

    [DeveloperCommand("How high the paddles are: the left one, and the right one", Name = "paddles")]
    private string PaddleHeights()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_left.Y} {_right.Y}");
    }

    [DeveloperCommand("Where the ball is: how far from the left, and how far from the top", Name = "ball")]
    private string BallPosition()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_ball.Position.X} {_ball.Position.Y}");
    }

    protected override void OnExit()
    {
        _window.Dispose();
    }

    private void FinishAutoPlay(Renderer2D renderer)
    {
        Console.WriteLine($"Paddles: {_leftScore}–{_rightScore} after {_frameNumber} frames, {_gamesFinished} games finished, {_ball.PaddleHitCount} paddle hits");
        if (screenshotFilePath != null)
        {
            var isSaved = Screenshot.TrySave(renderer, screenshotFilePath);
            Console.WriteLine(isSaved ? $"Paddles: saved {screenshotFilePath}" : $"Paddles: couldn't save {screenshotFilePath}");
        }

        Exit();
    }

    private void MovePaddles(TimeSpan deltaTime)
    {
        if (IsAutoPlaying)
        {
            _left.FollowBall(_ball, deltaTime);
        }
        else
        {
            _left.Move(Direction(_isLeftUpDown, _isLeftDownDown), deltaTime);
        }

        if (_isRightPlayedByPerson)
        {
            _right.Move(Direction(_isRightUpDown, _isRightDownDown), deltaTime);
        }
        else
        {
            _right.FollowBall(_ball, deltaTime);
        }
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
                _isRightPlayedByPerson |= isDown && !IsAutoPlaying;
                break;
            case KeyboardKey.Down:
                _isRightDownDown = isDown;
                _isRightPlayedByPerson |= isDown && !IsAutoPlaying;
                break;
            default:
                break;
        }
    }

    private void StartServe(int direction)
    {
        _ball.Reset();
        _serveDirection = direction;
        _serveCountdown = ServeDelay;
    }

    private void StartNewGame()
    {
        _leftScore = 0;
        _rightScore = 0;
        _left.Reset();
        _right.Reset();
        StartServe(direction: _serveNumber % 2 == 0 ? 1 : -1);
    }
}
