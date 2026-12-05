// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace Outpost;

/// <summary>
///     What the game is about: the player's health, ammo, items and skills, and the reactor, which gets hotter until it's vented.
/// </summary>
internal sealed class Station
{
    public const float MaximumTemperature = 1200;
    public const int MaximumHealth = 100;

    // Above it, the reactor hurts the player every few seconds, but never kills them: it's a demo
    public const float RadiationTemperature = 1100;
    public const int LowHealth = 40;
    private const int RadiationDamage = 6;
    private const int LeastHealth = 10;
    private static readonly TimeSpan RadiationInterval = TimeSpan.FromSeconds(2);

    // Kelvins per second
    private const float Heating = 4;
    private const float VentCooling = 180;
    private const float LowestTemperature = 420;
    private const int MedkitHealing = 25;

    private TimeSpan _radiationCountdown = RadiationInterval;

    public int Health { get; private set; } = 64;

    public int Ammo { get; } = 30;

    public int ReserveAmmo { get; } = 120;

    public float Temperature { get; private set; } = 1040;

    public int VentCount { get; private set; }

    /// <summary>
    ///     Gets how long the game has run, not counting while it's paused.
    /// </summary>
    public TimeSpan Time { get; private set; }

    /// <summary>
    ///     Gets how long ago the player's health went up or down. It starts at 0, so the HUD shows it at first.
    /// </summary>
    public TimeSpan SinceHealthChanged { get; private set; }

    /// <summary>
    ///     Gets how long ago the player was hurt.
    /// </summary>
    public TimeSpan SinceHurt { get; private set; } = TimeSpan.FromHours(1);

    public bool IsHealthLow => Health < LowHealth;

    public string Objective => Temperature > 1000 ? "VENT THE REACTOR AT THE TERMINAL" : "OPEN THE REACTOR'S DOOR";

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

    public void Update(TimeSpan deltaTime)
    {
        Time += deltaTime;
        SinceHealthChanged += deltaTime;
        SinceHurt += deltaTime;
        var heating = Heating * (float)deltaTime.TotalSeconds;
        Temperature = Math.Min(Temperature + heating, MaximumTemperature);

        if (Temperature < RadiationTemperature)
        {
            _radiationCountdown = RadiationInterval;
            return;
        }

        _radiationCountdown -= deltaTime;
        if (_radiationCountdown <= TimeSpan.Zero)
        {
            _radiationCountdown += RadiationInterval;
            Hurt(RadiationDamage);
        }
    }

    public void Hurt(int damage)
    {
        var health = Math.Max(Health - damage, LeastHealth);
        if (health == Health)
        {
            return;
        }

        Health = health;
        SinceHealthChanged = TimeSpan.Zero;
        SinceHurt = TimeSpan.Zero;
    }

    public void Vent()
    {
        Temperature = Math.Max(Temperature - VentCooling, LowestTemperature);
        VentCount++;
    }

    public void Use(int itemIndex)
    {
        var item = Items[itemIndex];
        if (item?.Name != "MEDKIT" || Health == MaximumHealth)
        {
            return;
        }

        Health = Math.Min(Health + MedkitHealing, MaximumHealth);
        SinceHealthChanged = TimeSpan.Zero;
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

/// <summary>
///     Something in the inventory.
/// </summary>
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

/// <summary>
///     A skill of the tree, which needs another one learned first.
/// </summary>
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

    // The index of the skill it needs, or -1
    public int Requires { get; } = requires;

    public int Level { get; set; } = level;

    public int MaximumLevel { get; } = maximumLevel;
}
