// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     Non-diegetic: the pause menu, outside the game. Unlike the hologram, which is part of the world and lets it go on, it stops the
///     game. It has the settings for accessibility, and what the keys do.
/// </summary>
internal sealed class PauseMenu
{
    public const int Panel = 40;
    public const int ShadePanel = 41;
    private const int ResumeButton = 1;
    private const int ScreenEffectsButton = 2;
    private const int ClassicHudButton = 3;
    private const int QuitButton = 4;

    private static readonly Vector2 Size = new(460, 400);
    private static readonly Vector2 ButtonSize = new(412, 52);
    private static readonly UIBoxStyle Shade = new(new Rgba32F(0, 0, 0, 0.6f));

    public bool IsOpen { get; private set; }

    public void Open(GameUI ui)
    {
        IsOpen = true;
        ui.Focus(Panel, ResumeButton);
    }

    public void Close()
    {
        IsOpen = false;
    }

    /// <summary>
    ///     Describes the menu, if it's open.
    /// </summary>
    /// <returns>Whether Quit was pressed.</returns>
    public bool Describe(
        GameUI ui,
        Settings settings,
        Vector2 screenSize,
        ref string? focused)
    {
        if (!IsOpen)
        {
            return false;
        }

        // The game, darker behind the menu
        ui.Style = Styles.Hud;
        ui.BeginPanel(ShadePanel, UIPlacement.OnScreen(Vector2.Zero, screenSize), screenSize, Shade);
        ui.EndPanel();

        var scale = screenSize.Y / Hud.DesignHeight;
        var position = ((screenSize / scale) - Size) / 2;
        ui.BeginPanel(Panel, Hud.Place(position, screenSize, scale), Size);
        ui.Text("PAUSED", 34);
        ui.Space(new Vector2(0, 4));
        var isQuitPressed = false;
        if (Button(ui, ResumeButton, "RESUME", ref focused))
        {
            Close();
        }

        if (Button(ui, ScreenEffectsButton, settings.AreScreenEffectsOn ? "SCREEN EFFECTS: ON" : "SCREEN EFFECTS: OFF", ref focused))
        {
            settings.AreScreenEffectsOn = !settings.AreScreenEffectsOn;
        }

        if (Button(ui, ClassicHudButton, settings.IsClassicHud ? "CLASSIC HUD: ON" : "CLASSIC HUD: OFF", ref focused))
        {
            settings.IsClassicHud = !settings.IsClassicHud;
        }

        isQuitPressed = Button(ui, QuitButton, "QUIT", ref focused);
        ui.Space(new Vector2(0, 4));
        ui.Text("WASD  WALK     Q E  TURN     MOUSE  LOOK", 15, Colors.WithAlpha(Rgba32F.White, 0.7f));
        ui.Text("ALT  POINTER     TAB  INVENTORY     ESC  BACK", 15, Colors.WithAlpha(Rgba32F.White, 0.7f));
        ui.EndPanel();
        return isQuitPressed;
    }

    // With an ID of its own, so the focus stays on it when its text changes
    private static bool Button(
        GameUI ui,
        int id,
        string label,
        ref string? focused)
    {
        ui.BeginButton(id, ButtonSize);
        ui.Text(label);
        var isPressed = ui.EndButton(out var isFocused);
        focused = isFocused ? label : focused;
        return isPressed;
    }
}
