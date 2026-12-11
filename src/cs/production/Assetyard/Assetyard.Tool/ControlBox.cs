// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using bottlenoselabs.DnaEngine.Text;

namespace bottlenoselabs.Assetyard;

internal struct ControlBox
{
    private const int SubpixelBits = 6;
    private const int SubpixelMask = (1 << SubpixelBits) - 1;

    private bool _hasPoints;

    public readonly bool IsEmpty => !_hasPoints;

    public long Left { get; private set; }

    public long Bottom { get; private set; }

    public long Right { get; private set; }

    public long Top { get; private set; }

    public void Include(long x, long y)
    {
        if (!_hasPoints)
        {
            (Left, Right, Bottom, Top) = (x, x, y, y);
            _hasPoints = true;
            return;
        }

        Left = Math.Min(Left, x);
        Right = Math.Max(Right, x);
        Bottom = Math.Min(Bottom, y);
        Top = Math.Max(Top, y);
    }

    public readonly FontFile.BitmapOffset ToBitmapOffset()
    {
        var pixelLeft = Left >> SubpixelBits;
        var pixelTop = (Top + SubpixelMask) >> SubpixelBits;
        return new FontFile.BitmapOffset((int)pixelLeft, (int)pixelTop);
    }
}
