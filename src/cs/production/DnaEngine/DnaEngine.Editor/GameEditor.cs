// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.ImGui;
using bottlenoselabs.SDL;

namespace bottlenoselabs.DnaEngine.Editor;

/// <summary>
///     Tools for making a game, shown over it while it runs: its assets, which Assetyard cooks again when they're saved, the errors of those
///     that can't be cooked, and a viewer for its models. The game can add its own with <see cref="bottlenoselabs.ImGui.Gui" />.
/// </summary>
/// <remarks>
///     <para>
///         Give it all events with <see cref="HandleEvent" />. Each frame, call <see cref="BeginFrame" />, show the game's own tools if
///         <see cref="IsShown" />, and call <see cref="Draw" /> after the game's own drawing.
///     </para>
///     <para>
///         In Debug builds of games made with <c>bottlenoselabs.Sdk.GameApp</c>, it runs <c>assetyard watch</c> for the game's project until it's
///         disposed. Don't also run it in a terminal.
///     </para>
/// </remarks>
[PublicAPI]
public sealed class GameEditor : Disposable
{
    private readonly AssetsPanel _assetsPanel;
    private readonly ModelsPanel _modelsPanel;

    private GameEditor(
        ImGuiOverlay overlay,
        AssetsPanel assetsPanel,
        ModelsPanel modelsPanel)
    {
        Overlay = overlay;
        _assetsPanel = assetsPanel;
        _modelsPanel = modelsPanel;
    }

    /// <summary>
    ///     Gets what shows the editor. For the game's own tools: whether the mouse or keyboard is used by them, and the game's textures.
    /// </summary>
    public ImGuiOverlay Overlay { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the editor is shown. Default is <c>true</c>. Assets are cooked either way.
    /// </summary>
    public bool IsShown { get; set; } = true;

    /// <summary>
    ///     Attempts to create the editor, for the application that's running.
    /// </summary>
    /// <param name="device">The GPU device, which has claimed the window.</param>
    /// <param name="window">The game's window.</param>
    /// <param name="editor">The editor, if it was created; otherwise, <c>null</c>.</param>
    /// <param name="options">The options. If <c>null</c>, the defaults.</param>
    /// <returns><c>true</c> if the editor was created; otherwise, <c>false</c>, such as without ImGui's native library.</returns>
    public static bool TryCreate(
        GpuDevice device,
        Window window,
        [NotNullWhen(true)] out GameEditor? editor,
        GameEditorOptions? options = null)
    {
        options ??= new GameEditorOptions();
        if (!ImGuiOverlay.TryCreate(device, window, out var overlay, options.SettingsPath))
        {
            editor = null;
            return false;
        }

        var assets = Application.Current.Assets;
        var projectFolder = assets.IsHotReloadEnabled ? GetProjectFolder(assets.Directory) : null;
        editor = new GameEditor(
            overlay,
            new AssetsPanel(projectFolder, options.AssetyardCommand),
            new ModelsPanel(device, assets, options.IsModelViewerCollapsed));
        return true;
    }

    /// <summary>
    ///     Gives an event to the editor. Call it for every event, from <see cref="Application.OnEvent" />.
    /// </summary>
    /// <param name="e">The event.</param>
    public void HandleEvent(in Interop.SDL_Event e)
    {
        Overlay.HandleEvent(e);
    }

    /// <summary>
    ///     Begins a frame, and shows the editor's windows if <see cref="IsShown" />. The game can show its own after this, until
    ///     <see cref="Draw" />.
    /// </summary>
    /// <param name="deltaTime">The time since the previous frame.</param>
    public void BeginFrame(TimeSpan deltaTime)
    {
        Overlay.BeginFrame(deltaTime);
        _assetsPanel.Update();
        if (IsShown)
        {
            bottlenoselabs.ImGui.Gui.DockSpaceOverMainWindow();
            _assetsPanel.Show();
            _modelsPanel.Show(Overlay, deltaTime);
        }
    }

    /// <summary>
    ///     Ends the frame, and draws it over what's already in a texture. Call it outside of a render pass.
    /// </summary>
    /// <param name="commandBuffer">The command buffer. It has to be submitted.</param>
    /// <param name="target">The texture to draw into, usually the game window's, or <c>null</c> if it has none in this frame.</param>
    public void Draw(GpuCommandBuffer commandBuffer, GpuTexture? target)
    {
        _modelsPanel.Draw(commandBuffer);
        Overlay.Draw(commandBuffer, target);
    }

    // <project>/Assets/Cooked, when there's an <project>/Assets/Raw to cook
    internal static string? GetProjectFolder(string cookedFolder)
    {
        var cooked = new DirectoryInfo(Path.TrimEndingDirectorySeparator(cookedFolder));
        var isProject = cooked is { Name: "Cooked", Parent: { Name: "Assets", Parent: not null } } &&
                        Directory.Exists(Path.Combine(cooked.Parent.FullName, "Raw"));
        return isProject ? cooked.Parent!.Parent!.FullName : null;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        _modelsPanel.Dispose();
        _assetsPanel.Dispose();
        Overlay.Dispose();
    }
}
