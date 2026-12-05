// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/demo/01-snake of SDL: see README.md
using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Demo;

/// <summary>
///     The game Snake: steer with the arrow keys or with the hat of a joystick. R starts again, and Q quits.
/// </summary>
internal sealed class Snake(Game game) : RendererExample(game)
{
    private const int CellSize = 24;
    private const int ColumnsCount = 24;
    private const int RowsCount = 18;
    private const int CellsCount = ColumnsCount * RowsCount;
    private const int FoodCount = 4;
    private const int StartLength = 4;

    private static readonly TimeSpan StepTime = TimeSpan.FromMilliseconds(125);
    private static readonly Rgba8U FoodColor = new(80, 80, 255, 255);
    private static readonly Rgba8U BodyColor = new(0, 128, 0, 255);
    private static readonly Rgba8U HeadColor = Rgba8U.Yellow;

    private readonly Cell[] _cells = new Cell[CellsCount];
    private Position _head;
    private Position _tail;
    private Cell _nextDirection;
    private int _growth;
    private int _occupiedCount;
    private TimeSpan _timeSinceStep;

    // A part of the snake is the direction in which the next part is, so the tail knows where to go
    private enum Cell
    {
        Empty,
        Right,
        Up,
        Left,
        Down,
        Food
    }

    public override Size StartWindowSize => new() { Width = ColumnsCount * CellSize, Height = RowsCount * CellSize };

    public override bool TryStart()
    {
        Renderer.SetLogicalSize(StartWindowSize.Width, StartWindowSize.Height);
        Restart();
        return true;
    }

    public override void OnKeyDown(in KeyboardEvent e)
    {
        switch (e.Button)
        {
            case KeyboardButton.Q:
                Game.Exit();
                break;
            case KeyboardButton.R:
                Restart();
                break;
            case KeyboardButton.Right:
                Turn(Cell.Right);
                break;
            case KeyboardButton.Up:
                Turn(Cell.Up);
                break;
            case KeyboardButton.Left:
                Turn(Cell.Left);
                break;
            case KeyboardButton.Down:
                Turn(Cell.Down);
                break;
        }
    }

    public override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        // Only the first joystick steers
        if (e.Joystick != Game.Joysticks[0])
        {
            return;
        }

        switch (e.Value)
        {
            case JoystickHat.Right:
                Turn(Cell.Right);
                break;
            case JoystickHat.Up:
                Turn(Cell.Up);
                break;
            case JoystickHat.Left:
                Turn(Cell.Left);
                break;
            case JoystickHat.Down:
                Turn(Cell.Down);
                break;
        }
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        // Several steps if the last frame took long
        _timeSinceStep += deltaTime;
        while (_timeSinceStep >= StepTime)
        {
            _timeSinceStep -= StepTime;
            Step();
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        for (var x = 0; x < ColumnsCount; x++)
        {
            for (var y = 0; y < RowsCount; y++)
            {
                var position = new Position(x, y);
                var cell = _cells[position.Index];
                if (cell != Cell.Empty)
                {
                    DrawCell(position, cell == Cell.Food ? FoodColor : BodyColor);
                }
            }
        }

        DrawCell(_head, HeadColor);
        Renderer.Present();
    }

    private void Restart()
    {
        Array.Clear(_cells);
        _head = new Position(ColumnsCount / 2, RowsCount / 2);
        _tail = _head;
        _nextDirection = Cell.Right;
        _growth = StartLength - 1;
        _occupiedCount = StartLength - 1;
        _cells[_tail.Index] = Cell.Right;
        for (var i = 0; i < FoodCount; i++)
        {
            AddFood();
        }
    }

    private void AddFood()
    {
        Position position;
        do
        {
            position = new Position(SDL_rand(ColumnsCount), SDL_rand(RowsCount));
        }
        while (_cells[position.Index] != Cell.Empty);

        _cells[position.Index] = Cell.Food;
        _occupiedCount++;
    }

    private void Turn(Cell direction)
    {
        // It can't go back into itself
        var opposite = direction switch
        {
            Cell.Right => Cell.Left,
            Cell.Up => Cell.Down,
            Cell.Left => Cell.Right,
            _ => Cell.Up
        };
        if (_cells[_head.Index] != opposite)
        {
            _nextDirection = direction;
        }
    }

    private void Step()
    {
        // While the snake grows, its tail stays
        if (_growth > 0)
        {
            _growth--;
        }
        else
        {
            var tailDirection = _cells[_tail.Index];
            _cells[_tail.Index] = Cell.Empty;
            _tail = _tail.GetNext(tailDirection);
        }

        var previousHead = _head;
        _head = _head.GetNext(_nextDirection);
        var hitCell = _cells[_head.Index];
        if (hitCell is not (Cell.Empty or Cell.Food))
        {
            Restart();
            return;
        }

        _cells[previousHead.Index] = _nextDirection;
        _cells[_head.Index] = _nextDirection;
        if (hitCell != Cell.Food)
        {
            return;
        }

        if (_occupiedCount == CellsCount)
        {
            // There's no room for more food: the player has won
            Restart();
            return;
        }

        AddFood();
        _growth++;
    }

    private void DrawCell(Position position, Rgba8U color)
    {
        Renderer.DrawColor = color;
        Renderer.RenderRectangleFill(new RectangleF(position.X * CellSize, position.Y * CellSize, CellSize, CellSize));
    }

    private readonly record struct Position(int X, int Y)
    {
        public int Index => (Y * ColumnsCount) + X;

        // It comes back in on the other side
        public Position GetNext(Cell direction)
        {
            return direction switch
            {
                Cell.Right => this with { X = (X + 1) % ColumnsCount },
                Cell.Up => this with { Y = (Y + RowsCount - 1) % RowsCount },
                Cell.Left => this with { X = (X + ColumnsCount - 1) % ColumnsCount },
                _ => this with { Y = (Y + 1) % RowsCount }
            };
        }
    }
}
