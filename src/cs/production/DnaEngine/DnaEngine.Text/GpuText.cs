// Copyright (c) Bottlenose Labs Inc. (https://github.com/bottlenoselabs). All rights reserved.
// Licensed under the MIT license. See LICENSE file in the Git repository root directory for full license information.

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using bottlenoselabs.Bindings.Runtime;
using JetBrains.Annotations;
using static bottlenoselabs.SDL.Ttf.Interop;

namespace bottlenoselabs.DnaEngine.Text;

/// <summary>
///     A text in a font, made with <see cref="GpuFont.CreateText" />, and drawn with a <see cref="TextRenderer" />. It's laid out again only
///     when it changes, so make it once and keep it from frame to frame. Changing what it says, with
///     <see cref="SetString(ref DefaultInterpolatedStringHandler)" />, makes no garbage.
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

    // What it says, and the same in UTF-8 for SDL_ttf. They only grow, so changing what it says makes no garbage once they're big enough
    private char[] _characters = [];
    private int _length;
    private byte[] _utf8 = [];
    private float _size = 16;
    private float _wrapWidth;
    private Vector2 _layoutSize;
    private bool _isLaidOut;

    internal GpuText(GpuFont font, ReadOnlySpan<char> value)
    {
        Font = font;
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
    ///     Gets what it says. Lines end with <c>\n</c>.
    /// </summary>
    public ReadOnlySpan<char> String => _characters.AsSpan(0, _length);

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
    ///     Changes what it says. Lines end with <c>\n</c>.
    /// </summary>
    /// <param name="value">What it says.</param>
    public void SetString(ReadOnlySpan<char> value)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (value.SequenceEqual(String))
        {
            return;
        }

        if (value.Length > _characters.Length)
        {
            _characters = new char[value.Length];
        }

        value.CopyTo(_characters);
        _length = value.Length;

        var byteCount = Encoding.UTF8.GetByteCount(value);
        if (byteCount > _utf8.Length)
        {
            _utf8 = new byte[byteCount];
        }

        Encoding.UTF8.GetBytes(value, _utf8);
        fixed (byte* pointer = _utf8)
        {
            // SDL_ttf copies it
            TTF_SetTextString(_text, pointer, (ulong)byteCount);
        }

        _isLaidOut = false;
    }

    /// <summary>
    ///     Changes what it says to a text with values in it, such as <c>$"Score: {points}"</c>. It doesn't become a string, so it makes no
    ///     garbage.
    /// </summary>
    /// <param name="value">What it says.</param>
    public void SetString(ref DefaultInterpolatedStringHandler value)
    {
        SetString(value.Text);
        value.Clear();
    }

    /// <summary>
    ///     Gets the vertices of its glyphs, six for each, in ems.
    /// </summary>
    internal ReadOnlySpan<TextVertex> Vertices
    {
        get
        {
            LayOut();
            return CollectionsMarshal.AsSpan(_vertices);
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
