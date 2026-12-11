// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

internal sealed class Character
{
    private const int MedkitHealing = 25;
    private const string Medkit = "MEDKIT";

    public int SkillPoints { get; private set; } = 2;

    public Item?[] Items { get; } =
    [
        new(
            Medkit,
            new Description(static () => Texts.Items.Medkit.Name, static () => Texts.Items.Medkit.FirstLine, static () => Texts.Items.Medkit.SecondLine),
            static () => Texts.Categories.Consumable,
            Icon.Cross,
            Colors.Red,
            3),
        new(
            "PULSE ROUNDS",
            new Description(static () => Texts.Items.PulseRounds.Name, static () => Texts.Items.PulseRounds.FirstLine, static () => Texts.Items.PulseRounds.SecondLine),
            static () => Texts.Categories.Ammunition,
            Icon.Bullet,
            Colors.Amber,
            120),
        new(
            "POWER CELL",
            new Description(static () => Texts.Items.PowerCell.Name, static () => Texts.Items.PowerCell.FirstLine, static () => Texts.Items.PowerCell.SecondLine),
            static () => Texts.Categories.Component,
            Icon.Battery,
            Colors.Green,
            2),
        new(
            "KEYCARD",
            new Description(static () => Texts.Items.Keycard.Name, static () => Texts.Items.Keycard.FirstLine, static () => Texts.Items.Keycard.SecondLine),
            static () => Texts.Categories.KeyItem,
            Icon.Card,
            Colors.Blue,
            1),
        null,
        new(
            "STASIS PACK",
            new Description(static () => Texts.Items.StasisPack.Name, static () => Texts.Items.StasisPack.FirstLine, static () => Texts.Items.StasisPack.SecondLine),
            static () => Texts.Categories.Consumable,
            Icon.Bolt,
            Colors.Cyan,
            1),
        new(
            "SCHEMATIC",
            new Description(static () => Texts.Items.Schematic.Name, static () => Texts.Items.Schematic.FirstLine, static () => Texts.Items.Schematic.SecondLine),
            static () => Texts.Categories.Upgrade,
            Icon.Chip,
            Colors.Violet,
            1),
        null,
        null,
        null,
        null,
        null
    ];

    public Skill[] Skills { get; } =
    [
        new(
            "VITALITY",
            new Description(static () => Texts.Skills.Vitality.Name, static () => Texts.Skills.Vitality.FirstLine, static () => Texts.Skills.Vitality.SecondLine),
            Icon.Heart,
            -1,
            1,
            3),
        new(
            "ARMOR",
            new Description(static () => Texts.Skills.Armor.Name, static () => Texts.Skills.Armor.FirstLine, static () => Texts.Skills.Armor.SecondLine),
            Icon.Shield,
            0,
            1,
            3),
        new(
            "FOCUS",
            new Description(static () => Texts.Skills.Focus.Name, static () => Texts.Skills.Focus.FirstLine, static () => Texts.Skills.Focus.SecondLine),
            Icon.Crosshair,
            0,
            0,
            3),
        new(
            "STASIS",
            new Description(static () => Texts.Skills.Stasis.Name, static () => Texts.Skills.Stasis.FirstLine, static () => Texts.Skills.Stasis.SecondLine),
            Icon.Bolt,
            0,
            0,
            2),
        new(
            "PLATING",
            new Description(static () => Texts.Skills.Plating.Name, static () => Texts.Skills.Plating.FirstLine, static () => Texts.Skills.Plating.SecondLine),
            Icon.Shield,
            1,
            0,
            2),
        new(
            "MARKSMAN",
            new Description(static () => Texts.Skills.Marksman.Name, static () => Texts.Skills.Marksman.FirstLine, static () => Texts.Skills.Marksman.SecondLine),
            Icon.Crosshair,
            2,
            0,
            2),
        new(
            "OVERCHARGE",
            new Description(static () => Texts.Skills.Overcharge.Name, static () => Texts.Skills.Overcharge.FirstLine, static () => Texts.Skills.Overcharge.SecondLine),
            Icon.Bolt,
            3,
            0,
            1)
    ];

    public void Use(int itemIndex, ref Health health)
    {
        var item = Items[itemIndex];
        if (item?.Name != Medkit || health.Value == Health.Maximum)
        {
            return;
        }

        health.Heal(MedkitHealing);
        item.Count--;
        if (item.Count == 0)
        {
            Items[itemIndex] = null;
        }
    }

    public bool CanLearn(int skillIndex)
    {
        var skill = Skills[skillIndex];
        var isUnlocked = skill.Requires < 0 || Skills[skill.Requires].Level > 0;
        return SkillPoints > 0 && isUnlocked && skill.Level < skill.MaximumLevel;
    }

    public void Learn(int skillIndex)
    {
        if (!CanLearn(skillIndex))
        {
            return;
        }

        Skills[skillIndex].Level++;
        SkillPoints--;
    }
}

internal sealed record Description(
    Func<ReadOnlySpan<char>> Name,
    Func<ReadOnlySpan<char>> FirstLine,
    Func<ReadOnlySpan<char>> SecondLine);

internal sealed class Item(
    string name,
    Description description,
    Func<ReadOnlySpan<char>> category,
    Icon icon,
    bottlenoselabs.DnaEngine.Rgba32F color,
    int count)
{
    public string Name { get; } = name;

    public Description Description { get; } = description;

    public Func<ReadOnlySpan<char>> Category { get; } = category;

    public Icon Icon { get; } = icon;

    public bottlenoselabs.DnaEngine.Rgba32F Color { get; } = color;

    public int Count { get; set; } = count;
}

internal sealed class Skill(
    string name,
    Description description,
    Icon icon,
    int requires,
    int level,
    int maximumLevel)
{
    public string Name { get; } = name;

    public Description Description { get; } = description;

    public Icon Icon { get; } = icon;

    public int Requires { get; } = requires;

    public int Level { get; set; } = level;

    public int MaximumLevel { get; } = maximumLevel;
}
