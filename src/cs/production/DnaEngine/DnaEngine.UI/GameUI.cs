// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.Text;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Interop;

namespace bottlenoselabs.DnaEngine.UI;

/// <summary>
///     The user interface of a game, such as its HUD, menus, inventory, and markers in its world: described again each frame, in panels of
///     boxes, images, texts and buttons, laid out in rows, columns and grids. A panel can be on the screen or anywhere in a 3D world, and
///     it's sharp at any size and angle. Buttons are pressed with the mouse, even in the world, or with the keyboard or a gamepad, which
///     move the focus between them.
/// </summary>
/// <remarks>
///     Give it all events with <see cref="HandleEvent" />. Each frame, call <see cref="BeginFrame" />, describe the panels, then
///     <see cref="TryUpload" /> them before the render pass, and <see cref="Draw" /> them in it, after the world. It makes no garbage in
///     a frame, once it has made the texts it needs.
/// </remarks>
/// <example>
///     <code>
///     // Once
///     GameUI.TryCreate(device, window, font, out var ui);
///
///     // Each frame
///     ui.BeginFrame(deltaTime);
///     ui.BeginPanel(1, UIPlacement.OnScreen(new Vector2(20, 20), screenSize), new Vector2(300, 200));
///     ui.Text($"Health: {health}");
///     if (ui.Button("Quit"))
///     {
///         Exit();
///     }
///
///     ui.EndPanel();
///     ui.TryUpload(commandBuffer);
///     // In the render pass
///     ui.Draw(renderPass);
///     </code>
/// </example>
[PublicAPI]
public sealed partial class GameUI : Disposable
{
    private readonly GpuDevice _device;
    private readonly Window _window;
    private readonly uint _windowId;
    private readonly GpuFont _font;
    private readonly bool _isLinearTarget;
    private bool _isFrameBegun;

    private unsafe GameUI(
        GpuDevice device,
        Window window,
        GpuFont font,
        GpuTextureFormat colorFormat)
    {
        _device = device;
        _window = window;
        _windowId = SDL_GetWindowID(window.HandleTyped).Data;
        _font = font;
        _isLinearTarget = IsSrgb(colorFormat);
    }

    /// <summary>
    ///     Gets or sets how the user interface looks from here on. Make a style once for each look, such as one for the HUD and one for a
    ///     terminal in the world, and set it before each panel that has it.
    /// </summary>
    public UIStyle Style { get; set; } = new();

    /// <summary>
    ///     Attempts to create a user interface for a window.
    /// </summary>
    /// <param name="device">The device to draw with, which has claimed the window.</param>
    /// <param name="window">The window it's drawn in, and whose mouse it uses.</param>
    /// <param name="font">The font of its texts.</param>
    /// <param name="ui">If successful, the user interface; otherwise, <c>null</c>.</param>
    /// <param name="depthFormat">
    ///     The format of the render pass's depth texture, if it has one. Panels in a 3D world are then hidden behind what's closer, unless
    ///     their <see cref="UIPlacement.IsDepthTested" /> is false.
    /// </param>
    /// <returns><c>true</c> if the user interface was created; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentException">The window hasn't been claimed by a GPU device.</exception>
    public static bool TryCreate(
        GpuDevice device,
        Window window,
        GpuFont font,
        [NotNullWhen(true)] out GameUI? ui,
        GpuTextureFormat depthFormat = GpuTextureFormat.Invalid)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(font);
        if (window.Swapchain == null)
        {
            throw new ArgumentException("A GPU device has to claim the window first.", nameof(window));
        }

        var colorFormat = window.Swapchain.TextureFormat;
        ui = new GameUI(device, window, font, colorFormat);
        if (ui.TryCreateResources(colorFormat, depthFormat))
        {
            return true;
        }

        ui.Dispose();
        ui = null;
        return false;
    }

    /// <summary>
    ///     Begins a frame. Panels can be described after this, until <see cref="TryUpload" />.
    /// </summary>
    /// <param name="deltaTime">The time since the previous frame, for repeating the focus's moves while a gamepad's direction is held.</param>
    public void BeginFrame(TimeSpan deltaTime)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);

        // The previous frame wasn't drawn
        if (_isFrameBegun)
        {
            EndFrame();
        }

        HoverInRelativeMouseMode();
        _isFrameBegun = true;
        _isUploaded = false;
        _panels.Clear();
        _boxes.Clear();
        _textItems.Clear();
        _children.Clear();
        _focusables.Clear();
        _usedTextCount = 0;
        BeginInputFrame(deltaTime);
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        if (!isDisposing)
        {
            return;
        }

        foreach (var text in _texts)
        {
            text.Dispose();
        }

        DisposeDrawing();
    }

    private void EndFrame()
    {
        if (_containerCount > 0)
        {
            throw new InvalidOperationException("A panel, row, column, grid, box or button wasn't ended.");
        }

        _isFrameBegun = false;
        EndInputFrame();
        SortPanels();
    }

    // sRGB is a curve, with a straight line for the darkest colors
    private static float ToLinear(float srgb)
    {
        return srgb <= 0.04045f ? srgb / 12.92f : MathF.Pow((srgb + 0.055f) / 1.055f, 2.4f);
    }

    private static bool IsSrgb(GpuTextureFormat format)
    {
        return format is
            (>= GpuTextureFormat.R8G8B8A8_UNORM_SRGB and <= GpuTextureFormat.BC7_RGBA_UNORM_SRGB) or
            (>= GpuTextureFormat.ASTC_4x4_UNORM_SRGB and <= GpuTextureFormat.ASTC_12x12_UNORM_SRGB);
    }

    // Colors are sRGB. A texture in an sRGB format turns linear ones into sRGB when it's drawn in, so it needs them linear. The panel's
    // opacity fades them
    private Vector4 ToShaderColor(Rgba32F color, float opacity)
    {
        var alpha = color.A * opacity;
        if (!_isLinearTarget)
        {
            return new Vector4(color.R, color.G, color.B, alpha);
        }

        return new Vector4(ToLinear(color.R), ToLinear(color.G), ToLinear(color.B), alpha);
    }
}
