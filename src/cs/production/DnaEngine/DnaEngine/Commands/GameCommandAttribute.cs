// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

/// <summary>
///     Makes a method or a property a command that's in every build of the game, also for players: after <c>--command</c> on the command
///     line, in tests, and in the developer menu where it's there. For a command only for whoever makes the game, such as a cheat, use
///     <see cref="DeveloperCommandAttribute" />, which builds for players leave out.
/// </summary>
/// <remarks>
///     <para>
///         It's declared as <see cref="DeveloperCommandAttribute" /> is: the class has to be <c>partial</c>, and a method's parameters are the
///         command's arguments.
///     </para>
/// </remarks>
/// <param name="description">What the command does, for its help and the developer menu.</param>
[PublicAPI]
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
public sealed class GameCommandAttribute(string description) : Attribute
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
