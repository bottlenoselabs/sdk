// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

internal sealed class Character
{
    private const int MedkitHealing = 25;

    public int SkillPoints { get; private set; } = 2;

    public Item?[] Items { get; } =
    [
        new("MEDKIT", "CONSUMABLE", "RESTORES 25 HEALTH.", "USE WHEN HURT.", Icon.Cross, Colors.Red, 3),
        new("PULSE ROUNDS", "AMMUNITION", "FOR THE PULSE RIFLE.", "STANDARD ISSUE.", Icon.Bullet, Colors.Amber, 120),
        new("POWER CELL", "COMPONENT", "STORES ENERGY FOR", "DOORS AND MACHINES.", Icon.Battery, Colors.Green, 2),
        new("KEYCARD", "KEY ITEM", "OPENS THE REACTOR'S", "DOOR. LEVEL 3.", Icon.Card, Colors.Blue, 1),
        null,
        new("STASIS PACK", "CONSUMABLE", "RECHARGES THE STASIS", "MODULE.", Icon.Bolt, Colors.Cyan, 1),
        new("SCHEMATIC", "UPGRADE", "A CIRCUIT FOR THE", "BENCH TO BUILD.", Icon.Chip, Colors.Violet, 1),
        null,
        null,
        null,
        null,
        null
    ];

    public Skill[] Skills { get; } =
    [
        new("VITALITY", "MORE HEALTH, AND", "FASTER HEALING.", Icon.Heart, -1, 1, 3),
        new("ARMOR", "TAKES LESS DAMAGE", "FROM ATTACKS.", Icon.Shield, 0, 1, 3),
        new("FOCUS", "STEADIER AIM WHILE", "STANDING STILL.", Icon.Crosshair, 0, 0, 3),
        new("STASIS", "SLOWS ENEMIES FOR", "LONGER.", Icon.Bolt, 0, 0, 2),
        new("PLATING", "ARMOR ALSO STOPS", "SOME FIRE.", Icon.Shield, 1, 0, 2),
        new("MARKSMAN", "MORE DAMAGE FROM", "FAR AWAY.", Icon.Crosshair, 2, 0, 2),
        new("OVERCHARGE", "STASIS ALSO STUNS.", string.Empty, Icon.Bolt, 3, 0, 1)
    ];

    public void Use(int itemIndex, ref Health health)
    {
        var item = Items[itemIndex];
        if (item?.Name != "MEDKIT" || health.Value == Health.Maximum)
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

internal sealed class Item(
    string name,
    string category,
    string firstLine,
    string secondLine,
    Icon icon,
    bottlenoselabs.DnaEngine.Rgba32F color,
    int count)
{
    public string Name { get; } = name;

    public string Category { get; } = category;

    public string FirstLine { get; } = firstLine;

    public string SecondLine { get; } = secondLine;

    public Icon Icon { get; } = icon;

    public bottlenoselabs.DnaEngine.Rgba32F Color { get; } = color;

    public int Count { get; set; } = count;
}

internal sealed class Skill(
    string name,
    string firstLine,
    string secondLine,
    Icon icon,
    int requires,
    int level,
    int maximumLevel)
{
    public string Name { get; } = name;

    public string FirstLine { get; } = firstLine;

    public string SecondLine { get; } = secondLine;

    public Icon Icon { get; } = icon;

    public int Requires { get; } = requires;

    public int Level { get; set; } = level;

    public int MaximumLevel { get; } = maximumLevel;
}
