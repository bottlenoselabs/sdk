// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;

namespace bottlenoselabs.DnaEngine;

[PublicAPI]
public static class ComponentInspections
{
    public const string IsEnabledSwitch = "bottlenoselabs.DnaEngine.IsEnabledComponentInspections";

    private static readonly bool IsEnabledValue = !AppContext.TryGetSwitch(IsEnabledSwitch, out var isEnabled) || isEnabled;
    private static readonly Lock InspectionsLock = new();
    private static readonly Dictionary<Type, ComponentInspection> InspectionsByType = [];

    [FeatureSwitchDefinition(IsEnabledSwitch)]
    public static bool IsEnabled => IsEnabledValue;

    public static void Add(ComponentInspection inspection)
    {
        lock (InspectionsLock)
        {
            _ = InspectionsByType.TryAdd(inspection.ComponentType, inspection);
        }
    }

    internal static ComponentInspection? Find(Type type)
    {
        lock (InspectionsLock)
        {
            return InspectionsByType.GetValueOrDefault(type);
        }
    }
}
