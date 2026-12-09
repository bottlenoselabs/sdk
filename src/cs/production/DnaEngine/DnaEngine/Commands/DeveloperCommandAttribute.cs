// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
public sealed class DeveloperCommandAttribute(string description) : Attribute
{
    public string Description { get; } = description;

    public string? Name { get; set; }

    public string? Menu { get; set; }

    public double Minimum { get; set; } = double.NaN;

    public double Maximum { get; set; } = double.NaN;

    public double Step { get; set; } = double.NaN;
}
