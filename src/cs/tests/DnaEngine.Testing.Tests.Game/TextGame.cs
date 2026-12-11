// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Globalization;
using System.Numerics;
using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.DnaEngine.Testing.Tests.Game;

internal sealed partial class TextGame(ApplicationOptions options) : Application(options)
{
    private Window _window = null!;
    private GpuDevice _device = null!;
    private GpuFont? _font;
    private TextRenderer? _screenRenderer;
    private TextRenderer? _worldRenderer;
    private GpuTexture? _depthTexture;
    private GpuText _plain = null!;
    private GpuText _styled = null!;
    private GpuText _world = null!;
    private GpuText _counter = null!;
    private int _frame;

    protected override void OnStart()
    {
        using var windowOptions = new WindowOptions { Title = "Text", Width = TextScene.Width, Height = TextScene.Height };
        var windowResult = CreateWindow(windowOptions);
        if (!windowResult.TryGetValue(out var window))
        {
            throw new InvalidOperationException(windowResult.Error.Message);
        }

        _window = window;
        var deviceResult = CreateGpuDevice();
        if (!deviceResult.TryGetValue(out var device))
        {
            throw new InvalidOperationException(deviceResult.Error.Message);
        }

        _device = device;

        if (_device.ClaimWindow(_window).IsError ||
            !_device.LoadFont(TextScene.FontPath).TryGetValue(out _font) ||
            !TextRenderer.Create(_device, _window.Swapchain!.TextureFormat).TryGetValue(out _screenRenderer) ||
            !TextRenderer.Create(_device, _window.Swapchain.TextureFormat, _device.SupportedDepthStencilTargetFormat).TryGetValue(out _worldRenderer))
        {
            throw new InvalidOperationException("The GPU device couldn't use the window, the font or the text renderers.");
        }

        if (!_font.CreateText(TextScene.PlainString).TryGetValue(out var plain) ||
            !_font.CreateText(TextScene.StyledString).TryGetValue(out var styled) ||
            !_font.CreateText(TextScene.WorldString).TryGetValue(out var world) ||
            !_font.CreateText().TryGetValue(out var counter))
        {
            throw new InvalidOperationException("Creating the texts failed.");
        }

        (_plain, _styled, _world, _counter) = (plain, styled, world, counter);
        _plain.Size = TextScene.Size;
        _styled.Size = TextScene.Size;
        _world.Size = 1;
        _counter.Size = TextScene.Size;
    }

    protected override void OnDraw(TimeSpan deltaTime)
    {
        if (!_device.GetCommandBuffer().TryGetValue(out var commandBuffer))
        {
            return;
        }

        if (commandBuffer.TryGetSwapchainTexture(_window, out var texture) && TryUpdateDepthTexture(texture.Width, texture.Height))
        {
            Draw(commandBuffer, texture);
        }

        commandBuffer.Submit();
    }

    protected override void OnExit()
    {
        _depthTexture?.Dispose();
        _worldRenderer?.Dispose();
        _screenRenderer?.Dispose();
        _font?.Dispose();
        _device.ReleaseWindow(_window);
        _device.Dispose();
        _window.Dispose();
    }

    [DeveloperCommand("Whether the font can draw each character of the text", Name = "can-draw")]
    private bool CanDraw(string text)
    {
        return _font!.CanDraw(text);
    }

    [DeveloperCommand("How far the plain text's baseline is from its top, and how high its capitals are, in pixels")]
    private string Measures()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_plain.GetBaseline(0)} {_font!.CapHeight * _plain.Size}");
    }

    [DeveloperCommand("How much memory the process has allocated, in bytes")]
    private static long Allocated()
    {
        return GC.GetTotalAllocatedBytes(true);
    }

    private void Draw(GpuCommandBuffer commandBuffer, GpuTexture texture)
    {
        _screenRenderer!.Add(_plain, Matrix4x4.CreateTranslation(new Vector3(TextScene.PlainPosition, 0)), Rgba32F.White);
        _screenRenderer.Add(_styled, Matrix4x4.CreateTranslation(new Vector3(TextScene.StyledPosition, 0)), TextScene.Style);
        _frame++;
        _counter.SetString($"Frame {_frame}");
        _screenRenderer.Add(_counter, Matrix4x4.CreateTranslation(0, texture.Height, 0), Rgba32F.White);
        _worldRenderer!.Add(_world, TextScene.CreateWorldTransform(_world.Width, _world.Height), Rgba32F.White);
        _ = _screenRenderer.Upload(commandBuffer);
        _ = _worldRenderer.Upload(commandBuffer);

        var screenPass = commandBuffer.BeginRenderPass(null, new GpuRenderTargetInfoColor
        {
            Texture = texture,
            ClearColor = Rgba32F.Black,
            LoadOperation = GpuRenderTargetLoadOperation.Clear,
            StoreOp = GpuRenderTargetStoreOp.Store
        });
        _screenRenderer.Draw(screenPass, TextRenderer.CreateScreenProjection(texture.Width, texture.Height));
        screenPass.End();

        var worldPass = commandBuffer.BeginRenderPass(
            new GpuRenderTargetInfoDepthStencil
            {
                Texture = _depthTexture,
                ClearDepth = 1,
                LoadOperation = GpuRenderTargetLoadOperation.Clear,
                StoreOp = GpuRenderTargetStoreOp.DontCare,
                StencilLoadOperation = GpuRenderTargetLoadOperation.DontCare,
                StencilStoreOp = GpuRenderTargetStoreOp.DontCare
            },
            new GpuRenderTargetInfoColor
            {
                Texture = texture,
                LoadOperation = GpuRenderTargetLoadOperation.Load,
                StoreOp = GpuRenderTargetStoreOp.Store
            });
        _worldRenderer.Draw(worldPass, TextScene.CreateWorldViewProjection((float)texture.Width / texture.Height));
        worldPass.End();
    }

    private bool TryUpdateDepthTexture(int width, int height)
    {
        if (_depthTexture != null && _depthTexture.Width == width && _depthTexture.Height == height)
        {
            return true;
        }

        _depthTexture?.Dispose();
        using var textureOptions = new GpuTextureOptions
        {
            Type = GpuTextureType.TwoDimensional,
            Format = _device.SupportedDepthStencilTargetFormat,
            Usage = GpuTextureUsages.DepthStencilRenderTarget,
            Width = width,
            Height = height,
            LayersCountOrDepth = 1,
            MipmapLevelsCount = 1
        };
        return _device.CreateTexture(textureOptions).TryGetValue(out _depthTexture);
    }
}
