// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/input/02-joystick-events of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Input;

/// <summary>
///     Shows what happens on all joysticks, as messages that move down. With events, nothing is missed, also when frames take long.
/// </summary>
internal sealed class JoystickEvents(Game game) : RendererExample(game)
{
    // Moving an axis or a ball sends many events, so only a few of them are shown
    private static readonly TimeSpan TimeBetweenMoves = TimeSpan.FromMilliseconds(40);

    private EventMessages _messages = null!;
    private TimeSpan _nextAxisTime;
    private TimeSpan _nextBallTime;

    public override bool TryStart()
    {
        // Messages use the window's own size
        Renderer.SetLogicalSize(0, 0, LogicalPresentation.Disabled);
        _messages = new EventMessages(this, Game.Window);
        _messages.Add(0, "Please plug in a joystick.");

        // Those that were connected before this example was shown
        foreach (var joystick in Game.Joysticks)
        {
            OnJoystickConnected(joystick);
        }

        return true;
    }

    public override void OnJoystickConnected(Joystick joystick)
    {
        _messages.Add(joystick.Id, $"Joystick #{joystick.Id} ('{joystick.Name}') added");
    }

    public override void OnJoystickDisconnected(Joystick joystick)
    {
        _messages.Add(joystick.Id, $"Joystick #{joystick.Id} removed");
    }

    public override void OnJoystickButtonDown(in JoystickButtonEvent e)
    {
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} button {e.Button} -> PRESSED");
    }

    public override void OnJoystickButtonUp(in JoystickButtonEvent e)
    {
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} button {e.Button} -> RELEASED");
    }

    public override void OnJoystickAxisMove(in JoystickAxisEvent e)
    {
        if (Time >= _nextAxisTime)
        {
            _nextAxisTime = Time + TimeBetweenMoves;
            _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} axis {e.Axis} -> {e.RawValue}");
        }
    }

    public override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        // Two directions at once are a diagonal
        var directions = e.Value switch
        {
            JoystickHat.None => "CENTERED",
            JoystickHat.Up => "UP",
            JoystickHat.Right => "RIGHT",
            JoystickHat.Down => "DOWN",
            JoystickHat.Left => "LEFT",
            JoystickHat.Right | JoystickHat.Up => "RIGHT+UP",
            JoystickHat.Right | JoystickHat.Down => "RIGHT+DOWN",
            JoystickHat.Left | JoystickHat.Up => "LEFT+UP",
            JoystickHat.Left | JoystickHat.Down => "LEFT+DOWN",
            _ => "UNKNOWN"
        };
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} hat {e.Hat} -> {directions}");
    }

    public override void OnJoystickBallMove(in JoystickBallEvent e)
    {
        if (Time >= _nextBallTime)
        {
            _nextBallTime = Time + TimeBetweenMoves;
            _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} ball {e.Ball} -> {e.PositionDelta.X}, {e.PositionDelta.Y}");
        }
    }

    public override void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} battery -> {EventMessages.FormatBattery(e)}");
    }

    public override void OnDraw()
    {
        _messages.Draw();
    }
}
