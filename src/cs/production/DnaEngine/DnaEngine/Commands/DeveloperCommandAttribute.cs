// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Makes a method or a property a command for whoever makes the game: in the developer menu and its console, after <c>--command</c> on
///     the command line, and in tests. Builds without developer commands leave it out: see <see cref="Commands.IsEnabledDeveloperCommands" />.
///     For a command that players can use too, use <see cref="GameCommandAttribute" />.
/// </summary>
/// <remarks>
///     <para>
///         The class has to be <c>partial</c>: a source generator adds its commands to it, without reflection, so NativeAOT can publish it. An
///         <see cref="Application" />'s commands are added when it runs; add those of other objects with
///         <see cref="Commands.Add(ICommandProvider)" />.
///     </para>
///     <para>
///         A method's parameters are the command's arguments: strings, booleans, numbers, enums and any other type that can parse itself
///         (<see cref="ISpanParsable{TSelf}" />), and optional ones. What it returns is the command's output. A property is a variable: its
///         name shows its value, and its name and a value set it, if it has a setter. Commands are named after their members in lowercase,
///         with a dash between words: <c>HologramYaw</c> is <c>hologram-yaw</c>.
///     </para>
/// </remarks>
/// <param name="description">What the command does, for its help and the developer menu.</param>
/// <example>
///     <code>
///     [DeveloperCommand("Loads a model by its path in the cooked assets")]
///     private bool Load(string path) => TryLoadModel(path);
///
///     [DeveloperCommand("How fast the game runs: 1 is normal", Minimum = 0, Maximum = 4, Step = 0.25)]
///     private float Speed { get; set; } = 1;
///     </code>
/// </example>
[PublicAPI]
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
public sealed class DeveloperCommandAttribute(string description) : Attribute
{
    /// <summary>
    ///     Gets what the command does.
    /// </summary>
    public string Description { get; } = description;

    /// <summary>
    ///     Gets or sets the command's name, if not the member's in lowercase with a dash between words. It can't have spaces or quotes.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets or sets the page of the developer menu that the command is on, if not one named after its class. A <c>/</c> puts a page in
    ///     another, such as <c>Rendering/Shadows</c>.
    /// </summary>
    public string? Menu { get; set; }

    /// <summary>
    ///     Gets or sets the smallest number that the command's number arguments, or its property, can be. A number that's smaller is an error.
    /// </summary>
    public double Minimum { get; set; } = double.NaN;

    /// <summary>
    ///     Gets or sets the largest number that the command's number arguments, or its property, can be. A number that's larger is an error.
    /// </summary>
    public double Maximum { get; set; } = double.NaN;

    /// <summary>
    ///     Gets or sets how much the developer menu changes a number property at a time: 1 for whole numbers, and 0.1 for others, if not set.
    /// </summary>
    public double Step { get; set; } = double.NaN;
}
