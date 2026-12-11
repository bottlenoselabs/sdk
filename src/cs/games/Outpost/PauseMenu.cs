// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal sealed class PauseMenu
{
    public const int Panel = 40;
    public const int ShadePanel = 41;
    private const int ResumeButton = 1;
    private const int ScreenEffectsButton = 2;
    private const int ClassicHudButton = 3;
    private const int QuitButton = 4;
    private const int LanguageButton = 5;

    private static readonly Vector2 Size = new(460, 464);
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

    public bool Describe(
        GameUI ui,
        Settings settings,
        Translations translations,
        Vector2 screenSize,
        ref string? focused)
    {
        if (!IsOpen)
        {
            return false;
        }

        ui.Style = Styles.Hud;
        ui.BeginPanel(ShadePanel, UIPlacement.OnScreen(Vector2.Zero, screenSize), screenSize, Shade);
        ui.EndPanel();

        var scale = screenSize.Y / Hud.DesignHeight;
        var position = ((screenSize / scale) - Size) / 2;
        ui.BeginPanel(Panel, Hud.Place(position, screenSize, scale), Size);
        ui.Text(Texts.Pause.Paused, 34);
        ui.Space(new Vector2(0, 4));
        if (Button(ui, ResumeButton, "RESUME", Texts.Pause.Resume, ref focused))
        {
            Close();
        }

        if (Button(ui, ScreenEffectsButton, "SCREEN EFFECTS", Texts.Pause.ScreenEffects(OnOrOff(settings.AreScreenEffectsOn)), ref focused))
        {
            settings.AreScreenEffectsOn = !settings.AreScreenEffectsOn;
        }

        if (Button(ui, ClassicHudButton, "CLASSIC HUD", Texts.Pause.ClassicHud(OnOrOff(settings.IsClassicHud)), ref focused))
        {
            settings.IsClassicHud = !settings.IsClassicHud;
        }

        if (Button(ui, LanguageButton, "LANGUAGE", Texts.Pause.Language, ref focused))
        {
            _ = translations.SetLanguage(NextLanguage(translations));
        }

        var isQuitPressed = Button(ui, QuitButton, "QUIT", Texts.Pause.Quit, ref focused);
        ui.Space(new Vector2(0, 4));
        ui.Text(Texts.Pause.MovingKeys, 15, Colors.WithAlpha(Rgba32F.White, 0.7f));
        ui.Text(Texts.Pause.OtherKeys, 15, Colors.WithAlpha(Rgba32F.White, 0.7f));
        ui.EndPanel();
        return isQuitPressed;
    }

    private static string OnOrOff(bool isOn)
    {
        return isOn ? "on" : "off";
    }

    private static string NextLanguage(Translations translations)
    {
        var languages = translations.Languages;
        for (var i = 0; i < languages.Count; i++)
        {
            if (languages[i] == translations.Language)
            {
                return languages[(i + 1) % languages.Count];
            }
        }

        return translations.FirstLanguage;
    }

    private static bool Button(
        GameUI ui,
        int id,
        string name,
        ReadOnlySpan<char> label,
        ref string? focused)
    {
        ui.BeginButton(id, ButtonSize);
        ui.Text(label);
        var isPressed = ui.EndButton(out var isFocused);
        focused = isFocused ? name : focused;
        return isPressed;
    }
}
