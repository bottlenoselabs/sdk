// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using bottlenoselabs.DnaEngine.UI;

namespace Outpost;

/// <summary>
///     Diegetic: the inventory and the skills, a hologram that the player's suit shows in front of them, as in Dead Space. It's part
///     of the world, so the world goes on while it's open: the player walks and looks around, and moves between its buttons with the
///     arrow keys or a gamepad, as the mouse looks. It stays where it is, so the player can look past it, and follows when they turn
///     away. What's in front of it doesn't hide it.
/// </summary>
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

    // 1.6 by 1 meters, 1.5 meters in front of the player, a bit below their eyes
    private const float UnitsPerMeter = 600;
    private const float Distance = 1.5f;

    // Radians the player turns from the hologram before it follows, and how fast it does, each second
    private const float FollowAngle = 0.6f;
    private const float FollowRate = 5;
    private const float FollowedAngle = 0.02f;
    private static readonly Vector2 Size = new(960, 600);

    // Where each skill is in the tree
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

    /// <summary>
    ///     Gets which way the hologram is from the player, in radians to the right, as <see cref="Camera.Yaw" />.
    /// </summary>
    public float Yaw { get; private set; }

    public void Toggle(GameUI ui)
    {
        IsOpen = !IsOpen;
        if (IsOpen)
        {
            // In front of the player, wherever they look when it opens
            _isPlaced = false;
            FocusFirst(ui);
        }
    }

    /// <summary>
    ///     Shows the next tab, or the previous one, such as with E and Q.
    /// </summary>
    /// <param name="ui">The user interface, to move the focus to the tab's first button.</param>
    public void ShowNextTab(GameUI ui)
    {
        // Two tabs: the next one is the other one, either way
        _isShowingSkills = !_isShowingSkills;
        FocusFirst(ui);
    }

    public void Close()
    {
        IsOpen = false;
    }

    public void Describe(
        GameUI ui,
        Station station,
        Icons icons,
        Camera camera,
        Matrix4x4 viewProjection,
        bool isMouseLooking,
        TimeSpan deltaTime,
        ref string? focused)
    {
        if (!IsOpen)
        {
            return;
        }

        Follow(camera, deltaTime);
        var direction = new Vector3(MathF.Sin(Yaw), 0, -MathF.Cos(Yaw));
        var center = camera.Position + (direction * Distance) - new Vector3(0, 0.12f, 0);
        var facingPlayer = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw);

        // While the mouse looks around, it's for the camera: the middle of the screen would take the focus from the arrow keys
        var placement = UIPlacement.InWorld(center, facingPlayer, UnitsPerMeter, Size, viewProjection, isDepthTested: false) with
        {
            IsMouseTransparent = isMouseLooking
        };
        ui.Style = Styles.Hologram;
        ui.BeginPanel(Panel, placement, Size);
        DescribeTabs(ui, station, ref focused);
        ui.Box(new Vector2(Size.X - 48, 2), Styles.Separator);
        if (_isShowingSkills)
        {
            DescribeSkills(ui, station, icons, ref focused);
        }
        else
        {
            DescribeItems(ui, station, icons, ref focused);
        }

        ui.Text("Q E  TABS     ARROWS  SELECT     ENTER  USE     ALT  POINTER", 15, Colors.Dim);
        ui.EndPanel();
    }

    private void FocusFirst(GameUI ui)
    {
        // The keyboard and gamepads start on the first slot, or skill
        ui.Focus(Panel, _isShowingSkills ? FirstSkill : FirstSlot);
    }

    // Stays where it is in the world until the player turns too far from it, then turns with them until it's in front again
    private void Follow(Camera camera, TimeSpan deltaTime)
    {
        if (!_isPlaced)
        {
            Yaw = camera.Yaw;
            _isPlaced = true;
            _isFollowing = false;
        }

        // The shortest way, from -pi to pi
        var turned = MathF.IEEERemainder(camera.Yaw - Yaw, MathF.Tau);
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
        Station station,
        ref string? focused)
    {
        ui.BeginRow(12, UIAlignment.Center);
        ui.BeginButton(InventoryTab, new Vector2(220, 52), !_isShowingSkills);
        ui.Text("INVENTORY");
        if (ui.EndButton(out var isFocused))
        {
            _isShowingSkills = false;
        }

        focused = isFocused ? "INVENTORY" : focused;
        ui.BeginButton(SkillsTab, new Vector2(220, 52), _isShowingSkills);
        ui.Text("SKILLS");
        if (ui.EndButton(out isFocused))
        {
            _isShowingSkills = true;
        }

        focused = isFocused ? "SKILLS" : focused;
        ui.Space(new Vector2(250, 0));
        ui.Text("SKILL POINTS", 18, Colors.Dim);
        ui.Text($"{station.SkillPoints}", 34);
        ui.EndRow();
    }

    private void DescribeItems(
        GameUI ui,
        Station station,
        Icons icons,
        ref string? focused)
    {
        ui.BeginRow(30);
        ui.BeginGrid(4, new Vector2(SlotSize), 12);
        for (var i = 0; i < station.Items.Length; i++)
        {
            var item = station.Items[i];
            ui.BeginButton(FirstSlot + i, new Vector2(SlotSize), i == _selectedItem);
            if (item != null)
            {
                ui.Image(icons[item.Icon], new Vector2(48), item.Color);
                ui.Text($"{item.Count}", 16);
            }

            if (ui.EndButton(out var isFocused))
            {
                station.Use(i);
            }

            if (isFocused)
            {
                _selectedItem = i;
                focused = item?.Name ?? "EMPTY";
            }
        }

        ui.EndGrid();

        // What the selected item is
        ui.BeginBox(new Vector2(400, 420), padding: 28, alignment: UIAlignment.Start);
        var selected = station.Items[_selectedItem];
        if (selected == null)
        {
            ui.Text("EMPTY SLOT", 28, Colors.Dim);
        }
        else
        {
            ui.Image(icons[selected.Icon], new Vector2(88), selected.Color);
            ui.Text(selected.Name, 30);
            ui.Text(selected.Category, 16, Colors.Dim);
            ui.Space(new Vector2(0, 10));
            ui.Text(selected.FirstLine, 18);
            ui.Text(selected.SecondLine, 18);
            ui.Space(new Vector2(0, 10));
            ui.Text($"QUANTITY {selected.Count}", 18, Colors.Dim);
            ui.Space(new Vector2(0, 10));
            ui.BeginButton(UseButton, new Vector2(200, 52));
            ui.Text("USE");
            if (ui.EndButton(out var isFocused))
            {
                station.Use(_selectedItem);
            }

            focused = isFocused ? "USE" : focused;
        }

        ui.EndBox();
        ui.EndRow();
    }

    private void DescribeSkills(
        GameUI ui,
        Station station,
        Icons icons,
        ref string? focused)
    {
        ui.BeginRow(30);

        // The tree: lines between the skills, under them, then the skills where they are
        ui.Style = Styles.SkillTree;
        ui.BeginBox(new Vector2(460, 420), padding: 0, alignment: UIAlignment.Start);
        var halfSkill = new Vector2(SkillSize / 2);
        for (var i = 0; i < station.Skills.Length; i++)
        {
            var skill = station.Skills[i];
            if (skill.Requires >= 0)
            {
                var isLearned = skill.Level > 0;
                var lineColor = isLearned ? Colors.Cyan : Colors.Dim;
                ui.Line(SkillPositions[skill.Requires] + halfSkill, SkillPositions[i] + halfSkill, 3, lineColor, isLearned ? 6 : 0);
            }
        }

        for (var i = 0; i < station.Skills.Length; i++)
        {
            var skill = station.Skills[i];
            var isLocked = skill.Requires >= 0 && station.Skills[skill.Requires].Level == 0;
            ui.PlaceNextAt(SkillPositions[i]);
            ui.BeginButton(FirstSkill + i, new Vector2(SkillSize), i == _selectedSkill);
            ui.Image(icons[isLocked ? Icon.Lock : skill.Icon], new Vector2(38), skill.Level > 0 ? Colors.Cyan : Colors.Dim);
            if (ui.EndButton(out var isFocused))
            {
                station.Learn(i);
            }

            if (isFocused)
            {
                _selectedSkill = i;
                focused = skill.Name;
            }
        }

        ui.EndBox();
        ui.Style = Styles.Hologram;

        // What the selected skill does
        var selected = station.Skills[_selectedSkill];
        ui.BeginBox(new Vector2(400, 420), padding: 28, alignment: UIAlignment.Start);
        ui.Text(selected.Name, 30);
        ui.Text("PASSIVE SKILL", 16, Colors.Dim);
        ui.Space(new Vector2(0, 10));
        ui.Text($"LEVEL {selected.Level} / {selected.MaximumLevel}", 18);
        ui.ProgressBar(selected.Level / (float)selected.MaximumLevel, new Vector2(344, 10));
        ui.Space(new Vector2(0, 10));
        ui.Text(selected.FirstLine, 18);
        ui.Text(selected.SecondLine, 18);
        ui.Space(new Vector2(0, 10));
        if (station.CanLearn(_selectedSkill))
        {
            ui.BeginButton(LearnButton, new Vector2(240, 52));
            ui.Text("SPEND POINT");
            if (ui.EndButton(out var isFocused))
            {
                station.Learn(_selectedSkill);
            }

            focused = isFocused ? "SPEND POINT" : focused;
        }

        ui.EndBox();
        ui.EndRow();
    }
}
