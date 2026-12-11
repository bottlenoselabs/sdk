// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace bottlenoselabs.DnaEngine;

internal sealed record LanguagesFile(string FirstLanguage, IReadOnlyList<string> Languages)
{
    public const string Path = TextsFile.Directory + "/languages" + TextsFile.Extension;

    public const int Version = 1;

    private const string Damaged = "The cooked list of languages is damaged.";

    private static ReadOnlySpan<byte> Magic => "LANG"u8;

    public static bool TryRead(
        ReadOnlyMemory<byte> data,
        [NotNullWhen(true)] out LanguagesFile? file,
        [NotNullWhen(false)] out string? error)
    {
        file = null;
        if (!data.Span.StartsWith(Magic))
        {
            error = "It isn't a cooked list of languages.";
            return false;
        }

        error = Damaged;
        var reader = new CookedFileReader(data, Magic.Length);
        if (!reader.TryReadInt32(out var version))
        {
            return false;
        }

        if (version != Version)
        {
            error = $"It's a cooked list of languages of version {version}, and this game reads version {Version}. Use Assetyard and the game engine in the same version, and cook the texts again.";
            return false;
        }

        if (!reader.TryReadString(out var firstLanguage) || !reader.TryReadCount(reader.Remaining, out var count))
        {
            return false;
        }

        var languages = new string[count];
        var hasFirstLanguage = false;
        for (var i = 0; i < languages.Length; i++)
        {
            if (!reader.TryReadString(out var language) || language.Length == 0)
            {
                return false;
            }

            hasFirstLanguage |= language == firstLanguage;
            languages[i] = language;
        }

        if (!hasFirstLanguage || reader.Remaining != 0)
        {
            return false;
        }

        file = new LanguagesFile(firstLanguage, languages);
        error = null;
        return true;
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(FirstLanguage);
        writer.Write(Languages.Count);
        foreach (var language in Languages)
        {
            writer.Write(language);
        }
    }
}
