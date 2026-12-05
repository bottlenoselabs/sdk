// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/input/04-gamepad-events of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Input;

/// <summary>
///     Shows what happens on all gamepads, as messages that move down. With events, nothing is missed, also when frames take long.
/// </summary>
internal sealed class GamepadEvents(Game game) : RendererExample(game)
{
    // Moving a stick or a trigger sends many events, so only a few of them are shown
    private static readonly TimeSpan TimeBetweenMoves = TimeSpan.FromMilliseconds(40);

    private EventMessages _messages = null!;
    private TimeSpan _nextAxisTime;

    public override bool TryStart()
    {
        // Messages use the window's own size
        Renderer.SetLogicalSize(0, 0, LogicalPresentation.Disabled);
        _messages = new EventMessages(this, Game.Window);
        _messages.Add(0, "Please plug in a gamepad.");

        // Those that were connected before this example was shown
        foreach (var gamepad in Game.Gamepads)
        {
            OnGamepadConnected(gamepad);
        }

        return true;
    }

    public override void OnGamepadConnected(Gamepad gamepad)
    {
        _messages.Add(gamepad.Id, $"Gamepad #{gamepad.Id} ('{gamepad.Name}') added");
        if (gamepad.Mapping.Length > 0)
        {
            _messages.Add(gamepad.Id, $"Gamepad #{gamepad.Id} mapping: {gamepad.Mapping}");
        }
    }

    public override void OnGamepadDisconnected(Gamepad gamepad)
    {
        _messages.Add(gamepad.Id, $"Gamepad #{gamepad.Id} removed");
    }

    public override void OnGamepadButtonDown(in GamepadButtonEvent e)
    {
        _messages.Add(e.Gamepad.Id, $"Gamepad #{e.Gamepad.Id} button {Gamepad.GetMappingName(e.Button)} -> PRESSED");
    }

    public override void OnGamepadButtonUp(in GamepadButtonEvent e)
    {
        _messages.Add(e.Gamepad.Id, $"Gamepad #{e.Gamepad.Id} button {Gamepad.GetMappingName(e.Button)} -> RELEASED");
    }

    public override void OnGamepadAxisMove(in GamepadAxisEvent e)
    {
        if (Time >= _nextAxisTime)
        {
            _nextAxisTime = Time + TimeBetweenMoves;
            _messages.Add(e.Gamepad.Id, $"Gamepad #{e.Gamepad.Id} axis {Gamepad.GetMappingName(e.Axis)} -> {e.RawValue}");
        }
    }

    public override void OnJoystickBatteryChanged(in JoystickBatteryEvent e)
    {
        // A gamepad is a joystick too, with the same number
        if (e.Joystick.IsGamepad)
        {
            _messages.Add(e.Joystick.Id, $"Gamepad #{e.Joystick.Id} battery -> {EventMessages.FormatBattery(e)}");
        }
    }

    public override void OnDraw()
    {
        _messages.Draw();
    }
}
