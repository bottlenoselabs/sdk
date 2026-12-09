// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;
using static bottlenoselabs.SDL.Interop;

namespace Examples.SDL.Input;

internal sealed class EventMessages(Example example, Window window)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(3.5);

    private readonly Rgba8U[] _colors = CreateColors();
    private readonly List<Message> _messages = [];

    public static string FormatBattery(in JoystickBatteryEvent e)
    {
        var state = e.State switch
        {
            PowerState.OnBattery => "ON BATTERY",
            PowerState.NoBattery => "NO BATTERY",
            PowerState.Charging => "CHARGING",
            PowerState.Charged => "CHARGED",
            _ => "UNKNOWN"
        };

        return $"{state} - {e.Percent ?? -1}%";
    }

    public void Add(int deviceId, string text)
    {
        _messages.Add(new Message { Text = text, Color = _colors[deviceId % _colors.Length], StartTime = example.Time });
    }

    public void Draw()
    {
        var renderer = window.Renderer!;
        renderer.DrawColor = Rgba8U.Black;
        renderer.Clear();

        _messages.RemoveAll(message => example.Time - message.StartTime >= Lifetime);
        var previousY = float.PositiveInfinity;
        foreach (var message in _messages)
        {
            var age = (float)((example.Time - message.StartTime) / Lifetime);
            var x = (window.Size.Width - (message.Text.Length * Renderer2D.DebugTextCharacterSize)) / 2f;
            var y = window.Size.Height * age;
            if (previousY - y < Renderer2D.DebugTextCharacterSize)
            {
                message.StartTime = example.Time;
                break;
            }

            renderer.DrawColor = message.Color with { A = (byte)(255 * (1 - age)) };
            renderer.RenderDebugText(message.Text, x, y);
            previousY = y;
        }

        renderer.Present();
    }

    private static Rgba8U[] CreateColors()
    {
        var colors = new Rgba8U[64];
        colors[0] = Rgba8U.White;
        for (var i = 1; i < colors.Length; i++)
        {
            colors[i] = new Rgba8U((byte)SDL_rand(255), (byte)SDL_rand(255), (byte)SDL_rand(255), 255);
        }

        return colors;
    }

    private sealed class Message
    {
        public required string Text { get; init; }

        public required Rgba8U Color { get; init; }

        public required TimeSpan StartTime { get; set; }
    }
}
