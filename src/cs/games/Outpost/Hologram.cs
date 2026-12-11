// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

internal sealed class Hologram
{
    public const int Panel = 30;

    private const int InventoryTab = 1;
    private const int SkillsTab = 2;
    private const int FirstSlot = 100;
    private const int FirstSkill = 200;
    private const int UseButton = 3;
    private const int LearnButton = 4;
    private const float SlotSize = 104;
    private const float SkillSize = 76;

    private const float UnitsPerMeter = 600;
    private const float Distance = 1.5f;

    private const float FollowAngle = 0.6f;
    private const float FollowRate = 5;
    private const float FollowedAngle = 0.02f;
    private static readonly Vector2 Size = new(960, 600);

    private static readonly Vector2[] SkillPositions =
    [
        new(30, 182),
        new(180, 60),
        new(180, 182),
        new(180, 304),
        new(330, 60),
        new(330, 182),
        new(330, 304)
    ];

    private bool _isShowingSkills;
    private int _selectedItem;
    private int _selectedSkill;
    private bool _isPlaced;
    private bool _isFollowing;

    public bool IsOpen { get; private set; }

    public float Yaw { get; private set; }

    public void Toggle(GameUI ui)
    {
        IsOpen = !IsOpen;
        if (IsOpen)
        {
            _isPlaced = false;
            FocusFirst(ui);
        }
    }

    public void ShowNextTab(GameUI ui)
    {
        _isShowingSkills = !_isShowingSkills;
        FocusFirst(ui);
    }

    public void Close()
    {
        IsOpen = false;
    }

    public void Describe(
        GameUI ui,
        Character character,
        ref Health health,
        Icons icons,
        Vector3 eyePosition,
        float yaw,
        Matrix4x4 viewProjection,
        bool isMouseLooking,
        TimeSpan deltaTime,
        ref string? focused)
    {
        if (!IsOpen)
        {
            return;
        }

        Follow(yaw, deltaTime);
        var direction = new Vector3(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));
        var center = eyePosition + (direction * Distance) - new Vector3(0, 0.12f, 0);
        var facingPlayer = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw);

        var placement = UIPlacement.InWorld(center, facingPlayer, UnitsPerMeter, Size, viewProjection, isDepthTested: false) with
        {
            IsMouseTransparent = isMouseLooking
        };
        ui.Style = Styles.Hologram;
        ui.BeginPanel(Panel, placement, Size);
        DescribeTabs(ui, character, ref focused);
        ui.Box(new Vector2(Size.X - 48, 2), Styles.Separator);
        if (_isShowingSkills)
        {
            DescribeSkills(ui, character, icons, ref focused);
        }
        else
        {
            DescribeItems(ui, character, ref health, icons, ref focused);
        }

        ui.Text(Texts.Hologram.Keys, 15, Colors.Dim);
        ui.EndPanel();
    }

    private void FocusFirst(GameUI ui)
    {
        ui.Focus(Panel, _isShowingSkills ? FirstSkill : FirstSlot);
    }

    private void Follow(float yaw, TimeSpan deltaTime)
    {
        if (!_isPlaced)
        {
            Yaw = yaw;
            _isPlaced = true;
            _isFollowing = false;
        }

        var turned = MathF.IEEERemainder(yaw - Yaw, MathF.Tau);
        _isFollowing |= MathF.Abs(turned) > FollowAngle;
        if (!_isFollowing)
        {
            return;
        }

        var followed = 1 - MathF.Exp(-FollowRate * (float)deltaTime.TotalSeconds);
        Yaw += turned * followed;
        _isFollowing = MathF.Abs(turned) > FollowedAngle;
    }

    private void DescribeTabs(
        GameUI ui,
        Character character,
        ref string? focused)
    {
        ui.BeginRow(12, UIAlignment.Center);
        ui.BeginButton(InventoryTab, new Vector2(220, 52), !_isShowingSkills);
        ui.Text(Texts.Hologram.Inventory);
        if (ui.EndButton(out var isFocused))
        {
            _isShowingSkills = false;
        }

        focused = isFocused ? "INVENTORY" : focused;
        ui.BeginButton(SkillsTab, new Vector2(220, 52), _isShowingSkills);
        ui.Text(Texts.Hologram.Skills);
        if (ui.EndButton(out isFocused))
        {
            _isShowingSkills = true;
        }

        focused = isFocused ? "SKILLS" : focused;
        ui.Space(new Vector2(250, 0));
        ui.Text(Texts.Hologram.SkillPoints, 18, Colors.Dim);
        ui.Text($"{character.SkillPoints}", 34);
        ui.EndRow();
    }

    private void DescribeItems(
        GameUI ui,
        Character character,
        ref Health health,
        Icons icons,
        ref string? focused)
    {
        ui.BeginRow(30);
        ui.BeginGrid(4, new Vector2(SlotSize), 12);
        for (var i = 0; i < character.Items.Length; i++)
        {
            var item = character.Items[i];
            ui.BeginButton(FirstSlot + i, new Vector2(SlotSize), i == _selectedItem);
            if (item != null)
            {
                ui.Image(icons[item.Icon], new Vector2(48), item.Color);
                ui.Text($"{item.Count}", 16);
            }

            if (ui.EndButton(out var isFocused))
            {
                character.Use(i, ref health);
            }

            if (isFocused)
            {
                _selectedItem = i;
                focused = item?.Name ?? "EMPTY";
            }
        }

        ui.EndGrid();

        ui.BeginBox(new Vector2(400, 420), padding: 28, alignment: UIAlignment.Start);
        var selected = character.Items[_selectedItem];
        if (selected == null)
        {
            ui.Text(Texts.Hologram.EmptySlot, 28, Colors.Dim);
        }
        else
        {
            ui.Image(icons[selected.Icon], new Vector2(88), selected.Color);
            ui.Text(selected.Description.Name(), 30);
            ui.Text(selected.Category(), 16, Colors.Dim);
            ui.Space(new Vector2(0, 10));
            ui.Text(selected.Description.FirstLine(), 18);
            ui.Text(selected.Description.SecondLine(), 18);
            ui.Space(new Vector2(0, 10));
            ui.Text(Texts.Hologram.Quantity(selected.Count), 18, Colors.Dim);
            ui.Space(new Vector2(0, 10));
            ui.BeginButton(UseButton, new Vector2(200, 52));
            ui.Text(Texts.Hologram.Use);
            if (ui.EndButton(out var isFocused))
            {
                character.Use(_selectedItem, ref health);
            }

            focused = isFocused ? "USE" : focused;
        }

        ui.EndBox();
        ui.EndRow();
    }

    private void DescribeSkills(
        GameUI ui,
        Character character,
        Icons icons,
        ref string? focused)
    {
        ui.BeginRow(30);

        ui.Style = Styles.SkillTree;
        ui.BeginBox(new Vector2(460, 420), padding: 0, alignment: UIAlignment.Start);
        var halfSkill = new Vector2(SkillSize / 2);
        for (var i = 0; i < character.Skills.Length; i++)
        {
            var skill = character.Skills[i];
            if (skill.Requires >= 0)
            {
                var isLearned = skill.Level > 0;
                var lineColor = isLearned ? Colors.Cyan : Colors.Dim;
                ui.Line(SkillPositions[skill.Requires] + halfSkill, SkillPositions[i] + halfSkill, 3, lineColor, isLearned ? 6 : 0);
            }
        }

        for (var i = 0; i < character.Skills.Length; i++)
        {
            var skill = character.Skills[i];
            var isLocked = skill.Requires >= 0 && character.Skills[skill.Requires].Level == 0;
            ui.PlaceNextAt(SkillPositions[i]);
            ui.BeginButton(FirstSkill + i, new Vector2(SkillSize), i == _selectedSkill);
            ui.Image(icons[isLocked ? Icon.Lock : skill.Icon], new Vector2(38), skill.Level > 0 ? Colors.Cyan : Colors.Dim);
            if (ui.EndButton(out var isFocused))
            {
                character.Learn(i);
            }

            if (isFocused)
            {
                _selectedSkill = i;
                focused = skill.Name;
            }
        }

        ui.EndBox();
        ui.Style = Styles.Hologram;

        var selected = character.Skills[_selectedSkill];
        ui.BeginBox(new Vector2(400, 420), padding: 28, alignment: UIAlignment.Start);
        ui.Text(selected.Description.Name(), 30);
        ui.Text(Texts.Hologram.PassiveSkill, 16, Colors.Dim);
        ui.Space(new Vector2(0, 10));
        ui.Text(Texts.Hologram.Level(selected.Level, selected.MaximumLevel), 18);
        ui.ProgressBar(selected.Level / (float)selected.MaximumLevel, new Vector2(344, 10));
        ui.Space(new Vector2(0, 10));
        ui.Text(selected.Description.FirstLine(), 18);
        ui.Text(selected.Description.SecondLine(), 18);
        ui.Space(new Vector2(0, 10));
        if (character.CanLearn(_selectedSkill))
        {
            ui.BeginButton(LearnButton, new Vector2(240, 52));
            ui.Text(Texts.Hologram.SpendPoint);
            if (ui.EndButton(out var isFocused))
            {
                character.Learn(_selectedSkill);
            }

            focused = isFocused ? "SPEND POINT" : focused;
        }

        ui.EndBox();
        ui.EndRow();
    }
}
