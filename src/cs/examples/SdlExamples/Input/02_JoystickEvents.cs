// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/input/02-joystick-events of SDL: see README.md
using System.Globalization;
using bottlenoselabs.SDL;

namespace SdlExamples.Input;

/// <summary>
///     Shows what happens on all joysticks, as messages that move down. With events, nothing is missed, also when frames take long.
/// </summary>
internal sealed class JoystickEvents(Game game) : Example(game)
{
    // Moving an axis or a ball sends many events, so only a few of them are shown
    private static readonly TimeSpan TimeBetweenMoves = TimeSpan.FromMilliseconds(40);

    private readonly EventMessages _messages = new();
    private TimeSpan _nextAxisTime;
    private TimeSpan _nextBallTime;

    public override bool TryStart()
    {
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
            _messages.Add(e.Joystick.Id, string.Create(CultureInfo.InvariantCulture, $"Joystick #{e.Joystick.Id} axis {e.Axis} -> {e.Value:0.00}"));
        }
    }

    public override void OnJoystickHatMove(in JoystickHatEvent e)
    {
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} hat {e.Hat} -> {e.Value}");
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
        _messages.Add(e.Joystick.Id, $"Joystick #{e.Joystick.Id} battery -> {e.State} - {e.Percent?.ToString(CultureInfo.InvariantCulture) ?? "?"}%");
    }

    public override void OnDraw()
    {
        _messages.Draw(Renderer, Time);
    }
}
