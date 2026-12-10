// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine;

namespace Examples.SDL.AsyncIO;

internal sealed class LoadBitmaps(Game game) : RendererExample(game)
{
    private static readonly Dictionary<string, RectangleF> Rectangles = new()
    {
        ["Images/sample.png"] = new RectangleF(116, 156, 408, 167),
        ["Images/gamepad_front.png"] = new RectangleF(20, 200, 96, 60),
        ["Images/speaker.png"] = new RectangleF(525, 180, 96, 96),
        ["Images/icon2x.png"] = new RectangleF(288, 375, 64, 64)
    };

    private readonly Dictionary<string, Texture> _textures = [];
    private NativeFileQueue? _queue;

    public override bool TryStart()
    {
        if (!Game.FileSystem.CreateQueue().TryGetValue(out _queue))
        {
            return false;
        }

        foreach (var path in Rectangles.Keys)
        {
            _ = _queue.Load(path);
        }

        return true;
    }

    public override void OnStop()
    {
        _queue?.Dispose();
        foreach (var texture in _textures.Values)
        {
            texture.Dispose();
        }
    }

    public override void OnUpdate(TimeSpan deltaTime)
    {
        if (!_queue!.TryTake(out var path, out var fileResult) || !fileResult.TryGetValue(out var file))
        {
            return;
        }

        using (file)
        {
            if (Game.FileSystem.LoadImage(file).TryGetValue(out var surface))
            {
                using (surface)
                {
                    if (Renderer.CreateTextureFrom(surface).TryGetValue(out var texture))
                    {
                        _textures.Add(path, texture);
                    }
                }
            }
        }
    }

    public override void OnDraw()
    {
        Renderer.DrawColor = Rgba8U.Black;
        Renderer.Clear();
        foreach (var (path, rectangle) in Rectangles)
        {
            if (_textures.TryGetValue(path, out var texture))
            {
                Renderer.RenderTexture(texture, destinationRectangle: rectangle);
            }
        }

        Renderer.Present();
    }
}
