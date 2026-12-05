// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/audio/05-planar-data of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.Audio;

/// <summary>
///     Two buttons, each with a sound for only one of the two speakers.
/// </summary>
internal sealed class PlanarData(Game game) : RendererExample(game)
{
    private static readonly RectangleF LeftButton = new(100, 170, 100, 100);
    private static readonly RectangleF RightButton = new(440, 170, 100, 100);

    private ReadOnlyMemory<byte> _left;
    private ReadOnlyMemory<byte> _right;
    private AudioStream? _stream;
    private RectangleF? _playingButton;

    public override bool TryStart()
    {
        // The files have only samples, for one channel. This says what they are
        var spec = new AudioSpec(AudioFormat.Unsigned8, 2, 4000);
        if (!TryLoadSamples("Sounds/left.raw", out _left) ||
            !TryLoadSamples("Sounds/right.raw", out _right) ||
            !Game.TryOpenAudioStream(spec, out _stream))
        {
            return false;
        }

        _stream.Resume();
        return true;
    }

    public override void OnStop()
    {
        _stream?.Dispose();
    }

    public override void OnMouseDown(in MouseButtonEvent e)
    {
        if (_playingButton != null)
        {
            return;
        }

        // The channel without samples is silent
        var position = Renderer.GetPositionFromWindow(e.Position);
        if (LeftButton.Contains(position))
        {
            _stream!.PutChannels(_left, default);
            _playingButton = LeftButton;
        }
        else if (RightButton.Contains(position))
        {
            _stream!.PutChannels(default, _right);
            _playingButton = RightButton;
        }

        // Nothing comes after it
        _stream!.Flush();
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        if (_stream!.QueuedSize == 0)
        {
            _playingButton = null;
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        DrawButton(LeftButton, "LEFT");
        DrawButton(RightButton, "RIGHT");
        Renderer.Present();
    }

    private void DrawButton(RectangleF button, string text)
    {
        Renderer.DrawColor = button == _playingButton ? new Rgba8U(0, 255, 0, 255) : Rgba8U.Blue;
        Renderer.RenderRectangleFill(button);
        Renderer.DrawColor = Rgba8U.White;
        DrawCenteredText(text, button.X + (button.Width / 2), button.Y + ((button.Height - Renderer2D.DebugTextCharacterSize) / 2));
    }

    private bool TryLoadSamples(string path, out ReadOnlyMemory<byte> samples)
    {
        samples = default;
        if (!Game.FileSystem.TryLoadFile(path, out var file))
        {
            return false;
        }

        using (file)
        {
            samples = file.Bytes.ToArray();
            return true;
        }
    }
}
