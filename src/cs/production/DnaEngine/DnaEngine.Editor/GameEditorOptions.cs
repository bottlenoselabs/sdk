// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine.Editor;

[PublicAPI]
public sealed class GameEditorOptions
{
    public string? SettingsPath { get; set; }

    public bool IsModelViewerCollapsed { get; set; }

    public bool IsEntitiesCollapsed { get; set; }

    public bool IsFrameCaptureCollapsed { get; set; }

    public bool IsPerformanceCollapsed { get; set; }

    public IReadOnlyList<string>? AssetyardCommand { get; set; }
}
