// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Text;
using bottlenoselabs.SDL.Runtime;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.SDL.Ttf;

/// <summary>
///     A text in a font, made with <see cref="GpuFont.CreateText" />, and drawn with a <see cref="TextRenderer" />. It's laid out again only
///     when it changes, so keep it from frame to frame.
/// </summary>
/// <remarks>
///     <para>
///         Its coordinates start at the top left corner of its first line, with x to the right and y down, in units of the game's
///         choosing: pixels on the screen, or meters in a 3D world. An em, the font's size, is <see cref="Size" /> units.
///     </para>
///     <para>
///         SDL_ttf lays it out, with HarfBuzz: kerning, and writing such as Arabic. Glyphs that aren't in the font's cooked atlas are left
///         out, and a warning is logged.
///     </para>
/// </remarks>
[PublicAPI]
public sealed unsafe class GpuText : Disposable
{
    private readonly List<TextVertex> _vertices = [];
    private readonly List<int> _missingGlyphs = [];
    private TTF_Text* _text;
    private string _value;
    private float _size = 16;
    private float _wrapWidth;
    private Vector2 _layoutSize;
    private bool _isLaidOut;

    internal GpuText(GpuFont font, string value)
    {
        Font = font;
        _value = value;
        _text = TTF_CreateText(null, font.Resources.Font, default, 0);
        if (_text == null)
        {
            throw new NativeFunctionFailedException(nameof(TTF_CreateText), CString.ToString(SDL.Interop.SDL_GetError()));
        }

        SetString(value);
    }

    /// <summary>
    ///     Gets the font.
    /// </summary>
    public GpuFont Font { get; }

    /// <summary>
    ///     Gets or sets what it says. Lines end with <c>\n</c>.
    /// </summary>
    public string String
    {
        get => _value;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (value == _value)
            {
                return;
            }

            _value = value;
            SetString(value);
        }
    }

    /// <summary>
    ///     Gets or sets how many units an em is: the font's size. 16 at first.
    /// </summary>
    public float Size
    {
        get => _size;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            if (value == _size)
            {
                return;
            }

            _size = value;
            // The wrap width is in units, so it's a different number of ems
            if (_wrapWidth > 0)
            {
                SetWrapWidth();
            }
        }
    }

    /// <summary>
    ///     Gets or sets how wide lines can be, in units, before the rest of the words goes on the next line. 0, at first, wraps lines only
    ///     where the text has <c>\n</c>.
    /// </summary>
    public float WrapWidth
    {
        get => _wrapWidth;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (value == _wrapWidth)
            {
                return;
            }

            _wrapWidth = value;
            SetWrapWidth();
        }
    }

    /// <summary>
    ///     Gets how wide it is, in units.
    /// </summary>
    public float Width => LayOut().X * _size;

    /// <summary>
    ///     Gets how high it is, in units: from the top of its first line to the bottom of its last.
    /// </summary>
    public float Height => LayOut().Y * _size;

    /// <summary>
    ///     Gets the vertices of its glyphs, six for each, in ems.
    /// </summary>
    internal ReadOnlySpan<TextVertex> Vertices
    {
        get
        {
            LayOut();
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices);
        }
    }

    // After hot reload: the same text in the new font
    internal void SetFont(GpuFontResources resources)
    {
        TTF_SetTextFont(_text, resources.Font);
        _isLaidOut = false;
    }

    /// <inheritdoc />
    protected override void Dispose(bool isDisposing)
    {
        // Its font keeps it until it's disposed, so it's never finalized while the font is open
        if (!isDisposing)
        {
            return;
        }

        TTF_DestroyText(_text);
        _text = null;
        Font.Remove(this);
    }

    private void SetString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        fixed (byte* pointer = bytes)
        {
            TTF_SetTextString(_text, pointer, (ulong)bytes.Length);
        }

        _isLaidOut = false;
    }

    private void SetWrapWidth()
    {
        var wrapWidth = _wrapWidth / _size * TextLayout.Size;
        TTF_SetTextWrapWidth(_text, (int)MathF.Round(wrapWidth));
        _isLaidOut = false;
    }

    // Its size in ems
    private Vector2 LayOut()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (_isLaidOut)
        {
            return _layoutSize;
        }

        _vertices.Clear();
        _missingGlyphs.Clear();
        _layoutSize = TextLayout.LayOut(_text, Font.Resources.Glyphs, _vertices, _missingGlyphs);
        foreach (var index in _missingGlyphs)
        {
            Font.WarnGlyphNotCooked(index);
        }

        _isLaidOut = true;
        return _layoutSize;
    }
}
