// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.SDL;
using static bottlenoselabs.SDL.Interop;

namespace SdlExamples.Input;

/// <summary>
///     Messages that move from the top of the window to the bottom and fade, for <see cref="JoystickEvents" /> and <see cref="GamepadEvents" />.
/// </summary>
internal sealed class EventMessages
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(3.5);

    // One for each device. The first one is white, for messages that aren't about a device
    private readonly Rgba8U[] _colors = new Rgba8U[64];
    private readonly List<Message> _messages = [];

    public EventMessages()
    {
        _colors[0] = Rgba8U.White;
        for (var i = 1; i < _colors.Length; i++)
        {
            _colors[i] = new Rgba8U((byte)SDL_rand(255), (byte)SDL_rand(255), (byte)SDL_rand(255), 255);
        }
    }

    public void Add(int deviceId, string text)
    {
        _messages.Add(new Message { Text = text, Color = _colors[deviceId % _colors.Length] });
    }

    public void Draw(Renderer2D renderer, TimeSpan time)
    {
        renderer.DrawColor = Rgba8U.Black;
        renderer.Clear();

        _messages.RemoveAll(message => time - message.StartTime >= Lifetime);
        var previousY = float.PositiveInfinity;
        foreach (var message in _messages)
        {
            if (message.StartTime == null)
            {
                // It waits until the message before it has moved out of its way
                if (previousY < Renderer2D.DebugTextCharacterSize)
                {
                    break;
                }

                message.StartTime = time;
            }

            // From 0 to 1
            var age = (float)((time - message.StartTime.Value) / Lifetime);
            var x = (Example.Width - (message.Text.Length * Renderer2D.DebugTextCharacterSize)) / 2f;
            var y = Example.Height * age;
            renderer.DrawColor = message.Color with { A = (byte)(255 * (1 - age)) };
            renderer.RenderDebugText(message.Text, x, y);
            previousY = y;
        }

        renderer.Present();
    }

    private sealed class Message
    {
        public required string Text { get; init; }

        public required Rgba8U Color { get; init; }

        // Null while it waits
        public TimeSpan? StartTime { get; set; }
    }
}
