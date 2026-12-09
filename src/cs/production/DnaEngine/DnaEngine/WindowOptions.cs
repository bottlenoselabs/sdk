// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

namespace bottlenoselabs.DnaEngine;

#pragma warning disable CA1815

[PublicAPI]
public sealed class WindowOptions : BaseOptions
{
    internal CString TitleCString;

    private string _title = string.Empty;

    public string Title
    {
        get => _title;
        set
        {
            TitleCString = Allocator.AllocateCString(value);
            _title = value;
        }
    }

    public int Width { get; set; } = 800;

    public int Height { get; set; } = 600;

    public bool IsResizable { get; set; } = true;

    public bool IsStartingMaximized { get; set; }

    public bool IsStartingHidden { get; set; }

    public bool IsBorderless { get; set; }

    public bool IsAlwaysOnTop { get; set; }

    public bool IsUtility { get; set; }

    public bool IsEnabledCreateSurface { get; set; }

    public bool IsEnabledCreateRenderer { get; set; }

    public bool IsEnabledHighPixelDensity { get; set; }

    public WindowOptions(INativeAllocator? allocator = null)
        : base(allocator)
    {
    }

    protected override void OnReset()
    {
        Title = string.Empty;
        Width = 800;
        Height = 600;
        IsResizable = true;
        IsStartingMaximized = false;
        IsStartingHidden = false;
        IsBorderless = false;
        IsAlwaysOnTop = false;
        IsUtility = false;
        IsEnabledCreateSurface = false;
        IsEnabledHighPixelDensity = false;
    }
}
