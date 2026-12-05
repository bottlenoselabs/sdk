// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

// Changed from examples/asyncio/01-load-bitmaps of SDL: see README.md
using bottlenoselabs.DnaEngine;

namespace Examples.SDL.AsyncIO;

/// <summary>
///     Loads images in the background, and draws each as soon as it's there.
/// </summary>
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
        _queue = Game.FileSystem.CreateQueue();
        foreach (var path in Rectangles.Keys)
        {
            // Without one of them, the others are still drawn
            _ = _queue.TryLoad(path);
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
        // They can be done in any order
        if (!_queue!.TryTake(out var path, out var file) || file == null)
        {
            return;
        }

        // Only reading the file is done in the background, as textures are for the main thread
        using (file)
        {
            if (Game.FileSystem.TryLoadImage(file, out var surface))
            {
                using (surface)
                {
                    _textures.Add(path, Renderer.CreateTextureFrom(surface));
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
