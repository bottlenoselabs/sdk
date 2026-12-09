// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.ImGui;
using bottlenoselabs.SDL;

namespace bottlenoselabs.DnaEngine.Editor;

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

    public ImGuiOverlay Overlay { get; }

    public bool IsShown { get; set; } = true;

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

    public void HandleEvent(in Interop.SDL_Event e)
    {
        Overlay.HandleEvent(e);
    }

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

    public void Draw(GpuCommandBuffer commandBuffer, GpuTexture? target)
    {
        _modelsPanel.Draw(commandBuffer);
        Overlay.Draw(commandBuffer, target);
    }

    internal static string? GetProjectFolder(string cookedFolder)
    {
        var cooked = new DirectoryInfo(Path.TrimEndingDirectorySeparator(cookedFolder));
        var isProject = cooked is { Name: "Cooked", Parent: { Name: "Assets", Parent: not null } } &&
                        Directory.Exists(Path.Combine(cooked.Parent.FullName, "Raw"));
        return isProject ? cooked.Parent!.Parent!.FullName : null;
    }

    protected override void Dispose(bool isDisposing)
    {
        _modelsPanel.Dispose();
        _assetsPanel.Dispose();
        Overlay.Dispose();
    }
}
