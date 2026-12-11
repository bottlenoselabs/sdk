// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Text;

namespace bottlenoselabs.DnaEngine.Text;

internal sealed class CookedCharacters
{
    private readonly FontFile.CharacterRange[] _ranges;

    public CookedCharacters(FontFile.CharacterRange[] ranges)
    {
        _ranges = ranges;
    }

    public bool Contains(Rune character)
    {
        if (character.Value is '\n' or '\r')
        {
            return true;
        }

        var low = 0;
        var high = _ranges.Length - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            var range = _ranges[middle];
            if (character.Value < range.First)
            {
                high = middle - 1;
            }
            else if (character.Value > range.Last)
            {
                low = middle + 1;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    public bool ContainsAll(ReadOnlySpan<char> text)
    {
        foreach (var character in text.EnumerateRunes())
        {
            if (!Contains(character))
            {
                return false;
            }
        }

        return true;
    }
}
