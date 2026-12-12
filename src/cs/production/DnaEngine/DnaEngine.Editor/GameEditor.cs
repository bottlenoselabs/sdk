// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.Bindings.Runtime;
using bottlenoselabs.DnaEngine.ImGui;
using bottlenoselabs.SDL;

namespace bottlenoselabs.DnaEngine.Editor;

[PublicAPI]
public sealed class GameEditor : Disposable
{
    private readonly AssetsPanel? _assetsPanel;
    private readonly ModelsPanel? _modelsPanel;
    private readonly EntitiesPanel _entitiesPanel;
    private readonly FrameCapturePanel? _frameCapturePanel;
    private readonly PerformancePanel _performancePanel;

    private GameEditor(
        ImGuiOverlay overlay,
        AssetsPanel? assetsPanel,
        ModelsPanel? modelsPanel,
        EntitiesPanel entitiesPanel,
        FrameCapturePanel? frameCapturePanel,
        PerformancePanel performancePanel)
    {
        Overlay = overlay;
        _assetsPanel = assetsPanel;
        _modelsPanel = modelsPanel;
        _entitiesPanel = entitiesPanel;
        _frameCapturePanel = frameCapturePanel;
        _performancePanel = performancePanel;
    }

    public ImGuiOverlay Overlay { get; }

    public bool IsShown { get; set; } = true;

    public Entity SelectedEntity
    {
        get => _entitiesPanel.SelectedEntity;
        set => _entitiesPanel.SelectedEntity = value;
    }

    public static Result<GameEditor> Create(
        GpuDevice device,
        Window window,
        GameEditorOptions? options = null)
    {
        if (!ImGuiOverlay.IsEnabled)
        {
            return ImGuiOverlay.NotBuiltWithImGui;
        }

        options ??= new GameEditorOptions();
        var overlayResult = ImGuiOverlay.Create(device, window, options.SettingsPath);
        if (!overlayResult.TryGetValue(out var overlay))
        {
            return overlayResult.Error;
        }

        var application = Application.Current;
        return new GameEditor(
            overlay,
            CreateAssetsPanel(application.Assets, options),
            new ModelsPanel(device, application.Assets, options.IsModelViewerCollapsed),
            new EntitiesPanel(application.World, options.IsEntitiesCollapsed),
            device.CanCaptureFrames ? new FrameCapturePanel(device, options.IsFrameCaptureCollapsed) : null,
            new PerformancePanel(application.World, application.Memory, device, window, options.IsPerformanceCollapsed));
    }

    public static Result<GameEditor> Create(Window window, GameEditorOptions? options = null)
    {
        if (!ImGuiOverlay.IsEnabled)
        {
            return ImGuiOverlay.NotBuiltWithImGui;
        }

        options ??= new GameEditorOptions();
        var overlayResult = ImGuiOverlay.Create(window, options.SettingsPath);
        if (!overlayResult.TryGetValue(out var overlay))
        {
            return overlayResult.Error;
        }

        var application = Application.Current;
        return new GameEditor(
            overlay,
            CreateAssetsPanel(application.Assets, options),
            null,
            new EntitiesPanel(application.World, options.IsEntitiesCollapsed),
            null,
            new PerformancePanel(application.World, application.Memory, null, null, options.IsPerformanceCollapsed));
    }

    public bool HandleEvent(in Interop.SDL_Event e)
    {
        Overlay.HandleEvent(e);
        var type = (Interop.SDL_EventType)e.type;
        if (type == Interop.SDL_EventType.SDL_EVENT_KEY_DOWN && (KeyboardKey)(uint)e.key.key == KeyboardKey.F1)
        {
            if (!e.key.repeat)
            {
                IsShown = !IsShown;
            }

            return true;
        }

        return IsShown && type switch
        {
            Interop.SDL_EventType.SDL_EVENT_MOUSE_MOTION or
                Interop.SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN or
                Interop.SDL_EventType.SDL_EVENT_MOUSE_WHEEL => Overlay.IsMouseCaptured,
            Interop.SDL_EventType.SDL_EVENT_KEY_DOWN or
                Interop.SDL_EventType.SDL_EVENT_TEXT_INPUT => Overlay.IsKeyboardCaptured,
            _ => false
        };
    }

    public void BeginFrame(TimeSpan deltaTime)
    {
        Overlay.BeginFrame(deltaTime);
        _assetsPanel?.Update();
        if (IsShown)
        {
            bottlenoselabs.ImGui.Gui.DockSpaceOverMainWindow();
            _assetsPanel?.Show();
            _modelsPanel?.Show(Overlay, deltaTime);
            _entitiesPanel.Show();
            _frameCapturePanel?.Show();
            _performancePanel.Show(deltaTime);
        }
        else
        {
            _performancePanel.Pause();
        }
    }

    public void Draw(GpuCommandBuffer commandBuffer, GpuTexture? target)
    {
        _modelsPanel?.Draw(commandBuffer);
        Overlay.Draw(commandBuffer, target);
    }

    public void Draw(Renderer2D renderer)
    {
        Overlay.Draw(renderer);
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
        _modelsPanel?.Dispose();
        _assetsPanel?.Dispose();
        _performancePanel.Dispose();
        Overlay.Dispose();
    }

    private static AssetsPanel? CreateAssetsPanel(Assets assets, GameEditorOptions options)
    {
        if (!Directory.Exists(assets.Directory))
        {
            return null;
        }

        var projectFolder = assets.IsHotReloadEnabled ? GetProjectFolder(assets.Directory) : null;
        return new AssetsPanel(projectFolder, options.AssetyardCommand);
    }
}
